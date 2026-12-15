using MeetingRoomBooking.Api.Dtos;
using MeetingRoomBooking.Api.Repositories;

namespace MeetingRoomBooking.Api.Services;

public sealed class RoomService(IRoomRepository rooms)
{
    public async Task<IReadOnlyList<RoomResponse>> GetRoomsAsync(CancellationToken cancellationToken)
    {
        var records = await rooms.GetAllAsync(cancellationToken);
        return records.Select(room => new RoomResponse(room.Id, room.Name)).ToArray();
    }
}
