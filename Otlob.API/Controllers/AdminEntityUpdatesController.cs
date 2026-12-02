namespace Otlob.API.Controllers
{
    // Lets an admin see whether the entity update request queue is healthy, and retry requests that gave up.
    [Authorize(Roles = Roles.Admin)]
    [Route("api/admin/entity-updates")]
    public class AdminEntityUpdatesController(
        IEntityUpdateRequestStore requests,
        IEntityUpdateRequestProcessor processor,
        IOptions<EntityUpdateRequestsOptions> options) : BaseApiController
    {
        [HttpGet]
        public async Task<ActionResult<EntityUpdateSummaryDto>> GetSummary(CancellationToken cancellationToken)
        {
            var summary = await requests.GetSummaryAsync(cancellationToken);
            return Ok(new EntityUpdateSummaryDto
            {
                Pending = summary.Pending,
                Failed = summary.Failed,
                Completed = summary.Completed,
                OldestPendingAt = summary.OldestPendingAt,
                MaxRetries = options.Value.MaxRetries,
            });
        }

        // Requests that used up their retries, newest first.
        [HttpGet("failed")]
        public async Task<ActionResult<IReadOnlyList<EntityUpdateRequestDto>>> GetFailed([FromQuery, Range(1, 200)] int take = 50, CancellationToken cancellationToken = default)
        {
            var failed = await requests.GetFailedAsync(take, cancellationToken);
            return Ok(failed.Select(r => new EntityUpdateRequestDto
            {
                Id = r.Id,
                EntityName = r.EntityName,
                EntityRowId = r.EntityRowId,
                EntityPropertiesUpdateRequestsTags = r.EntityPropertiesUpdateRequestsTags,
                SystemCreationDate = r.SystemCreationDate,
                RetryCount = r.RetryCount,
                Notes = r.Notes,
            }).ToList());
        }

        // Puts every given-up request back in the queue (e.g. after fixing what made it fail).
        [HttpPost("retry-failed")]
        public async Task<ActionResult<object>> RetryFailed(CancellationToken cancellationToken)
            => Ok(new { requeued = await requests.RetryFailedAsync(cancellationToken) });

        // Processes pending requests now instead of waiting for the background worker.
        [HttpPost("process")]
        public async Task<ActionResult<object>> ProcessNow(CancellationToken cancellationToken)
        {
            var result = await processor.ProcessPendingAsync(cancellationToken: cancellationToken);
            return Ok(new { completed = result.Completed, failed = result.Failed });
        }
    }
}
