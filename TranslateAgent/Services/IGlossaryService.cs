using TranslateAgent.Models;

namespace TranslateAgent.Services;

/// <summary>
/// 術語庫服務介面：CRUD + 快取查詢
/// </summary>
public interface IGlossaryService
{
    /// <summary>取得指定領域的所有啟用術語</summary>
    Task<IReadOnlyList<Glossary>> GetActiveGlossariesAsync(string? domain = null, CancellationToken ct = default);

    /// <summary>取得 Whisper prompt hint 字串 (e.g. "n8n, OPC, BSIM-CMG")</summary>
    Task<string?> GetPromptHintAsync(string? domain = null, CancellationToken ct = default);

    /// <summary>取得翻譯用 glossary JSON 字串 (e.g. {"光罩": "Reticle"})</summary>
    Task<string?> GetGlossaryJsonAsync(string? domain = null, CancellationToken ct = default);

    /// <summary>批次同步術語（n8n webhook 用）</summary>
    Task<int> SyncGlossariesAsync(IEnumerable<GlossarySyncItem> items, CancellationToken ct = default);

    /// <summary>清除快取（術語更新後呼叫）</summary>
    void InvalidateCache(string? domain = null);
}

/// <summary>
/// n8n webhook 同步用的 DTO
/// </summary>
public sealed record GlossarySyncItem(
    string Term,
    string Translation,
    string? Domain = null,
    bool IsActive = true
);
