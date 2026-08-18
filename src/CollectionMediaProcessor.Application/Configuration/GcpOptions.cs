namespace CollectionMediaProcessor.Application.Configuration;

/// <summary>
/// GCP project settings. Presence of <see cref="ProjectId"/> is the switch between real
/// Google Cloud services and local fakes (spec section 50 — local dev must work without GCP).
/// </summary>
public sealed class GcpOptions
{
    public const string SectionName = "Gcp";

    /// <summary>When null/empty, the app wires local/in-memory implementations instead.</summary>
    public string? ProjectId { get; set; }

    public string? GcsBucketName { get; set; }

    public string SpeechLanguageCode { get; set; } = "en-US";
}
