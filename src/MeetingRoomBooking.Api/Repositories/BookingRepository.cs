using MeetingRoomBooking.Api.Data;
using MeetingRoomBooking.Api.Models;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace MeetingRoomBooking.Api.Repositories;

public sealed class BookingRepository(AppDbContext db) : IBookingRepository
{
    public async Task<IReadOnlyList<Booking>> GetActivePageAsync(
        DateTime? startTime,
        DateTime? endTime,
        int skip,
        int pageSize,
        CancellationToken cancellationToken)
    {
        return await ActiveBookings(startTime, endTime)
            .Include(booking => booking.Room)
            .OrderBy(booking => booking.StartTime)
            .ThenBy(booking => booking.Id)
            .Skip(skip)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
    }

    public Task<int> CountActiveAsync(
        DateTime? startTime,
        DateTime? endTime,
        CancellationToken cancellationToken) =>
        ActiveBookings(startTime, endTime).CountAsync(cancellationToken);

    public Task<bool> HasOverlapAsync(
        int roomId,
        DateTime startTime,
        DateTime endTime,
        CancellationToken cancellationToken) =>
        db.Bookings.AnyAsync(booking =>
            booking.RoomId == roomId &&
            booking.CancelledAt == null &&
            booking.StartTime < endTime &&
            booking.EndTime > startTime, cancellationToken);

    public Task<Booking?> FindActiveByIdAsync(Guid id, CancellationToken cancellationToken) =>
        db.Bookings.SingleOrDefaultAsync(
            booking => booking.Id == id && booking.CancelledAt == null,
            cancellationToken);

    public async Task AddAsync(Booking booking, CancellationToken cancellationToken)
    {
        db.Bookings.Add(booking);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsOverlapTrigger(exception))
        {
            throw new BookingOverlapException(exception);
        }
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken) =>
        db.SaveChangesAsync(cancellationToken);

    private static bool IsOverlapTrigger(DbUpdateException exception) =>
        exception.InnerException is SqliteException sqliteException &&
        sqliteException.SqliteExtendedErrorCode == 1811 &&
        sqliteException.Message.Contains("Booking overlaps an existing booking", StringComparison.Ordinal);

    private IQueryable<Booking> ActiveBookings(DateTime? startTime, DateTime? endTime)
    {
        var query = db.Bookings.AsNoTracking()
            .Where(booking => booking.CancelledAt == null);

        if (startTime is { } start && endTime is { } end)
        {
            query = query.Where(booking => booking.StartTime >= start && booking.StartTime < end);
        }

        return query;
    }
}
