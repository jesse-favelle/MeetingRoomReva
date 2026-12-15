using MeetingRoomBooking.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace MeetingRoomBooking.Api.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Room> Rooms => Set<Room>();
    public DbSet<Booking> Bookings => Set<Booking>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Room>(entity =>
        {
            entity.ToTable("Rooms");
            entity.HasKey(room => room.Id);
            entity.Property(room => room.Name).HasMaxLength(100).IsRequired();
            entity.HasIndex(room => room.Name).IsUnique();
            entity.Property(room => room.CreatedAt).IsRequired();
            entity.HasData(
                new Room { Id = 1, Name = "Cedar", CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Room { Id = 2, Name = "Willow", CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Room { Id = 3, Name = "Maple", CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) });
        });

        modelBuilder.Entity<Booking>(entity =>
        {
            entity.ToTable("Bookings");
            entity.HasKey(booking => booking.Id);
            entity.Property(booking => booking.Id).ValueGeneratedNever();
            entity.Property(booking => booking.Name).HasMaxLength(255).IsRequired();
            entity.Property(booking => booking.StartTime).IsRequired();
            entity.Property(booking => booking.EndTime).IsRequired();
            entity.Property(booking => booking.CreatedAt).IsRequired();
            entity.HasOne(booking => booking.Room)
                .WithMany(room => room.Bookings)
                .HasForeignKey(booking => booking.RoomId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(booking => new { booking.RoomId, booking.StartTime, booking.EndTime });
        });
    }
}