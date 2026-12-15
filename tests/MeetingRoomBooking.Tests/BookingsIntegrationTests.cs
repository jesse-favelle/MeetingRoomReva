using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MeetingRoomBooking.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace MeetingRoomBooking.Tests;

public sealed class BookingsIntegrationTests
{
    private const string Day = "2026-01-15";

    [Fact]
    public async Task CreateMeeting_PersistsBookingAndReturnsMeetingDetails()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/meeting", NewBooking("Planning", "10:00", "11:00"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var meeting = await response.Content.ReadFromJsonAsync<MeetingResponse>();
        Assert.Equal("Planning", meeting!.Name);
        Assert.Equal("Cedar", meeting.RoomName);
        Assert.Equal(DateTime.Parse($"{Day}T10:00:00Z").ToUniversalTime(), meeting.StartTime.ToUniversalTime());
        var bookings = await ReadBookings(factory);
        var persisted = Assert.Single(bookings);
        Assert.Equal(meeting.Id, persisted.Id);
        Assert.Null(persisted.CancelledAt);
    }

    [Fact]
    public async Task GetMeetings_FiltersBookingsToSelectedDay()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateClient();
        await client.PostAsJsonAsync("/meeting", NewBooking("Monday", "10:00", "11:00"));
        await client.PostAsJsonAsync("/meeting", NewBooking("Tuesday", "10:00", "11:00", day: "2026-01-16"));

        var response = await client.GetAsync($"/meetings?date={Day}");
        var meetings = await response.Content.ReadFromJsonAsync<PagedMeetingsResponse>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, meetings!.TotalItems);
        Assert.Equal("Monday", Assert.Single(meetings.Items).Name);
    }

    [Fact]
    public async Task GetMeetings_IncludesBookingStartingAtMidnightOnlyOnItsUtcDay()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync(
            "/meeting", NewBooking("Midnight", "00:00", "01:00", day: "2026-01-16"));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var previousDay = await client.GetFromJsonAsync<PagedMeetingsResponse>("/meetings?date=2026-01-15");
        var selectedDay = await client.GetFromJsonAsync<PagedMeetingsResponse>("/meetings?date=2026-01-16");

        Assert.Empty(previousDay!.Items);
        Assert.Equal("Midnight", Assert.Single(selectedDay!.Items).Name);
    }

    [Fact]
    public async Task GetMeetings_FiltersUsingBrowserTimezoneAcrossUtcDateBoundary()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync("/meeting", new CreateMeetingRequest(
            "Late local meeting",
            DateTimeOffset.Parse("2026-01-16T07:30:00Z"),
            DateTimeOffset.Parse("2026-01-16T07:59:00Z"),
            1));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var localDay = await client.GetFromJsonAsync<PagedMeetingsResponse>(
            "/meetings?date=2026-01-15&timeZone=America%2FLos_Angeles");
        var followingLocalDay = await client.GetFromJsonAsync<PagedMeetingsResponse>(
            "/meetings?date=2026-01-16&timeZone=America%2FLos_Angeles");

        Assert.Equal("Late local meeting", Assert.Single(localDay!.Items).Name);
        Assert.Empty(followingLocalDay!.Items);
    }

    [Fact]
    public async Task GetMeetings_RejectsUnknownTimezone()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/meetings?date=2026-01-15&timeZone=Not_A_Time_Zone");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task GetMeetings_WithoutDateReturnsAllMeetingsInPages()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateClient();
        await client.PostAsJsonAsync("/meeting", NewBooking("First", "10:00", "11:00", day: "2026-01-15"));
        await client.PostAsJsonAsync("/meeting", NewBooking("Second", "10:00", "11:00", day: "2026-01-16"));
        await client.PostAsJsonAsync("/meeting", NewBooking("Third", "10:00", "11:00", day: "2026-01-17"));

        var firstPage = await client.GetFromJsonAsync<PagedMeetingsResponse>("/meetings?page=1&pageSize=2");
        var secondPage = await client.GetFromJsonAsync<PagedMeetingsResponse>("/meetings?page=2&pageSize=2");

        Assert.Equal(3, firstPage!.TotalItems);
        Assert.Equal(2, firstPage.TotalPages);
        Assert.Equal(1, firstPage.Page);
        Assert.Equal(2, firstPage.PageSize);
        Assert.Equal(["First", "Second"], firstPage.Items.Select(meeting => meeting.Name));
        Assert.Equal(2, secondPage!.Page);
        Assert.Equal(["Third"], secondPage.Items.Select(meeting => meeting.Name));
    }

    [Theory]
    [InlineData("page=0")]
    [InlineData("pageSize=0")]
    [InlineData("pageSize=101")]
    public async Task GetMeetings_RejectsInvalidPaginationParameters(string query)
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync($"/meetings?{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("10:00", "11:00")]
    [InlineData("09:30", "11:30")]
    [InlineData("10:15", "10:45")]
    [InlineData("09:30", "10:15")]
    [InlineData("10:45", "11:30")]
    public async Task CreateMeeting_RejectsEveryOverlapShape(string start, string end)
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsJsonAsync("/meeting", NewBooking("Existing", "10:00", "11:00"))).StatusCode);

        var response = await client.PostAsJsonAsync("/meeting", NewBooking("Overlapping", start, end));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Single(await ReadBookings(factory));
    }

    [Fact]
    public async Task CreateMeeting_AllowsBookingsAdjacentBeforeAndAfter()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateClient();
        await client.PostAsJsonAsync("/meeting", NewBooking("Middle", "10:00", "11:00"));

        var after = await client.PostAsJsonAsync("/meeting", NewBooking("After", "11:00", "12:00"));
        var before = await client.PostAsJsonAsync("/meeting", NewBooking("Before", "09:00", "10:00"));

        Assert.Equal(HttpStatusCode.Created, after.StatusCode);
        Assert.Equal(HttpStatusCode.Created, before.StatusCode);
        Assert.Equal(3, (await ReadBookings(factory)).Count);
    }

    [Fact]
    public async Task CreateMeeting_AllowsIdenticalTimesInDifferentRooms()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateClient();
        await client.PostAsJsonAsync("/meeting", NewBooking("Cedar", "10:00", "11:00", roomId: 1));

        var response = await client.PostAsJsonAsync("/meeting", NewBooking("Willow", "10:00", "11:00", roomId: 2));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(2, (await ReadBookings(factory)).Count);
    }

    [Fact]
    public async Task CreateMeeting_ReturnsNotFoundForNonexistentRoom()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/meeting", NewBooking("Unknown room", "10:00", "11:00", roomId: 99));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Empty(await ReadBookings(factory));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   \t ")]
    public async Task CreateMeeting_RejectsEmptyOrWhitespaceNames(string name)
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/meeting", NewBooking("Valid", "10:00", "11:00") with { Name = name });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(await ReadBookings(factory));
    }

    [Theory]
    [InlineData("10:00", "10:00", Day)]
    [InlineData("11:00", "10:00", Day)]
    [InlineData("23:30", "00:30", "2026-01-15")]
    public async Task CreateMeeting_RejectsInvalidOrMultiDayTimeRanges(string start, string end, string day)
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateClient();
        var request = NewBooking("Invalid", start, end, day: day);
        if (start == "23:30")
        {
            request = request with { EndDateTime = DateTimeOffset.Parse("2026-01-16T00:30:00Z") };
        }

        var response = await client.PostAsJsonAsync("/meeting", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(await ReadBookings(factory));
    }

    [Fact]
    public async Task CancelMeeting_ReleasesSlotAndRetainsCancelledRecord()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateClient();
        var created = await client.PostAsJsonAsync("/meeting", NewBooking("Weekly sync", "10:00", "11:00"));
        var meeting = await created.Content.ReadFromJsonAsync<MeetingResponse>();

        var cancellation = await SendDelete(client, new { id = meeting!.Id });
        var replacement = await client.PostAsJsonAsync("/meeting", NewBooking("Replacement", "10:00", "11:00"));

        Assert.Equal(HttpStatusCode.NoContent, cancellation.StatusCode);
        Assert.Equal(HttpStatusCode.Created, replacement.StatusCode);
        var persisted = await ReadBookings(factory);
        Assert.Equal(2, persisted.Count);
        Assert.Single(persisted, booking => booking.CancelledAt is not null);
        Assert.Single(persisted, booking => booking.CancelledAt is null);
        var activeMeetings = await client.GetFromJsonAsync<PagedMeetingsResponse>($"/meetings?date={Day}");
        Assert.Equal("Replacement", Assert.Single(activeMeetings!.Items).Name);
    }

    [Fact]
    public async Task CancelMeeting_RepeatedCancellationReturnsNotFound()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateClient();
        var created = await client.PostAsJsonAsync("/meeting", NewBooking("One-time", "10:00", "11:00"));
        var meeting = await created.Content.ReadFromJsonAsync<MeetingResponse>();

        Assert.Equal(HttpStatusCode.NoContent,
            (await SendDelete(client, new { id = meeting!.Id })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await SendDelete(client, new { id = meeting.Id })).StatusCode);
        Assert.Single(await ReadBookings(factory));
    }

    [Fact]
    public async Task CancelMeeting_CancelsOnlyTheSelectedBookingWhenNamesAreRepeated()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateClient();
        var firstResponse = await client.PostAsJsonAsync("/meeting", NewBooking("Daily sync", "10:00", "11:00"));
        var secondResponse = await client.PostAsJsonAsync("/meeting", NewBooking("Daily sync", "12:00", "13:00"));
        var first = await firstResponse.Content.ReadFromJsonAsync<MeetingResponse>();
        var second = await secondResponse.Content.ReadFromJsonAsync<MeetingResponse>();

        var cancellation = await SendDelete(client, new { id = first!.Id });
        var activeMeetings = await client.GetFromJsonAsync<PagedMeetingsResponse>($"/meetings?date={Day}");

        Assert.Equal(HttpStatusCode.NoContent, cancellation.StatusCode);
        Assert.Equal(second!.Id, Assert.Single(activeMeetings!.Items).Id);
    }

    [Fact]
    public async Task CancelMeeting_ReturnsNotFoundForUnknownId()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.NotFound,
            (await SendDelete(client, new { id = Guid.NewGuid() })).StatusCode);
    }

    [Fact]
    public async Task CreateMeeting_NormalizesOffsetTimestampsToUtc()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/meeting", new CreateMeetingRequest(
            "Offset meeting",
            DateTimeOffset.Parse("2026-01-15T12:00:00+02:00"),
            DateTimeOffset.Parse("2026-01-15T13:00:00+02:00"),
            1));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var meeting = await response.Content.ReadFromJsonAsync<MeetingResponse>();
        Assert.Equal(DateTimeKind.Utc, meeting!.StartTime.Kind);
        Assert.Equal(DateTimeOffset.Parse("2026-01-15T10:00:00Z").UtcDateTime, meeting.StartTime);
        Assert.Equal(DateTimeOffset.Parse("2026-01-15T11:00:00Z").UtcDateTime, meeting.EndTime);
    }

    [Fact]
    public async Task CreateMeeting_ValidatesSameDayInProvidedTimezone()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/meeting", new CreateMeetingRequest(
            "Late local meeting",
            DateTimeOffset.Parse("2026-01-16T07:30:00Z"),
            DateTimeOffset.Parse("2026-01-16T07:59:00Z"),
            1,
            "America/Los_Angeles"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task CreateMeeting_AllowsCrossUtcDateBoundaryOnSameLocalDate()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/meeting", new CreateMeetingRequest(
            "Late evening",
            DateTimeOffset.Parse("2026-01-15T13:26:00-05:00"),
            DateTimeOffset.Parse("2026-01-15T23:29:00-05:00"),
            1));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var meeting = await response.Content.ReadFromJsonAsync<MeetingResponse>();
        Assert.Equal(DateTimeOffset.Parse("2026-01-15T18:26:00Z").UtcDateTime, meeting!.StartTime);
        Assert.Equal(DateTimeOffset.Parse("2026-01-16T04:29:00Z").UtcDateTime, meeting.EndTime);
    }

    [Fact]
    public async Task Database_PersistsBookingsAcrossApplicationRestarts()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"meeting-room-restart-{Guid.NewGuid():N}.db");
        try
        {
            using (var firstFactory = new TestWebApplicationFactory(databasePath, deleteDatabaseOnDispose: false))
            using (var firstClient = firstFactory.CreateClient())
            {
                var response = await firstClient.PostAsJsonAsync(
                    "/meeting", NewBooking("Persistent", "10:00", "11:00"));
                Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            }

            using var secondFactory = new TestWebApplicationFactory(databasePath, deleteDatabaseOnDispose: false);
            using var secondClient = secondFactory.CreateClient();
            var persisted = await secondClient.GetFromJsonAsync<PagedMeetingsResponse>($"/meetings?date={Day}");

            Assert.Equal("Persistent", Assert.Single(persisted!.Items).Name);
        }
        finally
        {
            TestWebApplicationFactory.DeleteDatabaseFiles(databasePath);
        }
    }

    [Fact]
    public async Task Database_SeedingRepeatedAcrossRestartsDoesNotDuplicateRooms()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"meeting-room-seed-{Guid.NewGuid():N}.db");
        try
        {
            using (var firstFactory = new TestWebApplicationFactory(databasePath, deleteDatabaseOnDispose: false))
            using (var firstClient = firstFactory.CreateClient())
            {
                Assert.Equal(3, (await firstClient.GetFromJsonAsync<JsonElement[]>("/rooms"))!.Length);
            }

            using var secondFactory = new TestWebApplicationFactory(databasePath, deleteDatabaseOnDispose: false);
            using var secondClient = secondFactory.CreateClient();

            Assert.Equal(3, (await secondClient.GetFromJsonAsync<JsonElement[]>("/rooms"))!.Length);
        }
        finally
        {
            TestWebApplicationFactory.DeleteDatabaseFiles(databasePath);
        }
    }

    [Fact]
    public async Task ConcurrentOverlappingRequests_OnlyOneBookingIsCreated()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateClient();
        var request = NewBooking("Concurrent meeting", "10:00", "11:00");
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
        Assert.Equal(1, await ReadBookingCount(factory));
        Assert.Single(await ReadBookings(factory), booking => booking.CancelledAt is null);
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
        var originalResponse = await client.PostAsJsonAsync("/meeting", NewBooking("Original", "10:00", "11:00"));
        var original = await originalResponse.Content.ReadFromJsonAsync<MeetingResponse>();

        var barrier = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        async Task<HttpResponseMessage> CancelAfterBarrier()
        {
            await barrier.Task;
            return await client.SendAsync(new HttpRequestMessage(HttpMethod.Delete, "/meeting")
            {
                Content = JsonContent.Create(new { id = original!.Id })
            });
        }

        async Task<HttpResponseMessage> CreateAfterBarrier()
        {
            await barrier.Task;
            return await client.PostAsJsonAsync("/meeting", NewBooking("Replacement", "10:00", "11:00"));
        }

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
    }

    private static async Task<HttpResponseMessage[]> SendBookingsTogether(
        HttpClient client,
        IReadOnlyList<CreateMeetingRequest> requests)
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

    private static async Task<int> ReadBookingCount(TestWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Bookings.CountAsync();
    }

    private static Task<HttpResponseMessage> SendDelete(HttpClient client, object body) =>
        client.SendAsync(new HttpRequestMessage(HttpMethod.Delete, "/meeting")
        {
            Content = JsonContent.Create(body)
        });

    private static CreateMeetingRequest NewBooking(
        string name,
        string start,
        string end,
        int roomId = 1,
        string day = Day) =>
        new(
            name,
            DateTimeOffset.Parse($"{day}T{start}:00Z"),
            DateTimeOffset.Parse($"{day}T{end}:00Z"),
            roomId);

    private static async Task<List<BookingState>> ReadBookings(TestWebApplicationFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Bookings.AsNoTracking()
            .OrderBy(booking => booking.Id)
            .Select(booking => new BookingState(booking.Id, booking.CancelledAt))
            .ToListAsync();
    }

    private sealed record CreateMeetingRequest(
        string Name,
        DateTimeOffset StartDateTime,
        DateTimeOffset EndDateTime,
        int RoomId,
        string? TimeZone = null);

    private sealed record PagedMeetingsResponse(
        List<MeetingResponse> Items,
        int Page,
        int PageSize,
        int TotalItems,
        int TotalPages);

    private sealed record MeetingResponse(Guid Id, string Name, DateTime StartTime, DateTime EndTime, string RoomName);
    private sealed record BookingState(Guid Id, DateTime? CancelledAt);
}