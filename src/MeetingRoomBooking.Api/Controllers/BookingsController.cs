using MeetingRoomBooking.Api.Dtos;
using MeetingRoomBooking.Api.Services;
using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;

namespace MeetingRoomBooking.Api.Controllers;

[ApiController]
[Route("meetings")]
public sealed class BookingsController(BookingService bookings) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetMeetings(
        [FromQuery] DateOnly? date,
        [FromQuery] string? timeZone,
        [FromQuery, Range(1, int.MaxValue)] int page = 1,
        [FromQuery, Range(1, 100)] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var selectedTimeZone = TimeZoneInfo.Utc;
        if (date is not null && !string.IsNullOrWhiteSpace(timeZone))
        {
            try
            {
                selectedTimeZone = TimeZoneInfo.FindSystemTimeZoneById(timeZone);
            }
            catch (TimeZoneNotFoundException)
            {
                return BadRequest(new ApiErrorResponse(
                    new ApiError("VALIDATION_ERROR", "timeZone must be a valid time zone identifier.")));
            }
            catch (InvalidTimeZoneException)
            {
                return BadRequest(new ApiErrorResponse(
                    new ApiError("VALIDATION_ERROR", "timeZone must be a valid time zone identifier.")));
            }
        }

        return Ok(await bookings.GetMeetingsAsync(date, selectedTimeZone, page, pageSize, cancellationToken));
    }

    [HttpPost("/meeting")]
    public async Task<IActionResult> CreateMeeting(
        CreateBookingRequest request,
        CancellationToken cancellationToken)
    {
        var result = await bookings.CreateMeetingAsync(request, cancellationToken);
        if (result.Failure is { } failure)
        {
            return ToErrorResponse(failure.Code, failure.Message);
        }

        var meeting = result.Value
            ?? throw new InvalidOperationException("A successful create operation must return the meeting.");
        return Created($"/meetings?date={DateOnly.FromDateTime(meeting.StartTime):yyyy-MM-dd}", meeting);
    }

    [HttpDelete("/meeting")]
    public async Task<IActionResult> CancelMeeting(
        CancelBookingRequest request,
        CancellationToken cancellationToken)
    {
        var result = await bookings.CancelMeetingAsync(request, cancellationToken);
        if (result.Failure is { } failure)
        {
            return ToErrorResponse(failure.Code, failure.Message);
        }

        return NoContent();
    }

    private ObjectResult ToErrorResponse(BookingOperationError error, string message)
    {
        var (statusCode, code) = error switch
        {
            BookingOperationError.Validation => (StatusCodes.Status400BadRequest, "VALIDATION_ERROR"),
            BookingOperationError.RoomNotFound => (StatusCodes.Status404NotFound, "ROOM_NOT_FOUND"),
            BookingOperationError.Conflict => (StatusCodes.Status409Conflict, "BOOKING_CONFLICT"),
            BookingOperationError.BookingNotFound => (StatusCodes.Status404NotFound, "BOOKING_NOT_FOUND"),
            _ => throw new ArgumentOutOfRangeException(nameof(error), error, "Unknown booking error.")
        };

        return StatusCode(statusCode, new ApiErrorResponse(new ApiError(code, message)));
    }
}