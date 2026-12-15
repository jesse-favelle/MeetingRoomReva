using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace MeetingRoomBooking.Api.Data;

public static class DatabaseInitializer
{
    public static async Task InitializeAsync(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        await db.Database.EnsureCreatedAsync();
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TRIGGER IF NOT EXISTS TR_Bookings_NoOverlap_Insert
            BEFORE INSERT ON Bookings
            WHEN NEW.CancelledAt IS NULL AND EXISTS (
                SELECT 1 FROM Bookings
                WHERE RoomId = NEW.RoomId
                  AND CancelledAt IS NULL
                  AND StartTime < NEW.EndTime
                  AND EndTime > NEW.StartTime
            )
            BEGIN
                SELECT RAISE(ABORT, 'Booking overlaps an existing booking');
            END;

            CREATE TRIGGER IF NOT EXISTS TR_Bookings_NoOverlap_Update
            BEFORE UPDATE OF RoomId, StartTime, EndTime, CancelledAt ON Bookings
            WHEN NEW.CancelledAt IS NULL AND EXISTS (
                SELECT 1 FROM Bookings
                WHERE Id <> NEW.Id
                  AND RoomId = NEW.RoomId
                  AND CancelledAt IS NULL
                  AND StartTime < NEW.EndTime
                  AND EndTime > NEW.StartTime
            )
            BEGIN
                SELECT RAISE(ABORT, 'Booking overlaps an existing booking');
            END;
            """);
    }
}
