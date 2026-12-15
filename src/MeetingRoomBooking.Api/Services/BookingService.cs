using MeetingRoomBooking.Api.Dtos;
using MeetingRoomBooking.Api.Models;
using MeetingRoomBooking.Api.Repositories;

namespace MeetingRoomBooking.Api.Services;

public sealed class BookingService(
    IBookingRepository bookings,
    IRoomRepository rooms)
{
    public async Task<PagedResponse<BookingResponse>> GetMeetingsAsync(
        DateOnly? date,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var totalItems = await bookings.CountActiveAsync(date, cancellationToken);
        var offset = (long)(page - 1) * pageSize;
        IReadOnlyList<Booking> records = offset > int.MaxValue
            ? Array.Empty<Booking>()
            : await bookings.GetActivePageAsync(date, (int)offset, pageSize, cancellationToken);
        var items = records.Select(ToResponse).ToArray();
        var totalPages = (int)Math.Ceiling((double)totalItems / pageSize);

        return new PagedResponse<BookingResponse>(items, page, pageSize, totalItems, totalPages);
    }

    public async Task<BookingOperationResult<BookingResponse>> CreateMeetingAsync(
        CreateBookingRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return BookingOperationResult<BookingResponse>.Fail(
                BookingOperationError.Validation, "Name is required.");
        }

        if (request.RoomId <= 0)
        {
            return BookingOperationResult<BookingResponse>.Fail(
                BookingOperationError.Validation, "RoomId must be a positive integer.");
        }

        if (request.StartDateTime is not { } start || request.EndDateTime is not { } end)
        {
            return BookingOperationResult<BookingResponse>.Fail(
                BookingOperationError.Validation, "StartDateTime and EndDateTime are required.");
        }

        var startUtc = start.UtcDateTime;
        var endUtc = end.UtcDateTime;
        if (endUtc <= startUtc)
        {
            return BookingOperationResult<BookingResponse>.Fail(
                BookingOperationError.Validation, "EndDateTime must be later than StartDateTime.");
        }

        if (startUtc.Date != endUtc.Date)
        {
            return BookingOperationResult<BookingResponse>.Fail(
                BookingOperationError.Validation, "A booking must start and end on the same UTC date.");
        }

        if (request.Name.Length > 255)
        {
            return BookingOperationResult<BookingResponse>.Fail(
                BookingOperationError.Validation, "Name must be 255 characters or fewer.");
        }

        var room = await rooms.FindByIdAsync(request.RoomId, cancellationToken);
        if (room is null)
        {
            return BookingOperationResult<BookingResponse>.Fail(
                BookingOperationError.RoomNotFound, "The selected room does not exist.");
        }

        if (await bookings.HasOverlapAsync(request.RoomId, startUtc, endUtc, cancellationToken))
        {
            return BookingOperationResult<BookingResponse>.Fail(
                BookingOperationError.Conflict, "The room is already booked for part of that time.");
        }

        var booking = new Booking
        {
            Id = Guid.NewGuid(),
            RoomId = request.RoomId,
            Name = request.Name.Trim(),
            StartTime = startUtc,
            EndTime = endUtc,
            CreatedAt = DateTime.UtcNow
        };

        try
        {
            await bookings.AddAsync(booking, cancellationToken);
        }
        catch (BookingOverlapException)
        {
            return BookingOperationResult<BookingResponse>.Fail(
                BookingOperationError.Conflict, "The room is already booked for part of that time.");
        }

        return BookingOperationResult<BookingResponse>.Success(ToResponse(booking, room.Name));
    }

    public async Task<BookingOperationResult<bool>> CancelMeetingAsync(
        CancelBookingRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return BookingOperationResult<bool>.Fail(
                BookingOperationError.Validation, "Name is required.");
        }

        var matches = await bookings.FindActiveByNameAsync(request.Name, cancellationToken);
        if (matches.Count == 0)
        {
            return BookingOperationResult<bool>.Fail(
                BookingOperationError.BookingNotFound, "No active booking has that name.");
        }

        if (matches.Count > 1)
        {
            return BookingOperationResult<bool>.Fail(
                BookingOperationError.Conflict,
                "More than one active booking has that name; cancellation is ambiguous.");
        }

        matches[0].CancelledAt = DateTime.UtcNow;
        await bookings.SaveChangesAsync(cancellationToken);
        return BookingOperationResult<bool>.Success(true);
    }

    private static BookingResponse ToResponse(Booking booking) =>
        ToResponse(booking, booking.Room.Name);

    private static BookingResponse ToResponse(Booking booking, string roomName) =>
        new(
            booking.Id,
            booking.Name,
            DateTime.SpecifyKind(booking.StartTime, DateTimeKind.Utc),
            DateTime.SpecifyKind(booking.EndTime, DateTimeKind.Utc),
            roomName);
}
