namespace MeetingRoomBooking.Api.Services;

public enum BookingOperationError
{
    Validation,
    RoomNotFound,
    Conflict,
    BookingNotFound
}

public sealed record BookingOperationFailure(BookingOperationError Code, string Message);

public sealed record BookingOperationResult<T>(T? Value, BookingOperationFailure? Failure)
{
    public static BookingOperationResult<T> Success(T value) => new(value, null);

    public static BookingOperationResult<T> Fail(BookingOperationError error, string message) =>
        new(default, new BookingOperationFailure(error, message));
}
