using Microsoft.AspNetCore.Mvc;
using ServiceB.Models;
using ServiceB.Services;

namespace ServiceB.Controllers;

[ApiController]
[Route("api/capacity")]
public class CapacityController : ControllerBase
{
    private readonly CapacityStore _store;

    public CapacityController(CapacityStore store)
    {
        _store = store;
    }

    /// <summary>Gets the capacity for a resource.</summary>
    /// <param name="resourceId">For example: 4122-R1.</param>
    [HttpGet("{resourceId}")]
    [ProducesResponseType(typeof(ResourceCapacity), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<ResourceCapacity> GetAvailability(string resourceId)
    {
        lock (_store)
        {
            if (!_store.Resources.TryGetValue(resourceId, out var resource))
            {
                return NotFound(new { message = "Resource not found." });
            }

            return Ok(new ResourceCapacity
            {
                ResourceId = resource.ResourceId,
                InitialCapacity = resource.InitialCapacity,
                RemainingCapacity = resource.RemainingCapacity
            });
        }
    }
}
