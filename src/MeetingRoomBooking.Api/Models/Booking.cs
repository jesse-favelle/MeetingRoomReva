namespace MeetingRoomBooking.Api.Models;

public sealed class Booking
{
    public Guid Id { get; set; }
    public int RoomId { get; set; }
    public required string Name { get; set; }
    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? CancelledAt { get; set; }
    public Room Room { get; set; } = null!;
}