namespace TranslateAgent.Models;

/// <summary>
/// 代表一個翻譯會議房間
/// </summary>
public sealed class SessionRoom
{
    public string SessionId { get; init; } = default!;
    public string RoomName { get; set; } = default!;
    public string SourceLanguage { get; set; } = "zh-TW";
    public string TargetLanguage { get; set; } = "en";
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
    public HashSet<string> ConnectedClients { get; } = new();
}
