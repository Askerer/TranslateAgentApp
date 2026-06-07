using OpenAI.Interfaces;
using OpenAI.ObjectModels.RequestModels;
using OpenAI.ObjectModels;

namespace TranslateAgent.Services;

/// <summary>
/// OpenAI Whisper STT 服務實作。
/// 透過 prompt 參數注入企業術語引導辨識精準度。
/// </summary>
public sealed class OpenAISTTService : IOpenAISTTService
{
    private readonly IOpenAIService _openAI;
    private readonly ILogger<OpenAISTTService> _logger;

    // MIME → Whisper 接受的副檔名對應
    private static readonly Dictionary<string, string> MimeToExtension = new()
    {
        ["audio/webm"] = "audio.webm",
        ["audio/wav"] = "audio.wav",
        ["audio/mpeg"] = "audio.mp3",
        ["audio/mp4"] = "audio.mp4",
        ["audio/ogg"] = "audio.ogg",
        ["audio/flac"] = "audio.flac",
    };

    public OpenAISTTService(IOpenAIService openAI, ILogger<OpenAISTTService> logger)
    {
        _openAI = openAI;
        _logger = logger;
    }

    public async Task<string?> TranscribeAsync(
        byte[] audioData,
        string mimeType = "audio/webm",
        string? promptHint = null,
        string? language = null,
        CancellationToken ct = default)
    {
        if (audioData.Length == 0)
            return null;

        var fileName = MimeToExtension.GetValueOrDefault(mimeType, "audio.webm");

        var request = new AudioCreateTranscriptionRequest
        {
            File = audioData,
            FileName = fileName,
            Model = "whisper-1",
            ResponseFormat = StaticValues.AudioStatics.ResponseFormat.Text,
        };

        // 動態組合 prompt：注入企業術語引導 Whisper 辨識
        if (!string.IsNullOrWhiteSpace(promptHint))
        {
            request.Prompt = promptHint;
            _logger.LogDebug("STT prompt hint: {Prompt}", promptHint);
        }

        if (!string.IsNullOrWhiteSpace(language))
        {
            // Whisper 使用 ISO-639-1 (e.g. "zh", "en")
            request.Language = language.Split('-')[0];
        }

        try
        {
            var response = await _openAI.Audio.CreateTranscription(request, ct);

            if (response.Successful)
            {
                var text = response.Text?.Trim();
                _logger.LogDebug("STT result: {Text}", text);
                return string.IsNullOrWhiteSpace(text) ? null : text;
            }

            _logger.LogError("STT failed: {Error}", response.Error?.Message ?? "Unknown error");
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "STT exception for {Bytes} bytes audio", audioData.Length);
            return null;
        }
    }
}
