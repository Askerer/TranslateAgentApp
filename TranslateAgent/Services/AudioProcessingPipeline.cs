using System.Threading.Channels;
using Microsoft.AspNetCore.SignalR;
using TranslateAgent.Hubs;
using TranslateAgent.Models;

namespace TranslateAgent.Services;

/// <summary>
/// 基於 System.Threading.Channels 的生產者/消費者音訊處理管線。
/// Phase 1：收到音訊後直接 echo 一個 stub 字幕回去，驗證整條通路。
/// Phase 2：替換消費者邏輯為 OpenAI STT → MT 管線。
/// </summary>
public sealed class AudioProcessingPipeline : IAudioProcessingPipeline, IHostedService, IDisposable
{
    private readonly Channel<AudioChunkMessage> _channel;
    private readonly IHubContext<TranslationHub> _hubContext;
    private readonly IRoomManager _roomManager;
    private readonly ILogger<AudioProcessingPipeline> _logger;
    private CancellationTokenSource? _cts;
    private Task? _consumeTask;

    public AudioProcessingPipeline(
        IHubContext<TranslationHub> hubContext,
        IRoomManager roomManager,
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
    /// Phase 1 stub：直接回傳 echo 字幕驗證通路。
    /// Phase 2 TODO：呼叫 IOpenAISTTService → IOpenAITranslationService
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

                // ── Phase 1 Stub ───────────────────────────────
                // 真實管線在 Phase 2 替換：STT → MT
                var subtitle = new SubtitleMessage(
                    SessionId: chunk.SessionId,
                    OriginalText: $"[STT Stub] Received {chunk.AudioData.Length} bytes",
                    TranslatedText: $"[MT Stub] 已接收 {chunk.AudioData.Length} bytes 的音訊",
                    SourceLanguage: room.SourceLanguage,
                    TargetLanguage: room.TargetLanguage,
                    IsFinal: true,
                    Timestamp: DateTimeOffset.UtcNow
                );
                // ── End Stub ───────────────────────────────────

                await _hubContext.Clients
                    .Group(chunk.SessionId)
                    .SendAsync("ReceiveSubtitle", subtitle, ct);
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
