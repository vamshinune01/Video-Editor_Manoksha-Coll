namespace CollectionMediaProcessor.Api.Streaming;

/// <summary>
/// Wraps a seekable stream and reports <see cref="CanSeek"/> as false. ASP.NET Core's
/// <c>FileStreamResult</c> only omits the <c>Content-Length</c> header (falling back to
/// chunked transfer encoding) when the underlying stream isn't seekable — for a seekable
/// stream it sets Content-Length from <see cref="Stream.Length"/> instead. Cloud Run's
/// front-end buffers non-chunked responses and rejects large ones with "Response size was
/// too large", which is exactly what a multi-minute rendered video hits. Chunked transfer
/// (achieved by wrapping the stream here) streams the response instead of buffering it.
/// </summary>
public sealed class ChunkedDownloadStream(Stream inner) : Stream
{
    public override bool CanRead => inner.CanRead;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        => inner.ReadAsync(buffer, offset, count, cancellationToken);

    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        => inner.ReadAsync(buffer, cancellationToken);

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    public override void Flush()
    {
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            inner.Dispose();
        }

        base.Dispose(disposing);
    }

    public override async ValueTask DisposeAsync()
    {
        await inner.DisposeAsync();
        await base.DisposeAsync();
    }
}
