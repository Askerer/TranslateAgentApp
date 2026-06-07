namespace TranslateAgent.Services;

/// <summary>
/// OpenAI Whisper STT 服務介面
/// </summary>
public interface IOpenAISTTService
{
    /// <summary>
    /// 將音訊二進位資料轉為文字
    /// </summary>
    /// <param name="audioData">音訊切片</param>
    /// <param name="mimeType">音訊 MIME type (audio/webm, audio/wav, etc.)</param>
    /// <param name="promptHint">術語引導 prompt (e.g. "n8n, OPC, BSIM-CMG")</param>
    /// <param name="language">音訊來源語言 BCP-47 code (e.g. "zh", "en")</param>
    /// <param name="ct">CancellationToken</param>
    /// <returns>辨識出的文字；若無可辨識內容回傳 null</returns>
    Task<string?> TranscribeAsync(
        byte[] audioData,
        string mimeType = "audio/webm",
        string? promptHint = null,
        string? language = null,
        CancellationToken ct = default);
}
