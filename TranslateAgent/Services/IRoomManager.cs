using TranslateAgent.Models;

namespace TranslateAgent.Services;

public interface IRoomManager
{
    SessionRoom CreateRoom(CreateRoomRequest request);
    SessionRoom? GetRoom(string sessionId);
    IReadOnlyList<SessionRoom> GetAllRooms();
    bool JoinRoom(string sessionId, string connectionId);
    bool LeaveRoom(string sessionId, string connectionId);
    void HandleDisconnect(string connectionId);
    bool RemoveRoom(string sessionId);
}
