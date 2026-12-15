using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace MeetingRoomBooking.Tests;

public sealed class RoomsIntegrationTests
{
    [Fact]
    public async Task GetRooms_ReturnsTheThreeSeededRooms()
    {
        using var factory = new TestWebApplicationFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/rooms");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var rooms = await response.Content.ReadFromJsonAsync<List<RoomResponse>>();
        Assert.Equal(["Cedar", "Willow", "Maple"], rooms!.Select(room => room.Name));
    }

    private sealed record RoomResponse(int Id, string Name);
}