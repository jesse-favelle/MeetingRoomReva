using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace MeetingRoomBooking.Tests;

public sealed class TestWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly string databasePath;
    private readonly bool deleteDatabaseOnDispose;

    public TestWebApplicationFactory(string? databasePath = null, bool deleteDatabaseOnDispose = true)
    {
        this.databasePath = databasePath ?? Path.Combine(Path.GetTempPath(), $"meeting-room-{Guid.NewGuid():N}.db");
        this.deleteDatabaseOnDispose = deleteDatabaseOnDispose;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var connectionString = $"Data Source={databasePath};Default Timeout=30";
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = connectionString
            }));
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && deleteDatabaseOnDispose)
        {
            DeleteDatabaseFiles(databasePath);
        }
    }

    public static void DeleteDatabaseFiles(string databasePath)
    {
        foreach (var suffix in new[] { "", "-shm", "-wal" })
        {
            var path = databasePath + suffix;
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }
}