using CoreWCF;
using System.Runtime.Serialization;

namespace ServiceA.Soap;

[ServiceContract(Namespace = "http://scm.example.com/availability")]
public interface IAvailabilitySoapService
{
    [OperationContract]
    Task<AvailabilitySoapResponse> GetAvailabilityAsync(
        AvailabilitySoapRequest request);
}

[DataContract(Namespace = "http://scm.example.com/availability")]
public class AvailabilitySoapRequest
{
    [DataMember(Order = 1)]
    public string ResourceId { get; set; } = string.Empty;
}

[DataContract(Namespace = "http://scm.example.com/availability")]
public class AvailabilitySoapResponse
{
    [DataMember(Order = 1)]
    public string ResourceId { get; set; } = string.Empty;

    [DataMember(Order = 2)]
    public int InitialCapacity { get; set; }

    [DataMember(Order = 3)]
    public int RemainingCapacity { get; set; }
}