using Microsoft.AspNetCore.SignalR;
using TranslateAgent.Models;
using TranslateAgent.Services;

namespace TranslateAgent.Hubs;

/// <summary>
/// SignalR Hub：即時翻譯通訊核心。
/// Hub 本身不處理 AI 邏輯，只負責路由和房間管理。
/// 重計算交給 AudioProcessingPipeline（Channel 生產者/消費者）。
/// </summary>
public sealed class TranslationHub : Hub
{
    private readonly IRoomManager _roomManager;
    private readonly IAudioProcessingPipeline _pipeline;
    private readonly ILogger<TranslationHub> _logger;

    public TranslationHub(
        IRoomManager roomManager,
        IAudioProcessingPipeline pipeline,
        ILogger<TranslationHub> logger)
    {
        _roomManager = roomManager;
        _pipeline = pipeline;
        _logger = logger;
    }

    // ── Room 操作 ────────────────────────────────────────────────

    /// <summary>
    /// 建立翻譯會議房間
    /// </summary>
    public async Task<CreateRoomResponse> CreateRoom(CreateRoomRequest request)
    {
        var room = _roomManager.CreateRoom(request);

        // 建立者自動加入
        _roomManager.JoinRoom(room.SessionId, Context.ConnectionId);
        await Groups.AddToGroupAsync(Context.ConnectionId, room.SessionId);

        _logger.LogInformation(
            "Room created: {SessionId} ({RoomName}) by {ConnectionId}",
            room.SessionId, room.RoomName, Context.ConnectionId);

        return new CreateRoomResponse(
            room.SessionId,
            room.RoomName,
            room.SourceLanguage,
            room.TargetLanguage,
            room.CreatedAt);
    }

    /// <summary>
    /// 加入已存在的翻譯會議房間
    /// </summary>
    public async Task<RoomInfoResponse?> JoinRoom(JoinRoomRequest request)
    {
        if (!_roomManager.JoinRoom(request.SessionId, Context.ConnectionId))
        {
            _logger.LogWarning("JoinRoom failed: {SessionId} not found", request.SessionId);
            return null;
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, request.SessionId);

        var room = _roomManager.GetRoom(request.SessionId)!;

        _logger.LogInformation(
            "{ConnectionId} joined room {SessionId}", Context.ConnectionId, request.SessionId);

        // 通知群組內其他人
        await Clients.OthersInGroup(request.SessionId)
            .SendAsync("ParticipantJoined", Context.ConnectionId);

        return new RoomInfoResponse(
            room.SessionId,
            room.RoomName,
            room.SourceLanguage,
            room.TargetLanguage,
            room.ConnectedClients.Count,
            room.CreatedAt);
    }

    /// <summary>
    /// 離開翻譯會議房間
    /// </summary>
    public async Task LeaveRoom(string sessionId)
    {
        _roomManager.LeaveRoom(sessionId, Context.ConnectionId);
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, sessionId);

        await Clients.OthersInGroup(sessionId)
            .SendAsync("ParticipantLeft", Context.ConnectionId);

        _logger.LogInformation(
            "{ConnectionId} left room {SessionId}", Context.ConnectionId, sessionId);
    }

    // ── 音訊接收 ─────────────────────────────────────────────────

    /// <summary>
    /// Client 端傳送音訊切片。
    /// Hub 不做重運算，直接丟進 Channel 佇列讓背景消費者處理。
    /// </summary>
    public async Task ReceiveAudioAsync(AudioChunkMessage chunk)
    {
        if (_roomManager.GetRoom(chunk.SessionId) is null)
        {
            _logger.LogWarning("ReceiveAudio for unknown session: {SessionId}", chunk.SessionId);
            return;
        }

        await _pipeline.EnqueueAsync(chunk);
    }

    // ── 連線生命週期 ──────────────────────────────────────────────

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        _roomManager.HandleDisconnect(Context.ConnectionId);

        _logger.LogInformation(
            "Client disconnected: {ConnectionId}, reason: {Reason}",
            Context.ConnectionId, exception?.Message ?? "graceful");

        await base.OnDisconnectedAsync(exception);
    }
}
