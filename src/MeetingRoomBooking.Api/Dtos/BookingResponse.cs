namespace MeetingRoomBooking.Api.Dtos;

public sealed record BookingResponse(
    Guid Id,
    string Name,
    DateTime StartTime,
    DateTime EndTime,
    string RoomName);