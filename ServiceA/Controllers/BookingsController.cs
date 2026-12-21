using Grpc.Core;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Scm.Capacity.V1;
using ServiceA.Models;
using ServiceA.Services;
using System.Text.Json;

namespace ServiceA.Controllers;

[ApiController]
[Route("api/bookings")]
public class BookingsController : ControllerBase
{
    private readonly BookingStore _store;
    private readonly CapacityService.CapacityServiceClient _capacityClient;
    private readonly WebSocketSubscriptionManager _subscriptions;

    public BookingsController(
        BookingStore store,
        CapacityService.CapacityServiceClient capacityClient,
        WebSocketSubscriptionManager subscriptions)
    {
        _store = store;
        _capacityClient = capacityClient;
        _subscriptions = subscriptions;
    }

    /// <summary>Creates a booking for 1 to 3 event seats.</summary>
    [ProducesResponseType(typeof(Booking), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    [HttpPost]
    public async Task<ActionResult<Booking>> CreateBooking(Booking booking)
    {
        if (string.IsNullOrWhiteSpace(booking.ResourceId))
        {
            return BadRequest("ResourceId is required.");
        }

        if (booking.Seats < 1 || booking.Seats > 3)
        {
            return BadRequest("A booking must have between 1 and 3 seats.");
        }

        booking.Id = Guid.NewGuid();
        booking.Status = "Active";

        CapacityReply capacityReply;

        try
        {
            capacityReply = await _capacityClient.ReserveAsync(new ReservationRequest
            {
                TransactionId = booking.Id.ToString(),
                ResourceId = booking.ResourceId,
                Seats = booking.Seats
            });
        }
        catch (RpcException ex)
        {
            return ex.StatusCode switch
            {
                Grpc.Core.StatusCode.InvalidArgument => BadRequest(ex.Status.Detail),
                Grpc.Core.StatusCode.NotFound => NotFound(ex.Status.Detail),
                Grpc.Core.StatusCode.AlreadyExists => Conflict(ex.Status.Detail),
                Grpc.Core.StatusCode.ResourceExhausted => Conflict(ex.Status.Detail),
                _ => StatusCode(
                    StatusCodes.Status503ServiceUnavailable,
                    "The capacity service is unavailable.")
            };
        }

        _store.Bookings.Add(booking.Id, booking);

        await NotifySubscribersAsync(
            booking.Id.ToString(),
            booking.ResourceId,
            "created",
            capacityReply.RemainingCapacity);

        return Created($"/api/bookings/{booking.Id}", booking);
    }

    /// <summary>Gets a booking by its ID.</summary>
    [ProducesResponseType(typeof(Booking), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [HttpGet("{id:guid}")]
    public ActionResult<Booking> GetBooking(Guid id)
    {
        if (!_store.Bookings.TryGetValue(id, out var booking))
        {
            return NotFound();
        }

        return Ok(booking);
    }

    /// <summary>Updates a booking's resource ID and seat count.</summary>
    [ProducesResponseType(typeof(Booking), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    [Authorize(Roles = "Administrator")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<Booking>> UpdateBooking(
        Guid id,
        Booking updatedBooking)
    {
        if (!_store.Bookings.TryGetValue(id, out var existingBooking))
        {
            return NotFound();
        }

        if (string.IsNullOrWhiteSpace(updatedBooking.ResourceId))
        {
            return BadRequest("ResourceId is required.");
        }

        if (updatedBooking.Seats < 1 || updatedBooking.Seats > 3)
        {
            return BadRequest("A booking must have between 1 and 3 seats.");
        }

        var oldResourceId = existingBooking.ResourceId;
        CapacityReply capacityReply;
        AvailabilityReply? oldResourceAvailability = null;

        try
        {
            capacityReply = await _capacityClient.AdjustAsync(new AdjustmentRequest
            {
                TransactionId = id.ToString(),
                OldResourceId = oldResourceId,
                NewResourceId = updatedBooking.ResourceId,
                OldSeats = existingBooking.Seats,
                NewSeats = updatedBooking.Seats
            });

            if (oldResourceId != updatedBooking.ResourceId)
            {
                oldResourceAvailability = await _capacityClient.GetAvailabilityAsync(
                    new AvailabilityRequest { ResourceId = oldResourceId });
            }
        }
        catch (RpcException ex)
        {
            return ex.StatusCode switch
            {
                Grpc.Core.StatusCode.InvalidArgument => BadRequest(ex.Status.Detail),
                Grpc.Core.StatusCode.NotFound => NotFound(ex.Status.Detail),
                Grpc.Core.StatusCode.FailedPrecondition => Conflict(ex.Status.Detail),
                Grpc.Core.StatusCode.ResourceExhausted => Conflict(ex.Status.Detail),
                _ => StatusCode(
                    StatusCodes.Status503ServiceUnavailable,
                    "The capacity service is unavailable.")
            };
        }

        existingBooking.ResourceId = updatedBooking.ResourceId;
        existingBooking.Seats = updatedBooking.Seats;

        if (oldResourceAvailability is not null)
        {
            await NotifySubscribersAsync(
                id.ToString(),
                oldResourceId,
                "updated",
                oldResourceAvailability.RemainingCapacity);
        }

        await NotifySubscribersAsync(
            id.ToString(),
            updatedBooking.ResourceId,
            "updated",
            capacityReply.RemainingCapacity);

        return Ok(existingBooking);
    }

    /// <summary>Deletes a booking and releases its seats.</summary>
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    [Authorize(Roles = "Administrator")]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteBooking(Guid id)
    {
        if (!_store.Bookings.TryGetValue(id, out var booking))
        {
            return NotFound();
        }

        CapacityReply capacityReply;

        try
        {
            capacityReply = await _capacityClient.ReleaseAsync(new ReleaseRequest
            {
                TransactionId = id.ToString(),
                ResourceId = booking.ResourceId,
                Seats = booking.Seats
            });
        }
        catch (RpcException ex)
        {
            return ex.StatusCode switch
            {
                Grpc.Core.StatusCode.InvalidArgument => BadRequest(ex.Status.Detail),
                Grpc.Core.StatusCode.NotFound => Conflict(ex.Status.Detail),
                Grpc.Core.StatusCode.FailedPrecondition => Conflict(ex.Status.Detail),
                _ => StatusCode(
                    StatusCodes.Status503ServiceUnavailable,
                    "The capacity service is unavailable.")
            };
        }

        _store.Bookings.Remove(id);

        await NotifySubscribersAsync(
            id.ToString(),
            booking.ResourceId,
            "cancelled",
            capacityReply.RemainingCapacity);

        return NoContent();
    }

    private Task NotifySubscribersAsync(
        string transactionId,
        string resourceId,
        string eventType,
        int remainingCapacity)
    {
        var notification = new CapacityEvent
        {
            TransactionId = transactionId,
            ResourceId = resourceId,
            EventType = eventType,
            RemainingCapacity = remainingCapacity
        };

        var json = JsonSerializer.Serialize(notification);

        return _subscriptions.BroadcastAsync(resourceId, json);
    }
}