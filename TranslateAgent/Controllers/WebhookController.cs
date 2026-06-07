using Microsoft.AspNetCore.Mvc;
using TranslateAgent.Services;

namespace TranslateAgent.Controllers;

/// <summary>
/// n8n Webhook 端點：術語庫同步
/// </summary>
[ApiController]
[Route("api/webhooks/n8n")]
public sealed class WebhookController : ControllerBase
{
    private readonly IGlossaryService _glossaryService;
    private readonly ILogger<WebhookController> _logger;

    public WebhookController(IGlossaryService glossaryService, ILogger<WebhookController> logger)
    {
        _glossaryService = glossaryService;
        _logger = logger;
    }

    /// <summary>
    /// POST /api/webhooks/n8n/glossary-sync
    /// 接收 n8n 工作流程推送的術語清單，批次 upsert 至 PostgreSQL。
    /// </summary>
    [HttpPost("glossary-sync")]
    public async Task<IActionResult> GlossarySync(
        [FromBody] GlossarySyncRequest request,
        CancellationToken ct)
    {
        if (request.Items is null || !request.Items.Any())
            return BadRequest(new { Error = "Items cannot be empty." });

        _logger.LogInformation("n8n glossary-sync received {Count} items", request.Items.Count());

        var synced = await _glossaryService.SyncGlossariesAsync(request.Items, ct);

        return Ok(new
        {
            Message = $"Successfully synced {synced} glossary items.",
            SyncedCount = synced,
            Timestamp = DateTimeOffset.UtcNow
        });
    }
}

/// <summary>
/// n8n webhook request body
/// </summary>
public sealed record GlossarySyncRequest(
    IEnumerable<GlossarySyncItem> Items
);
