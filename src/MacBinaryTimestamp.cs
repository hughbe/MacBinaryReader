using System.Buffers.Binary;
using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace MacBinaryReader;

/// <summary>
/// Represents a MacBinary timestamp, stored as seconds since the MacOS epoch (January 1, 1904 00:00:00 UTC).
/// </summary>
public readonly struct MacBinaryTimestamp : IEquatable<MacBinaryTimestamp>, IComparable<MacBinaryTimestamp>, IFormattable
{
    /// <summary>
    /// The size of a MacBinary timestamp in bytes.
    /// </summary>
    public const int Size = 4;

    /// <summary>
    /// The MacOS epoch (January 1, 1904 00:00:00 UTC).
    /// </summary>
    private static readonly DateTime MacOSEpoch = new(1904, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    /// <summary>
    /// Gets the raw timestamp value (seconds since the MacOS epoch).
    /// </summary>
    public uint Value { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="MacBinaryTimestamp"/> struct from the given data.
    /// </summary>
    /// <param name="data">The span containing the big-endian 4-byte timestamp.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public MacBinaryTimestamp(ReadOnlySpan<byte> data)
    {
        Debug.Assert(data.Length >= Size, "Data span must contain at least 4 bytes for the timestamp.");

        Value = BinaryPrimitives.ReadUInt32BigEndian(data);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="MacBinaryTimestamp"/> struct from a raw value.
    /// </summary>
    /// <param name="value">The raw timestamp value (seconds since the MacOS epoch).</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public MacBinaryTimestamp(uint value)
    {
        Value = value;
    }

    /// <summary>
    /// Creates a <see cref="MacBinaryTimestamp"/> from a <see cref="DateTime"/>.
    /// </summary>
    /// <param name="dateTime">The date and time to convert.</param>
    /// <returns>The corresponding <see cref="MacBinaryTimestamp"/>.</returns>
    public static MacBinaryTimestamp FromDateTime(DateTime dateTime) =>
        new((uint)(dateTime.ToUniversalTime() - MacOSEpoch).TotalSeconds);

    /// <summary>
    /// Writes the timestamp to the specified span in big-endian format.
    /// </summary>
    /// <param name="data">The destination span. Must be at least <see cref="Size"/> bytes.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly void WriteTo(Span<byte> data)
    {
        BinaryPrimitives.WriteUInt32BigEndian(data, Value);
    }

    /// <summary>
    /// Converts the MacBinary timestamp to a <see cref="DateTime"/>.
    /// </summary>
    /// <returns>The corresponding <see cref="DateTime"/> value in UTC.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public DateTime ToDateTime() => MacOSEpoch.AddSeconds(Value);

    /// <summary>
    /// Converts the <see cref="MacBinaryTimestamp"/> to a <see cref="DateTime"/>.
    /// </summary>
    /// <param name="timestamp">The <see cref="MacBinaryTimestamp"/> instance.</param>
    /// <returns>The corresponding <see cref="DateTime"/> value.</returns>
    public static implicit operator DateTime(MacBinaryTimestamp timestamp) => timestamp.ToDateTime();

    /// <inheritdoc/>
    public bool Equals(MacBinaryTimestamp other) => Value == other.Value;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is MacBinaryTimestamp other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => Value.GetHashCode();

    /// <inheritdoc/>
    public int CompareTo(MacBinaryTimestamp other) => Value.CompareTo(other.Value);

    /// <summary>
    /// Determines whether two <see cref="MacBinaryTimestamp"/> instances are equal.
    /// </summary>
    public static bool operator ==(MacBinaryTimestamp left, MacBinaryTimestamp right) => left.Equals(right);

    /// <summary>
    /// Determines whether two <see cref="MacBinaryTimestamp"/> instances are not equal.
    /// </summary>
    public static bool operator !=(MacBinaryTimestamp left, MacBinaryTimestamp right) => !left.Equals(right);

    /// <summary>
    /// Formats the timestamp using the specified format string.
    /// </summary>
    /// <param name="format">A standard or custom date and time format string.</param>
    /// <returns>A string representation of the timestamp.</returns>
    public string ToString(string format) => ToDateTime().ToString(format);

    /// <inheritdoc/>
    public string ToString(string? format, IFormatProvider? formatProvider) => ToDateTime().ToString(format, formatProvider);

    /// <inheritdoc/>
    public override string ToString() => ToDateTime().ToString("O");
}
