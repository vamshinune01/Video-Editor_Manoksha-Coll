namespace CollectionMediaProcessor.Domain.Enums;

/// <summary>Per-image pipeline state (spec section 4.1).</summary>
public enum PipelineImageStatus
{
    Pending,
    Editing,
    Completed,
    Error,
}
