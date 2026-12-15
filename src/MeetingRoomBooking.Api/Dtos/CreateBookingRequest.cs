using System.ComponentModel.DataAnnotations;

namespace MeetingRoomBooking.Api.Dtos;

public sealed class CreateBookingRequest
{
    [Required, StringLength(255, MinimumLength = 1)]
    public string Name { get; init; } = "";

    public DateTimeOffset? StartDateTime { get; init; }
    public DateTimeOffset? EndDateTime { get; init; }
    public int RoomId { get; init; }
    public string? TimeZone { get; init; }
}