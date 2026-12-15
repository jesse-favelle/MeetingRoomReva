using MeetingRoomBooking.Api.Models;

namespace MeetingRoomBooking.Api.Repositories;

public interface IBookingRepository
{
    Task<IReadOnlyList<Booking>> GetActivePageAsync(
        DateOnly? date,
        int skip,
        int pageSize,
        CancellationToken cancellationToken);
    Task<int> CountActiveAsync(DateOnly? date, CancellationToken cancellationToken);
    Task<bool> HasOverlapAsync(int roomId, DateTime startTime, DateTime endTime, CancellationToken cancellationToken);
    Task<IReadOnlyList<Booking>> FindActiveByNameAsync(string name, CancellationToken cancellationToken);
    Task AddAsync(Booking booking, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public sealed class BookingOverlapException(Exception innerException)
    : Exception("The booking overlaps an active booking.", innerException);
