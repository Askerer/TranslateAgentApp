using System.Threading.Channels;
using Microsoft.AspNetCore.SignalR;
using TranslateAgent.Hubs;
using TranslateAgent.Models;

namespace TranslateAgent.Services;

/// <summary>
/// 基於 System.Threading.Channels 的生產者/消費者音訊處理管線。
/// 消費者邏輯：OpenAI STT (Whisper) → MT (GPT-4o-mini) → SignalR 廣播。
/// </summary>
public sealed class AudioProcessingPipeline : IAudioProcessingPipeline, IHostedService, IDisposable
{
    private readonly Channel<AudioChunkMessage> _channel;
    private readonly IHubContext<TranslationHub> _hubContext;
    private readonly IRoomManager _roomManager;
    private readonly IOpenAISTTService _sttService;
    private readonly IOpenAITranslationService _translationService;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<AudioProcessingPipeline> _logger;
    private CancellationTokenSource? _cts;
    private Task? _consumeTask;

    public AudioProcessingPipeline(
        IHubContext<TranslationHub> hubContext,
        IRoomManager roomManager,
        IOpenAISTTService sttService,
        IOpenAITranslationService translationService,
        IServiceScopeFactory scopeFactory,
        ILogger<AudioProcessingPipeline> logger)
    {
        // BoundedChannel 防止記憶體爆炸，滿了就丟最舊的（即時語音可以丟幀）
        _channel = Channel.CreateBounded<AudioChunkMessage>(new BoundedChannelOptions(500)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true
        });

        _hubContext = hubContext;
        _roomManager = roomManager;
        _sttService = sttService;
        _translationService = translationService;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    /// <summary>
    /// 生產者：SignalR Hub 呼叫此方法將音訊排入佇列，不阻塞 Hub Worker Thread。
    /// </summary>
    public ValueTask EnqueueAsync(AudioChunkMessage chunk, CancellationToken ct = default)
        => _channel.Writer.WriteAsync(chunk, ct);

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _consumeTask = Task.Run(() => ConsumeAsync(_cts.Token), _cts.Token);
        _logger.LogInformation("AudioProcessingPipeline consumer started.");
        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        _channel.Writer.Complete();
        _cts?.Cancel();

        if (_consumeTask is not null)
        {
            try { await _consumeTask; }
            catch (OperationCanceledException) { /* expected */ }
        }

        _logger.LogInformation("AudioProcessingPipeline consumer stopped.");
    }

    /// <summary>
    /// 消費者：持續從 Channel 讀取音訊並處理。
    /// 管線：STT (Whisper + prompt hint) → MT (GPT-4o-mini + glossary) → SignalR 廣播
    /// </summary>
    private async Task ConsumeAsync(CancellationToken ct)
    {
        await foreach (var chunk in _channel.Reader.ReadAllAsync(ct))
        {
            try
            {
                var room = _roomManager.GetRoom(chunk.SessionId);
                if (room is null)
                {
                    _logger.LogWarning("Received audio for unknown session: {SessionId}", chunk.SessionId);
                    continue;
                }

                // ── Step 1: STT (Whisper) ─────────────────────────
                // 從 glossary 快取取得術語 prompt hint
                string? promptHint = null;
                string? glossaryJson = null;
                using (var scope = _scopeFactory.CreateScope())
                {
                    var glossaryService = scope.ServiceProvider.GetRequiredService<IGlossaryService>();
                    promptHint = await glossaryService.GetPromptHintAsync(ct: ct);
                    glossaryJson = await glossaryService.GetGlossaryJsonAsync(ct: ct);
                }

                var language = room.SourceLanguage;

                var originalText = await _sttService.TranscribeAsync(
                    chunk.AudioData,
                    chunk.MimeType,
                    promptHint,
                    language,
                    ct);

                if (string.IsNullOrWhiteSpace(originalText))
                {
                    _logger.LogDebug("STT returned empty for session {SessionId}, skipping.", chunk.SessionId);
                    continue;
                }

                // 先廣播 interim 字幕（原文已辨識，翻譯中）
                var interimSubtitle = new SubtitleMessage(
                    SessionId: chunk.SessionId,
                    OriginalText: originalText,
                    TranslatedText: "",
                    SourceLanguage: room.SourceLanguage,
                    TargetLanguage: room.TargetLanguage,
                    IsFinal: false,
                    Timestamp: DateTimeOffset.UtcNow
                );

                await _hubContext.Clients
                    .Group(chunk.SessionId)
                    .SendAsync("ReceiveSubtitle", interimSubtitle, ct);

                // ── Step 2: MT (GPT-4o-mini) ──────────────────────
                // glossaryJson 已在 Step 1 從快取取得

                var translatedText = await _translationService.TranslateAsync(
                    originalText,
                    room.SourceLanguage,
                    room.TargetLanguage,
                    glossaryJson,
                    ct);

                // ── Step 3: 廣播最終字幕 ──────────────────────────
                var finalSubtitle = new SubtitleMessage(
                    SessionId: chunk.SessionId,
                    OriginalText: originalText,
                    TranslatedText: translatedText ?? "[Translation unavailable]",
                    SourceLanguage: room.SourceLanguage,
                    TargetLanguage: room.TargetLanguage,
                    IsFinal: true,
                    Timestamp: DateTimeOffset.UtcNow
                );

                await _hubContext.Clients
                    .Group(chunk.SessionId)
                    .SendAsync("ReceiveSubtitle", finalSubtitle, ct);

                _logger.LogInformation(
                    "Session {SessionId}: [{Source}] → [{Target}]",
                    chunk.SessionId, originalText, translatedText);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Error processing audio chunk for session {SessionId}", chunk.SessionId);
            }
        }
    }

    public void Dispose()
    {
        _cts?.Dispose();
    }
}
