using MeetingRoomBooking.Api.Models;

namespace MeetingRoomBooking.Api.Repositories;

public interface IBookingRepository
{
    Task<IReadOnlyList<Booking>> GetActivePageAsync(
        DateTime? startTime,
        DateTime? endTime,
        int skip,
        int pageSize,
        CancellationToken cancellationToken);
    Task<int> CountActiveAsync(DateTime? startTime, DateTime? endTime, CancellationToken cancellationToken);
    Task<bool> HasOverlapAsync(int roomId, DateTime startTime, DateTime endTime, CancellationToken cancellationToken);
    Task<Booking?> FindActiveByIdAsync(Guid id, CancellationToken cancellationToken);
    Task AddAsync(Booking booking, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public sealed class BookingOverlapException(Exception innerException)
    : Exception("The booking overlaps an active booking.", innerException);
