namespace TranslateAgent.Services;

/// <summary>
/// OpenAI GPT-4o-mini 翻譯服務介面
/// </summary>
public interface IOpenAITranslationService
{
    /// <summary>
    /// 將原文翻譯為目標語言
    /// </summary>
    /// <param name="sourceText">要翻譯的原文</param>
    /// <param name="sourceLanguage">來源語言 (e.g. "zh-TW")</param>
    /// <param name="targetLanguage">目標語言 (e.g. "en")</param>
    /// <param name="glossaryJson">術語對照表 JSON (e.g. {"光罩": "Reticle"})</param>
    /// <param name="ct">CancellationToken</param>
    /// <returns>翻譯結果；失敗回傳 null</returns>
    Task<string?> TranslateAsync(
        string sourceText,
        string sourceLanguage = "zh-TW",
        string targetLanguage = "en",
        string? glossaryJson = null,
        CancellationToken ct = default);
}
