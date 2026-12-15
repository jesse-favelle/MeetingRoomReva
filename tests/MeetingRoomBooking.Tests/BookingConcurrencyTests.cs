using System.Net;
using System.Net.Http.Json;
using MeetingRoomBooking.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace MeetingRoomBooking.Tests;

public sealed class BookingConcurrencyTests
{
    [Fact]
    public async Task ConcurrentOverlappingRequests_OnlyOneBookingIsCreated()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateClient();
        var request = new
        {
            name = "Concurrent meeting",
            startDateTime = DateTimeOffset.Parse("2026-01-15T10:00:00Z"),
            endDateTime = DateTimeOffset.Parse("2026-01-15T11:00:00Z"),
            roomId = 1
        };
        var barrier = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<HttpResponseMessage> SendBooking()
        {
            await barrier.Task;
            return await client.PostAsJsonAsync("/meeting", request);
        }

        var firstRequest = SendBooking();
        var secondRequest = SendBooking();
        barrier.SetResult();
        var responses = await Task.WhenAll(firstRequest, secondRequest);

        Assert.Equal(1, responses.Count(response => response.StatusCode == HttpStatusCode.Created));
        Assert.Equal(1, responses.Count(response => response.StatusCode == HttpStatusCode.Conflict));
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await db.Bookings.CountAsync());
        Assert.Equal(1, await db.Bookings.CountAsync(booking => booking.CancelledAt == null));
    }

    [Fact]
    public async Task ConcurrentAdjacentBookings_BothSucceed()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateClient();

        var responses = await SendBookingsTogether(client,
        [
            NewBooking("First", "10:00", "11:00"),
            NewBooking("Second", "11:00", "12:00")
        ]);

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.Created, response.StatusCode));
        Assert.Equal(2, await ReadBookingCount(factory));
    }

    [Fact]
    public async Task ConcurrentBookingsInDifferentRooms_BothSucceed()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateClient();

        var responses = await SendBookingsTogether(client,
        [
            NewBooking("Cedar", "10:00", "11:00", roomId: 1),
            NewBooking("Willow", "10:00", "11:00", roomId: 2)
        ]);

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.Created, response.StatusCode));
        Assert.Equal(2, await ReadBookingCount(factory));
    }

    [Fact]
    public async Task ManyConcurrentOverlappingRequests_OnlyOneBookingIsSaved()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateClient();
        var requests = Enumerable.Range(1, 8)
            .Select(index => NewBooking($"Concurrent {index}", "10:00", "11:00"))
            .ToArray();

        var responses = await SendBookingsTogether(client, requests);

        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Created);
        Assert.Equal(7, responses.Count(response => response.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal(1, await ReadBookingCount(factory));
    }

    [Fact]
    public async Task ConcurrentCancellationAndCreation_NeverLeavesOverlappingActiveBookings()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateClient();
        await client.PostAsJsonAsync("/meeting", NewBooking("Original", "10:00", "11:00"));

        var barrier = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cancellationTask = CancelAfterBarrier();
        var creationTask = CreateAfterBarrier();
        barrier.SetResult();
        var cancellation = await cancellationTask;
        var creation = await creationTask;

        Assert.Equal(HttpStatusCode.NoContent, cancellation.StatusCode);
        Assert.True(creation.StatusCode is HttpStatusCode.Created or HttpStatusCode.Conflict);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var activeBookings = await db.Bookings
            .Where(booking => booking.CancelledAt == null)
            .ToListAsync();
        Assert.True(activeBookings.Count <= 1);
        Assert.Equal(creation.StatusCode == HttpStatusCode.Created ? 1 : 0, activeBookings.Count);

        async Task<HttpResponseMessage> CancelAfterBarrier()
        {
            await barrier.Task;
            return await client.SendAsync(new HttpRequestMessage(HttpMethod.Delete, "/meeting")
            {
                Content = JsonContent.Create(new { name = "Original" })
            });
        }

        async Task<HttpResponseMessage> CreateAfterBarrier()
        {
            await barrier.Task;
            return await client.PostAsJsonAsync("/meeting", NewBooking("Replacement", "10:00", "11:00"));
        }
    }

    private static async Task<HttpResponseMessage[]> SendBookingsTogether(
        HttpClient client,
        IReadOnlyList<BookingRequest> requests)
    {
        var barrier = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var tasks = requests.Select(async request =>
        {
            await barrier.Task;
            return await client.PostAsJsonAsync("/meeting", request);
        }).ToArray();

        barrier.SetResult();
        return await Task.WhenAll(tasks);
    }

    private static BookingRequest NewBooking(string name, string start, string end, int roomId = 1) =>
        new(
            name,
            DateTimeOffset.Parse($"2026-01-15T{start}:00Z"),
            DateTimeOffset.Parse($"2026-01-15T{end}:00Z"),
            roomId);

    private static async Task<int> ReadBookingCount(TestWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Bookings.CountAsync();
    }

    private sealed record BookingRequest(
        string Name,
        DateTimeOffset StartDateTime,
        DateTimeOffset EndDateTime,
        int RoomId);
}