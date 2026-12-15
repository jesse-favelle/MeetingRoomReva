namespace MeetingRoomBooking.Api.Models;

public sealed class Room
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public DateTime CreatedAt { get; set; }
    public ICollection<Booking> Bookings { get; } = new List<Booking>();
}