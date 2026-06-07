using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using TranslateAgent.Data;
using TranslateAgent.Models;

namespace TranslateAgent.Services;

/// <summary>
/// 術語庫服務：EF Core + IMemoryCache 雙層查詢。
/// 快取 key 格式：glossary:{domain}:{type}
/// </summary>
public sealed class GlossaryService : IGlossaryService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IMemoryCache _cache;
    private readonly ILogger<GlossaryService> _logger;

    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(10);
    private const string CachePrefix = "glossary";

    public GlossaryService(
        IServiceScopeFactory scopeFactory,
        IMemoryCache cache,
        ILogger<GlossaryService> logger)
    {
        _scopeFactory = scopeFactory;
        _cache = cache;
        _logger = logger;
    }

    public async Task<IReadOnlyList<Glossary>> GetActiveGlossariesAsync(
        string? domain = null, CancellationToken ct = default)
    {
        var cacheKey = $"{CachePrefix}:{domain ?? "_all"}:list";

        if (_cache.TryGetValue<IReadOnlyList<Glossary>>(cacheKey, out var cached) && cached is not null)
            return cached;

        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var query = db.Glossaries.Where(g => g.IsActive);

        if (!string.IsNullOrWhiteSpace(domain))
            query = query.Where(g => g.Domain == domain);

        var result = await query
            .OrderBy(g => g.Term)
            .AsNoTracking()
            .ToListAsync(ct);

        _cache.Set(cacheKey, (IReadOnlyList<Glossary>)result, CacheDuration);
        _logger.LogDebug("Cached {Count} glossaries for domain '{Domain}'", result.Count, domain);

        return result;
    }

    /// <summary>
    /// 產生 Whisper prompt hint：把所有術語用逗號串起來。
    /// e.g. "n8n, OPC, BSIM-CMG, 光罩, Reticle"
    /// </summary>
    public async Task<string?> GetPromptHintAsync(string? domain = null, CancellationToken ct = default)
    {
        var cacheKey = $"{CachePrefix}:{domain ?? "_all"}:prompt";

        if (_cache.TryGetValue<string>(cacheKey, out var cached) && cached is not null)
            return cached;

        var glossaries = await GetActiveGlossariesAsync(domain, ct);
        if (glossaries.Count == 0)
            return null;

        // 把原文+翻譯都放進 prompt hint，讓 Whisper 更好辨識
        var terms = glossaries
            .SelectMany(g => new[] { g.Term, g.Translation })
            .Distinct()
            .ToArray();

        var hint = string.Join(", ", terms);
        _cache.Set(cacheKey, hint, CacheDuration);

        return hint;
    }

    /// <summary>
    /// 產生翻譯用 glossary JSON。
    /// e.g. {"光罩": "Reticle", "自動化平台": "n8n"}
    /// </summary>
    public async Task<string?> GetGlossaryJsonAsync(string? domain = null, CancellationToken ct = default)
    {
        var cacheKey = $"{CachePrefix}:{domain ?? "_all"}:json";

        if (_cache.TryGetValue<string>(cacheKey, out var cached) && cached is not null)
            return cached;

        var glossaries = await GetActiveGlossariesAsync(domain, ct);
        if (glossaries.Count == 0)
            return null;

        var dict = glossaries.ToDictionary(g => g.Term, g => g.Translation);
        var json = JsonSerializer.Serialize(dict, new JsonSerializerOptions
        {
            WriteIndented = false,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        });

        _cache.Set(cacheKey, json, CacheDuration);
        return json;
    }

    /// <summary>
    /// 批次 upsert 術語（n8n webhook 用）。
    /// Term + Domain 組合唯一，存在則更新，不存在則新增。
    /// </summary>
    public async Task<int> SyncGlossariesAsync(
        IEnumerable<GlossarySyncItem> items, CancellationToken ct = default)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var count = 0;
        var affectedDomains = new HashSet<string?>();

        foreach (var item in items)
        {
            var existing = await db.Glossaries
                .FirstOrDefaultAsync(g => g.Term == item.Term && g.Domain == item.Domain, ct);

            if (existing is not null)
            {
                existing.Translation = item.Translation;
                existing.IsActive = item.IsActive;
                existing.UpdatedAt = DateTimeOffset.UtcNow;
            }
            else
            {
                db.Glossaries.Add(new Glossary
                {
                    Term = item.Term,
                    Translation = item.Translation,
                    Domain = item.Domain,
                    IsActive = item.IsActive
                });
            }

            affectedDomains.Add(item.Domain);
            count++;
        }

        await db.SaveChangesAsync(ct);

        // 清除受影響領域的快取
        foreach (var domain in affectedDomains)
        {
            InvalidateCache(domain);
        }
        InvalidateCache(null); // 也清 _all

        _logger.LogInformation("Synced {Count} glossary items", count);
        return count;
    }

    public void InvalidateCache(string? domain = null)
    {
        var prefix = $"{CachePrefix}:{domain ?? "_all"}";
        _cache.Remove($"{prefix}:list");
        _cache.Remove($"{prefix}:prompt");
        _cache.Remove($"{prefix}:json");
    }
}
