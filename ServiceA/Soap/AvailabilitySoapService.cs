using CoreWCF;
using Grpc.Core;
using Scm.Capacity.V1;

namespace ServiceA.Soap;

public class AvailabilitySoapService : IAvailabilitySoapService
{
    private readonly CapacityService.CapacityServiceClient _capacityClient;

    public AvailabilitySoapService(
        CapacityService.CapacityServiceClient capacityClient)
    {
        _capacityClient = capacityClient;
    }

    public async Task<AvailabilitySoapResponse> GetAvailabilityAsync(
        AvailabilitySoapRequest request)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.ResourceId))
        {
            throw new FaultException("ResourceId is required.");
        }

        try
        {
            var result = await _capacityClient.GetAvailabilityAsync(
                new AvailabilityRequest
                {
                    ResourceId = request.ResourceId
                });

            return new AvailabilitySoapResponse
            {
                ResourceId = result.ResourceId,
                InitialCapacity = result.InitialCapacity,
                RemainingCapacity = result.RemainingCapacity
            };
        }
        catch (RpcException ex) when (
            ex.StatusCode == Grpc.Core.StatusCode.NotFound ||
            ex.StatusCode == Grpc.Core.StatusCode.InvalidArgument)
        {
            throw new FaultException("Invalid resource ID.");
        }
    }
}