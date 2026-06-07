namespace TranslateAgent.Models;

// ── SignalR 收發 DTOs ────────────────────────────────────

/// <summary>
/// Client → Server：音訊切片
/// </summary>
public sealed record AudioChunkMessage(
    string SessionId,
    byte[] AudioData,
    string MimeType = "audio/webm"
);

/// <summary>
/// Server → Client：雙語字幕
/// </summary>
public sealed record SubtitleMessage(
    string SessionId,
    string OriginalText,
    string TranslatedText,
    string SourceLanguage,
    string TargetLanguage,
    bool IsFinal,
    DateTimeOffset Timestamp
);

// ── Room 操作 DTOs ───────────────────────────────────────

public sealed record CreateRoomRequest(
    string RoomName,
    string SourceLanguage = "zh-TW",
    string TargetLanguage = "en"
);

public sealed record CreateRoomResponse(
    string SessionId,
    string RoomName,
    string SourceLanguage,
    string TargetLanguage,
    DateTimeOffset CreatedAt
);

public sealed record JoinRoomRequest(string SessionId);

public sealed record RoomInfoResponse(
    string SessionId,
    string RoomName,
    string SourceLanguage,
    string TargetLanguage,
    int ParticipantCount,
    DateTimeOffset CreatedAt
);
