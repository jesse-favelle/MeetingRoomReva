using MeetingRoomBooking.Api.Data;
using MeetingRoomBooking.Api.Models;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace MeetingRoomBooking.Api.Repositories;

public sealed class BookingRepository(AppDbContext db) : IBookingRepository
{
    public async Task<IReadOnlyList<Booking>> GetActivePageAsync(
        DateOnly? date,
        int skip,
        int pageSize,
        CancellationToken cancellationToken)
    {
        return await ActiveBookings(date)
            .Include(booking => booking.Room)
            .OrderBy(booking => booking.StartTime)
            .ThenBy(booking => booking.Id)
            .Skip(skip)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
    }

    public Task<int> CountActiveAsync(DateOnly? date, CancellationToken cancellationToken) =>
        ActiveBookings(date).CountAsync(cancellationToken);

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

    public async Task<IReadOnlyList<Booking>> FindActiveByNameAsync(
        string name,
        CancellationToken cancellationToken) =>
        await db.Bookings
            .Where(booking => booking.CancelledAt == null && booking.Name == name)
            .OrderBy(booking => booking.Id)
            .Take(2)
            .ToListAsync(cancellationToken);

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

    private IQueryable<Booking> ActiveBookings(DateOnly? date)
    {
        var query = db.Bookings.AsNoTracking()
            .Where(booking => booking.CancelledAt == null);

        if (date is { } selectedDate)
        {
            var start = selectedDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            var end = start.AddDays(1);
            query = query.Where(booking => booking.StartTime >= start && booking.StartTime < end);
        }

        return query;
    }
}
