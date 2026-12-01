namespace SlnfGen.Infrastructure.Files;

/// <summary>
/// Passes the bytes of a stream through until one more than the limit has been read, then reports the end. A file that
/// grows after it was probed therefore cannot make a read take more than the limit plus one byte. The wrapped stream is
/// not owned by this one and is not disposed with it.
/// </summary>
internal sealed class LimitedReadStream(Stream inner, long limitBytes) : Stream
{
    private long bytesRead;

    /// <summary>
    /// Gets whether the wrapped stream held more bytes than the limit. Only meaningful after the read has finished.
    /// </summary>
    public bool LimitExceeded
    {
        get
        {
            return bytesRead > limitBytes;
        }
    }

    /// <inheritdoc/>
    public override bool CanRead
    {
        get
        {
            return true;
        }
    }

    /// <inheritdoc/>
    public override bool CanSeek
    {
        get
        {
            return false;
        }
    }

    /// <inheritdoc/>
    public override bool CanWrite
    {
        get
        {
            return false;
        }
    }

    /// <inheritdoc/>
    public override long Length
    {
        get
        {
            throw new NotSupportedException();
        }
    }

    /// <inheritdoc/>
    public override long Position
    {
        get
        {
            throw new NotSupportedException();
        }

        set
        {
            throw new NotSupportedException();
        }
    }

    /// <inheritdoc/>
    public override void Flush()
    {
    }

    /// <inheritdoc/>
    public override int Read(byte[] buffer, int offset, int count)
    {
        return Read(buffer.AsSpan(offset, count));
    }

    /// <inheritdoc/>
    public override int Read(Span<byte> buffer)
    {
        // One byte past the limit is allowed, so that a file one byte too large is seen as too large.
        long allowed = limitBytes + 1 - bytesRead;
        if (allowed <= 0)
        {
            return 0;
        }

        int request = (int)Math.Min(buffer.Length, allowed);
        int read = inner.Read(buffer[..request]);
        bytesRead += read;
        return read;
    }

    /// <inheritdoc/>
    public override long Seek(long offset, SeekOrigin origin)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc/>
    public override void SetLength(long value)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc/>
    public override void Write(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }
}
