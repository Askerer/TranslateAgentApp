using Microsoft.AspNetCore.Mvc;
using TranslateAgent.Services;
using TranslateAgent.Models;

namespace TranslateAgent.Controllers;

/// <summary>
/// REST API for room management (給前端 / n8n 呼叫)
/// </summary>
[ApiController]
[Route("api/[controller]")]
public sealed class RoomsController : ControllerBase
{
    private readonly IRoomManager _roomManager;

    public RoomsController(IRoomManager roomManager) => _roomManager = roomManager;

    [HttpGet]
    public IActionResult GetAll()
    {
        var rooms = _roomManager.GetAllRooms()
            .Select(r => new RoomInfoResponse(
                r.SessionId, r.RoomName,
                r.SourceLanguage, r.TargetLanguage,
                r.ConnectedClients.Count, r.CreatedAt));

        return Ok(rooms);
    }

    [HttpGet("{sessionId}")]
    public IActionResult Get(string sessionId)
    {
        var room = _roomManager.GetRoom(sessionId);
        if (room is null) return NotFound();

        return Ok(new RoomInfoResponse(
            room.SessionId, room.RoomName,
            room.SourceLanguage, room.TargetLanguage,
            room.ConnectedClients.Count, room.CreatedAt));
    }

    [HttpPost]
    public IActionResult Create([FromBody] CreateRoomRequest request)
    {
        var room = _roomManager.CreateRoom(request);
        return CreatedAtAction(nameof(Get), new { sessionId = room.SessionId },
            new CreateRoomResponse(
                room.SessionId, room.RoomName,
                room.SourceLanguage, room.TargetLanguage,
                room.CreatedAt));
    }

    [HttpDelete("{sessionId}")]
    public IActionResult Delete(string sessionId)
    {
        return _roomManager.RemoveRoom(sessionId) ? NoContent() : NotFound();
    }
}
