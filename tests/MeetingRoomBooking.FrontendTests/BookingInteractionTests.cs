using System.Text.Json;
using Microsoft.Playwright;
using Microsoft.Playwright.Xunit;

namespace MeetingRoomBooking.FrontendTests;

public sealed class BookingInteractionTests : PageTest
{
    [Fact]
    public async Task UserCanBookARoomAndSeeItInTheMeetingList()
    {
        var webRoot = Path.Combine(AppContext.BaseDirectory, "wwwroot");
        var index = await File.ReadAllTextAsync(Path.Combine(webRoot, "index.html"));
        var scripts = await File.ReadAllTextAsync(Path.Combine(webRoot, "app.js"));
        var api = await File.ReadAllTextAsync(Path.Combine(webRoot, "api.js"));
        var styles = await File.ReadAllTextAsync(Path.Combine(webRoot, "styles.css"));
        var meetings = new List<Meeting>();
        var meetingRequests = new List<string>();

        await Page.RouteAsync("http://meeting-room.test/**", async route =>
        {
            var request = route.Request;
            var path = new Uri(request.Url).AbsolutePath;
            if (path == "/")
            {
                await route.FulfillAsync(new() { Status = 200, ContentType = "text/html", Body = index });
            }
            else if (path == "/styles.css")
            {
                await route.FulfillAsync(new() { Status = 200, ContentType = "text/css", Body = styles });
            }
            else if (path == "/app.js")
            {
                await route.FulfillAsync(new() { Status = 200, ContentType = "text/javascript", Body = scripts });
            }
            else if (path == "/api.js")
            {
                await route.FulfillAsync(new() { Status = 200, ContentType = "text/javascript", Body = api });
            }
            else if (path == "/rooms")
            {
                await route.FulfillAsync(new()
                {
                    Status = 200,
                    ContentType = "application/json",
                    Body = """[{"id":1,"name":"Cedar"},{"id":2,"name":"Willow"},{"id":3,"name":"Maple"}]"""
                });
            }
            else if (path == "/meetings" && request.Method == "GET")
            {
                meetingRequests.Add(request.Url);
                var query = new Uri(request.Url).Query;
                var page = int.Parse(ReadQueryValue(query, "page"));
                var pageSize = int.Parse(ReadQueryValue(query, "pageSize"));
                var matchingMeetings = meetings.ToList();
                if (string.IsNullOrEmpty(System.Web.HttpUtility.ParseQueryString(query).Get("date")) &&
                    meetings.Count > 0)
                {
                    matchingMeetings.AddRange(Enumerable.Range(1, 20).Select(index => new Meeting(
                        $"All-day meeting {index}",
                        new DateTime(2026, 1, 15, 11, 0, 0, DateTimeKind.Utc).AddMinutes(index),
                        new DateTime(2026, 1, 15, 11, 30, 0, DateTimeKind.Utc).AddMinutes(index),
                        "Willow")));
                }

                var pageItems = matchingMeetings.Skip((page - 1) * pageSize).Take(pageSize);
                await route.FulfillAsync(new()
                {
                    Status = 200,
                    ContentType = "application/json",
                    Body = JsonSerializer.Serialize(new
                    {
                        items = pageItems,
                        page,
                        pageSize,
                        totalItems = matchingMeetings.Count,
                        totalPages = (int)Math.Ceiling((double)matchingMeetings.Count / pageSize)
                    }, new JsonSerializerOptions(JsonSerializerDefaults.Web))
                });
            }
            else if (path == "/meeting" && request.Method == "POST")
            {
                using var body = JsonDocument.Parse(request.PostData!);
                var booking = body.RootElement;
                meetings.Add(new Meeting(
                    booking.GetProperty("name").GetString()!,
                    booking.GetProperty("startDateTime").GetDateTime(),
                    booking.GetProperty("endDateTime").GetDateTime(),
                    "Cedar"));
                await route.FulfillAsync(new() { Status = 201, ContentType = "application/json", Body = "{}" });
            }
            else
            {
                await route.FulfillAsync(new() { Status = 404, Body = "Not found" });
            }
        });

        await Page.GotoAsync("http://meeting-room.test/");
        Assert.Equal(0, await Page.Locator(".topbar, .intro, .heading-icon").CountAsync());
        await Page.Locator("#booking-name").FillAsync("Design review");
        await Page.Locator("#booking-date").FillAsync("2026-01-15");
        await Page.Locator("#start-time").FillAsync("23:30");
        await Page.Locator("#end-time").FillAsync("23:59");
        await Page.Locator("#room-id").SelectOptionAsync("1");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Book this room" }).ClickAsync();

        await Assertions.Expect(Page.GetByRole(AriaRole.Status).Filter(new() { HasText = "Your room is booked" }))
            .ToBeVisibleAsync();
        await Assertions.Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Design review" })).ToBeVisibleAsync();
        var expectedStart = await Page.EvaluateAsync<string>(
            "value => new Intl.DateTimeFormat(undefined, { hour: 'numeric', minute: '2-digit', timeZoneName: 'short' }).format(new Date(value))",
            meetings[0].StartTime.ToString("O"));
        var expectedEnd = await Page.EvaluateAsync<string>(
            "value => new Intl.DateTimeFormat(undefined, { hour: 'numeric', minute: '2-digit', timeZoneName: 'short' }).format(new Date(value))",
            meetings[0].EndTime.ToString("O"));
        await Assertions.Expect(Page.Locator(".meeting-time").First).ToContainTextAsync(expectedStart);
        await Assertions.Expect(Page.Locator(".meeting-time").First).ToContainTextAsync(expectedEnd);
        var expectedDate = await Page.EvaluateAsync<string>(
            "value => new Intl.DateTimeFormat(undefined, { weekday: 'short', year: 'numeric', month: 'short', day: 'numeric' }).format(new Date(value))",
            meetings[0].StartTime.ToString("O"));
        await Assertions.Expect(Page.Locator(".meeting-date").First).ToHaveTextAsync(expectedDate);
        var dateQuery = new Uri(meetingRequests[^1]).Query;
        Assert.Equal("2026-01-15", ReadQueryValue(dateQuery, "date"));
        Assert.Equal(
            await Page.EvaluateAsync<string>("Intl.DateTimeFormat().resolvedOptions().timeZone"),
            ReadQueryValue(dateQuery, "timeZone"));
        Assert.Single(meetings);
        Assert.Equal("Cedar", meetings[0].RoomName);

        await Page.Locator("#meeting-scope").SelectOptionAsync("all");
        Assert.False(await Page.Locator("#meeting-day-filter").IsVisibleAsync());
        Assert.DoesNotContain("date=", meetingRequests[^1]);
        Assert.DoesNotContain("timeZone=", meetingRequests[^1]);
        Assert.Contains("page=1", meetingRequests[^1]);
        await Assertions.Expect(Page.Locator("#page-info")).ToHaveTextAsync("Page 1 of 2 · 21 meetings");
        await Page.Locator("#next-page").ClickAsync();
        await Assertions.Expect(Page.Locator("#page-info")).ToHaveTextAsync("Page 2 of 2 · 21 meetings");
        await Assertions.Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "All-day meeting 20" }))
            .ToBeVisibleAsync();
    }

    private static string ReadQueryValue(string query, string name) =>
        System.Web.HttpUtility.ParseQueryString(query).Get(name)!;

    private sealed record Meeting(string Name, DateTime StartTime, DateTime EndTime, string RoomName);
}