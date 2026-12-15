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
        TimeZoneInfo timeZone,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var (startTime, endTime) = GetUtcDateRange(date, timeZone);
        var totalItems = await bookings.CountActiveAsync(startTime, endTime, cancellationToken);
        var offset = (long)(page - 1) * pageSize;
        IReadOnlyList<Booking> records = offset > int.MaxValue
            ? Array.Empty<Booking>()
            : await bookings.GetActivePageAsync(startTime, endTime, (int)offset, pageSize, cancellationToken);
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

        var startLocalDate = start.Date;
        var endLocalDate = end.Date;
        if (!string.IsNullOrWhiteSpace(request.TimeZone))
        {
            TimeZoneInfo bookingTimeZone;
            try
            {
                bookingTimeZone = TimeZoneInfo.FindSystemTimeZoneById(request.TimeZone);
            }
            catch (TimeZoneNotFoundException)
            {
                return BookingOperationResult<BookingResponse>.Fail(
                    BookingOperationError.Validation, "TimeZone must be a valid time zone identifier.");
            }
            catch (InvalidTimeZoneException)
            {
                return BookingOperationResult<BookingResponse>.Fail(
                    BookingOperationError.Validation, "TimeZone must be a valid time zone identifier.");
            }

            startLocalDate = TimeZoneInfo.ConvertTime(start, bookingTimeZone).Date;
            endLocalDate = TimeZoneInfo.ConvertTime(end, bookingTimeZone).Date;
        }

        if (startLocalDate != endLocalDate)
        {
            return BookingOperationResult<BookingResponse>.Fail(
                BookingOperationError.Validation, "A booking must start and end on the same date in its time zone.");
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
        if (request.Id == Guid.Empty)
        {
            return BookingOperationResult<bool>.Fail(
                BookingOperationError.Validation, "Id is required.");
        }

        var booking = await bookings.FindActiveByIdAsync(request.Id, cancellationToken);
        if (booking is null)
        {
            return BookingOperationResult<bool>.Fail(
                BookingOperationError.BookingNotFound, "No active booking has that ID.");
        }

        booking.CancelledAt = DateTime.UtcNow;
        await bookings.SaveChangesAsync(cancellationToken);
        return BookingOperationResult<bool>.Success(true);
    }

    private static (DateTime? Start, DateTime? End) GetUtcDateRange(
        DateOnly? date,
        TimeZoneInfo timeZone)
    {
        if (date is not { } selectedDate)
        {
            return (null, null);
        }

        var localStart = selectedDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        var localEnd = selectedDate.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        return (
            TimeZoneInfo.ConvertTimeToUtc(localStart, timeZone),
            TimeZoneInfo.ConvertTimeToUtc(localEnd, timeZone));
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
