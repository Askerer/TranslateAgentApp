using OpenAI.Interfaces;
using OpenAI.ObjectModels.RequestModels;
using OpenAI.ObjectModels;

namespace TranslateAgent.Services;

/// <summary>
/// OpenAI GPT-4o-mini 翻譯服務實作。
/// System Prompt 動態注入術語對照表，強制模型僅輸出翻譯結果。
/// </summary>
public sealed class OpenAITranslationService : IOpenAITranslationService
{
    private readonly IOpenAIService _openAI;
    private readonly ILogger<OpenAITranslationService> _logger;

    public OpenAITranslationService(IOpenAIService openAI, ILogger<OpenAITranslationService> logger)
    {
        _openAI = openAI;
        _logger = logger;
    }

    public async Task<string?> TranslateAsync(
        string sourceText,
        string sourceLanguage = "zh-TW",
        string targetLanguage = "en",
        string? glossaryJson = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(sourceText))
            return null;

        var systemPrompt = BuildSystemPrompt(sourceLanguage, targetLanguage, glossaryJson);

        var request = new ChatCompletionCreateRequest
        {
            Model = "gpt-4o-mini",
            Temperature = 0.1f, // 低溫度 = 更確定性的翻譯
            MaxTokens = 2048,
            Messages = new List<ChatMessage>
            {
                ChatMessage.FromSystem(systemPrompt),
                ChatMessage.FromUser(sourceText)
            }
        };

        try
        {
            var response = await _openAI.ChatCompletion.CreateCompletion(request, cancellationToken: ct);

            if (response.Successful)
            {
                var translated = response.Choices?.FirstOrDefault()?.Message?.Content?.Trim();
                _logger.LogDebug("Translation: {Source} → {Target}", sourceText, translated);
                return string.IsNullOrWhiteSpace(translated) ? null : translated;
            }

            _logger.LogError("Translation failed: {Error}", response.Error?.Message ?? "Unknown error");
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Translation exception for: {Text}", sourceText);
            return null;
        }
    }

    /// <summary>
    /// 組裝 System Prompt：角色設定 + 術語對照表強制替換
    /// </summary>
    private static string BuildSystemPrompt(
        string sourceLanguage,
        string targetLanguage,
        string? glossaryJson)
    {
        var prompt =
            $"你是一個專業口譯員。請將以下 {sourceLanguage} 文字精準翻譯為 {targetLanguage}。\n" +
            "規則：\n" +
            "1. 僅回傳翻譯結果，不要包含任何其他文字、解釋或標點符號修飾。\n" +
            "2. 保持原文的語氣和專業性。\n" +
            "3. 若原文包含專有名詞，請依照術語對照表翻譯。\n" +
            "4. 若原文已是目標語言，直接回傳原文。";

        if (!string.IsNullOrWhiteSpace(glossaryJson))
        {
            prompt += $"\n\n術語對照表（必須嚴格遵守此對照表翻譯以下術語）：\n{glossaryJson}";
        }

        return prompt;
    }
}
