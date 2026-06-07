using System.Collections.Concurrent;
using TranslateAgent.Models;

namespace TranslateAgent.Services;

/// <summary>
/// 記憶體內 Room 管理，ConcurrentDictionary 保證多 Hub caller 安全。
/// </summary>
public sealed class InMemoryRoomManager : IRoomManager
{
    // SessionId → Room
    private readonly ConcurrentDictionary<string, SessionRoom> _rooms = new();

    // ConnectionId → SessionId（反向索引，斷線時快速清理）
    private readonly ConcurrentDictionary<string, string> _connectionMap = new();

    public SessionRoom CreateRoom(CreateRoomRequest request)
    {
        var room = new SessionRoom
        {
            SessionId = Guid.NewGuid().ToString("N"),
            RoomName = request.RoomName,
            SourceLanguage = request.SourceLanguage,
            TargetLanguage = request.TargetLanguage
        };

        if (!_rooms.TryAdd(room.SessionId, room))
            throw new InvalidOperationException("Room creation conflict, retry.");

        return room;
    }

    public SessionRoom? GetRoom(string sessionId)
        => _rooms.GetValueOrDefault(sessionId);

    public IReadOnlyList<SessionRoom> GetAllRooms()
        => _rooms.Values.ToList().AsReadOnly();

    public bool JoinRoom(string sessionId, string connectionId)
    {
        if (!_rooms.TryGetValue(sessionId, out var room))
            return false;

        lock (room.ConnectedClients)
        {
            room.ConnectedClients.Add(connectionId);
        }

        _connectionMap[connectionId] = sessionId;
        return true;
    }

    public bool LeaveRoom(string sessionId, string connectionId)
    {
        if (!_rooms.TryGetValue(sessionId, out var room))
            return false;

        lock (room.ConnectedClients)
        {
            room.ConnectedClients.Remove(connectionId);
        }

        _connectionMap.TryRemove(connectionId, out _);
        return true;
    }

    public void HandleDisconnect(string connectionId)
    {
        if (!_connectionMap.TryRemove(connectionId, out var sessionId))
            return;

        if (_rooms.TryGetValue(sessionId, out var room))
        {
            lock (room.ConnectedClients)
            {
                room.ConnectedClients.Remove(connectionId);
            }
        }
    }

    public bool RemoveRoom(string sessionId)
        => _rooms.TryRemove(sessionId, out _);
}
