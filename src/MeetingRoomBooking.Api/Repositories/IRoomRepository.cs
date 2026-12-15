using MeetingRoomBooking.Api.Models;

namespace MeetingRoomBooking.Api.Repositories;

public interface IRoomRepository
{
    Task<IReadOnlyList<Room>> GetAllAsync(CancellationToken cancellationToken);
    Task<Room?> FindByIdAsync(int roomId, CancellationToken cancellationToken);
}
