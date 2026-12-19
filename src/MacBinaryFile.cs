using System.Buffers;
using MacBinaryReader.Utilities;
using MacOSRoman;

namespace MacBinaryReader;

/// <summary>
/// A MacBinary file: a 128-byte header, an optional secondary header, the data fork, the resource fork and the
/// Finder's Get Info comment, each starting on a multiple of 128 bytes. The forks are read from the stream when
/// asked for, so the stream must stay open while the file is used.
/// </summary>
public sealed class MacBinaryFile
{
    private readonly Stream _stream;
    private readonly long _start;

    /// <summary>
    /// Gets the header.
    /// </summary>
    public MacBinaryHeader Header { get; }

    /// <summary>
    /// Gets the offset of the data fork from the start of the file.
    /// </summary>
    public long DataForkOffset { get; }

    /// <summary>
    /// Gets the offset of the resource fork from the start of the file.
    /// </summary>
    public long ResourceForkOffset { get; }

    /// <summary>
    /// Gets the offset of the Get Info comment from the start of the file.
    /// </summary>
    public long CommentOffset { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="MacBinaryFile"/> class from a stream positioned at the header.
    /// </summary>
    /// <param name="stream">The stream, which must be readable and seekable and stay open while the file is used.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="stream"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the stream cannot be read or sought, is not MacBinary, or ends before the resource fork does.</exception>
    public MacBinaryFile(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (!stream.CanSeek || !stream.CanRead)
        {
            throw new ArgumentException("Stream must be seekable and readable.", nameof(stream));
        }

        _stream = stream;
        _start = stream.Position;
        Span<byte> header = stackalloc byte[MacBinaryHeader.Size];
        if (stream.ReadAtLeast(header, header.Length, throwOnEndOfStream: false) < header.Length)
        {
            throw new ArgumentException("Invalid MacBinary file: the stream ends inside the header.", nameof(stream));
        }

        Header = new MacBinaryHeader(header);
        DataForkOffset = MacBinaryHeader.Size + Pad(Header.SecondaryHeaderLength);
        ResourceForkOffset = DataForkOffset + Pad(Header.DataForkLength);
        CommentOffset = ResourceForkOffset + Pad(Header.ResourceForkLength);
        if (_start + ResourceForkOffset + Header.ResourceForkLength > stream.Length)
        {
            throw new ArgumentException("Invalid MacBinary file: the stream ends before the resource fork does.", nameof(stream));
        }
    }

    /// <summary>
    /// Determines whether a stream holds a MacBinary file from its current position, as
    /// <see cref="MacBinaryHeader.IsMacBinary"/> decides and checking that the stream is long enough for the forks.
    /// The stream's position is left where it was.
    /// </summary>
    /// <param name="stream">The stream, which must be readable and seekable.</param>
    /// <returns><see langword="true"/> if the stream holds a MacBinary file.</returns>
    public static bool IsMacBinary(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        long start = stream.Position;
        Span<byte> header = stackalloc byte[MacBinaryHeader.Size];
        int read = stream.ReadAtLeast(header, header.Length, throwOnEndOfStream: false);
        stream.Position = start;
        if (read < header.Length || !MacBinaryHeader.IsMacBinary(header))
        {
            return false;
        }

        var parsed = new MacBinaryHeader(header);
        long end = MacBinaryHeader.Size + Pad(parsed.SecondaryHeaderLength) + Pad(parsed.DataForkLength) + parsed.ResourceForkLength;
        return start + end <= stream.Length;
    }

    /// <summary>
    /// Reads the data fork.
    /// </summary>
    /// <returns>The data fork's bytes.</returns>
    public byte[] GetDataFork() => Read(DataForkOffset, Header.DataForkLength);

    /// <summary>
    /// Copies the data fork to a stream.
    /// </summary>
    /// <param name="destination">The stream to write to.</param>
    /// <returns>The number of bytes written.</returns>
    public int GetDataFork(Stream destination) => Copy(DataForkOffset, Header.DataForkLength, destination);

    /// <summary>
    /// Reads the resource fork.
    /// </summary>
    /// <returns>The resource fork's bytes.</returns>
    public byte[] GetResourceFork() => Read(ResourceForkOffset, Header.ResourceForkLength);

    /// <summary>
    /// Copies the resource fork to a stream.
    /// </summary>
    /// <param name="destination">The stream to write to.</param>
    /// <returns>The number of bytes written.</returns>
    public int GetResourceFork(Stream destination) => Copy(ResourceForkOffset, Header.ResourceForkLength, destination);

    /// <summary>
    /// Reads the secondary header (MacBinary II and III), which no known program writes.
    /// </summary>
    /// <returns>The secondary header's bytes.</returns>
    public byte[] GetSecondaryHeader() => Read(MacBinaryHeader.Size, Header.SecondaryHeaderLength);

    /// <summary>
    /// Reads the Finder's Get Info comment (MacBinary II and III). A comment the file stops short of is cut off where
    /// the file ends.
    /// </summary>
    /// <returns>The comment, decoded from Mac OS Roman; empty if there is none.</returns>
    public string GetComment()
    {
        long available = Math.Max(0, _stream.Length - (_start + CommentOffset));
        int length = (int)Math.Min(Header.CommentLength, available);
        Span<byte> comment = length <= 256 ? stackalloc byte[length] : new byte[length];
        _stream.Position = _start + CommentOffset;
        _stream.ReadExactly(comment);
        return MacRoman.GetString(comment);
    }

    // The length of a part of the file padded to a multiple of 128 bytes.
    private static long Pad(long length) => (length + MacBinaryHeader.Size - 1) / MacBinaryHeader.Size * MacBinaryHeader.Size;

    private byte[] Read(long offset, uint length)
    {
        if (length == 0)
        {
            return [];
        }

        var data = GC.AllocateUninitializedArray<byte>((int)length);
        _stream.Position = _start + offset;
        _stream.ReadExactly(data);
        return data;
    }

    private int Copy(long offset, uint length, Stream destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        _stream.Position = _start + offset;
        byte[] buffer = ArrayPool<byte>.Shared.Rent((int)Math.Min(length, 81920));
        try
        {
            long remaining = length;
            while (remaining > 0)
            {
                int chunk = (int)Math.Min(remaining, buffer.Length);
                _stream.ReadExactly(buffer, 0, chunk);
                destination.Write(buffer, 0, chunk);
                remaining -= chunk;
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }

        return (int)length;
    }
}
