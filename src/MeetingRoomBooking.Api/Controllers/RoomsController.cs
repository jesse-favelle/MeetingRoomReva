using MeetingRoomBooking.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace MeetingRoomBooking.Api.Controllers;

[ApiController]
[Route("rooms")]
public sealed class RoomsController(RoomService rooms) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetRooms(CancellationToken cancellationToken)
    {
        return Ok(await rooms.GetRoomsAsync(cancellationToken));
    }
}