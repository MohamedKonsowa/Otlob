namespace Otlob.API.Controllers.Dtos.CommerceDtos
{
    public class EntityUpdateSummaryDto
    {
        // Waiting to be processed (including ones that failed but will be retried).
        public int Pending { get; set; }

        // Gave up after EntityUpdates:MaxRetries attempts; see GET /api/admin/entity-updates/failed.
        public int Failed { get; set; }

        public int Completed { get; set; }
        public DateTime? OldestPendingAt { get; set; }
        public int MaxRetries { get; set; }
    }

    public class EntityUpdateRequestDto
    {
        public Guid Id { get; set; }
        public string EntityName { get; set; } = string.Empty;
        public string EntityRowId { get; set; } = string.Empty;
        public string EntityPropertiesUpdateRequestsTags { get; set; } = string.Empty;
        public DateTime SystemCreationDate { get; set; }
        public int RetryCount { get; set; }
        public string? Notes { get; set; }
    }
}
