namespace CollectionMediaProcessor.Application.Common;

/// <summary>Requested resource does not exist (or already expired/was cleaned up).</summary>
public class NotFoundException(string message) : Exception(message);

public sealed class JobNotFoundException(string jobId) : NotFoundException($"Job '{jobId}' was not found.");

public sealed class ImageNotFoundException(string imageId) : NotFoundException($"Image '{imageId}' was not found.");

/// <summary>Client-supplied data failed validation; safe to surface the message to the caller.</summary>
public class ValidationException(string message) : Exception(message);

public sealed class InvalidImageException(string message) : ValidationException(message);

public sealed class BatchLimitExceededException(int maxBatchImages)
    : ValidationException($"This batch already contains the maximum of {maxBatchImages} images.");

/// <summary>Video rendering failed. Details are logged server-side only (spec section 32).</summary>
public sealed class VideoProcessingException(string details) : Exception(details);
