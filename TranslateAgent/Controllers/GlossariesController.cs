using Microsoft.AspNetCore.Mvc;
using TranslateAgent.Models;
using TranslateAgent.Services;

namespace TranslateAgent.Controllers;

/// <summary>
/// 術語庫 CRUD REST API
/// </summary>
[ApiController]
[Route("api/[controller]")]
public sealed class GlossariesController : ControllerBase
{
    private readonly IGlossaryService _glossaryService;

    public GlossariesController(IGlossaryService glossaryService)
        => _glossaryService = glossaryService;

    /// <summary>取得所有啟用中的術語（可依 domain 篩選）</summary>
    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] string? domain = null,
        CancellationToken ct = default)
    {
        var glossaries = await _glossaryService.GetActiveGlossariesAsync(domain, ct);
        return Ok(glossaries);
    }

    /// <summary>取得 Whisper prompt hint 字串</summary>
    [HttpGet("prompt-hint")]
    public async Task<IActionResult> GetPromptHint(
        [FromQuery] string? domain = null,
        CancellationToken ct = default)
    {
        var hint = await _glossaryService.GetPromptHintAsync(domain, ct);
        return Ok(new { PromptHint = hint });
    }

    /// <summary>取得翻譯用 glossary JSON</summary>
    [HttpGet("glossary-json")]
    public async Task<IActionResult> GetGlossaryJson(
        [FromQuery] string? domain = null,
        CancellationToken ct = default)
    {
        var json = await _glossaryService.GetGlossaryJsonAsync(domain, ct);
        return Ok(new { GlossaryJson = json });
    }

    /// <summary>手動清除快取</summary>
    [HttpPost("invalidate-cache")]
    public IActionResult InvalidateCache([FromQuery] string? domain = null)
    {
        _glossaryService.InvalidateCache(domain);
        return Ok(new { Message = "Cache invalidated." });
    }
}
