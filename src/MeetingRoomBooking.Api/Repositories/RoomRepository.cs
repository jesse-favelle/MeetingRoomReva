using MeetingRoomBooking.Api.Data;
using MeetingRoomBooking.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace MeetingRoomBooking.Api.Repositories;

public sealed class RoomRepository(AppDbContext db) : IRoomRepository
{
    public async Task<IReadOnlyList<Room>> GetAllAsync(CancellationToken cancellationToken) =>
        await db.Rooms.AsNoTracking()
            .OrderBy(room => room.Id)
            .ToListAsync(cancellationToken);

    public Task<Room?> FindByIdAsync(int roomId, CancellationToken cancellationToken) =>
        db.Rooms.AsNoTracking().SingleOrDefaultAsync(room => room.Id == roomId, cancellationToken);
}
