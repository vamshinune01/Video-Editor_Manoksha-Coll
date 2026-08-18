using CollectionMediaProcessor.Domain.Enums;

namespace CollectionMediaProcessor.Domain.Entities;

/// <summary>
/// A temporary processing job (spec section 19). No database — lives only in memory
/// for the duration of processing.
/// </summary>
public sealed class ProcessingJob
{
    public required string JobId { get; init; }

    public JobStatus Status { get; set; } = JobStatus.Created;

    public int Progress { get; set; }

    public required DateTimeOffset CreatedAt { get; init; }

    public DateTimeOffset UpdatedAt { get; set; }

    public string? Error { get; set; }

    /// <summary>Identifier/path of this job's temporary media workspace.</summary>
    public required string TemporaryWorkspace { get; init; }

    /// <summary>Stored file name of the rendered output, once available.</summary>
    public string? OutputFile { get; set; }

    public List<PipelineImage> Images { get; } = [];
}
