using Grpc.Core;
using Scm.Capacity.V1;

namespace ServiceB.Services;

public class CapacityGrpcService : CapacityService.CapacityServiceBase
{
    private readonly CapacityStore _store;

    public CapacityGrpcService(CapacityStore store)
    {
        _store = store;
    }

    public override Task<AvailabilityReply> GetAvailability(
        AvailabilityRequest request,
        ServerCallContext context)
    {
        lock (_store)
        {
            if (!_store.Resources.TryGetValue(request.ResourceId, out var resource))
            {
                throw new RpcException(
                    new Status(StatusCode.NotFound, "Resource not found."));
            }

            return Task.FromResult(new AvailabilityReply
            {
                ResourceId = resource.ResourceId,
                InitialCapacity = resource.InitialCapacity,
                RemainingCapacity = resource.RemainingCapacity
            });
        }
    }

    public override Task<CapacityReply> Reserve(
        ReservationRequest request,
        ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.TransactionId) ||
            string.IsNullOrWhiteSpace(request.ResourceId))
        {
            throw new RpcException(
                new Status(
                    StatusCode.InvalidArgument,
                    "Transaction ID and resource ID are required."));
        }

        if (request.Seats < 1 || request.Seats > 3)
        {
            throw new RpcException(
                new Status(
                    StatusCode.InvalidArgument,
                    "A booking must have between 1 and 3 seats."));
        }

        lock (_store)
        {
            if (_store.Reservations.ContainsKey(request.TransactionId))
            {
                throw new RpcException(
                    new Status(
                        StatusCode.AlreadyExists,
                        "This transaction already has a reservation."));
            }

            if (!_store.Resources.TryGetValue(request.ResourceId, out var resource))
            {
                throw new RpcException(
                    new Status(StatusCode.NotFound, "Resource not found."));
            }

            if (resource.RemainingCapacity < request.Seats)
            {
                throw new RpcException(
                    new Status(
                        StatusCode.ResourceExhausted,
                        "Not enough seats are available."));
            }

            resource.RemainingCapacity -= request.Seats;
            _store.Reservations.Add(
                request.TransactionId,
                (request.ResourceId, request.Seats));

            return Task.FromResult(new CapacityReply
            {
                ResourceId = resource.ResourceId,
                RemainingCapacity = resource.RemainingCapacity
            });
        }
    }

    public override Task<CapacityReply> Adjust(
        AdjustmentRequest request,
        ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.TransactionId) ||
            string.IsNullOrWhiteSpace(request.OldResourceId) ||
            string.IsNullOrWhiteSpace(request.NewResourceId))
        {
            throw new RpcException(
                new Status(
                    StatusCode.InvalidArgument,
                    "Transaction ID, old resource ID, and new resource ID are required."));
        }

        if (request.OldSeats < 1 || request.OldSeats > 3 ||
            request.NewSeats < 1 || request.NewSeats > 3)
        {
            throw new RpcException(
                new Status(
                    StatusCode.InvalidArgument,
                    "Old and new seat counts must be between 1 and 3."));
        }

        lock (_store)
        {
            if (!_store.Reservations.TryGetValue(
                    request.TransactionId,
                    out var reservation))
            {
                throw new RpcException(
                    new Status(StatusCode.NotFound, "Reservation not found."));
            }

            if (reservation.ResourceId != request.OldResourceId ||
                reservation.Seats != request.OldSeats)
            {
                throw new RpcException(
                    new Status(
                        StatusCode.FailedPrecondition,
                        "Reservation details do not match."));
            }

            if (!_store.Resources.TryGetValue(
                    request.OldResourceId,
                    out var oldResource) ||
                !_store.Resources.TryGetValue(
                    request.NewResourceId,
                    out var newResource))
            {
                throw new RpcException(
                    new Status(
                        StatusCode.NotFound,
                        "Old or new resource was not found."));
            }

            if (request.OldResourceId == request.NewResourceId)
            {
                var additionalSeats = request.NewSeats - request.OldSeats;

                if (additionalSeats > oldResource.RemainingCapacity)
                {
                    throw new RpcException(
                        new Status(
                            StatusCode.ResourceExhausted,
                            "Not enough seats are available."));
                }

                oldResource.RemainingCapacity -= additionalSeats;
            }
            else
            {
                if (newResource.RemainingCapacity < request.NewSeats)
                {
                    throw new RpcException(
                        new Status(
                            StatusCode.ResourceExhausted,
                            "Not enough seats are available."));
                }

                oldResource.RemainingCapacity += request.OldSeats;
                newResource.RemainingCapacity -= request.NewSeats;
            }

            _store.Reservations[request.TransactionId] =
                (request.NewResourceId, request.NewSeats);

            return Task.FromResult(new CapacityReply
            {
                ResourceId = newResource.ResourceId,
                RemainingCapacity = newResource.RemainingCapacity
            });
        }
    }

    public override Task<CapacityReply> Release(
        ReleaseRequest request,
        ServerCallContext context)
    {
        if (string.IsNullOrWhiteSpace(request.TransactionId) ||
            string.IsNullOrWhiteSpace(request.ResourceId))
        {
            throw new RpcException(
                new Status(
                    StatusCode.InvalidArgument,
                    "Transaction ID and resource ID are required."));
        }

        if (request.Seats < 1 || request.Seats > 3)
        {
            throw new RpcException(
                new Status(
                    StatusCode.InvalidArgument,
                    "Seat count must be between 1 and 3."));
        }

        lock (_store)
        {
            if (!_store.Reservations.TryGetValue(
                    request.TransactionId,
                    out var reservation))
            {
                throw new RpcException(
                    new Status(
                        StatusCode.NotFound,
                        "Reservation not found or already released."));
            }

            if (reservation.ResourceId != request.ResourceId ||
                reservation.Seats != request.Seats)
            {
                throw new RpcException(
                    new Status(
                        StatusCode.FailedPrecondition,
                        "Reservation details do not match."));
            }

            if (!_store.Resources.TryGetValue(
                    request.ResourceId,
                    out var resource))
            {
                throw new RpcException(
                    new Status(StatusCode.NotFound, "Resource not found."));
            }

            resource.RemainingCapacity += request.Seats;
            _store.Reservations.Remove(request.TransactionId);

            return Task.FromResult(new CapacityReply
            {
                ResourceId = resource.ResourceId,
                RemainingCapacity = resource.RemainingCapacity
            });
        }
    }
}