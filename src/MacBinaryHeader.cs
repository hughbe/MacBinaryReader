using System.Buffers.Binary;
using MacBinaryReader.Utilities;

namespace MacBinaryReader;

/// <summary>
/// The 128-byte header at the start of a MacBinary file.
/// </summary>
public readonly struct MacBinaryHeader
{
    /// <summary>
    /// The size of the header in bytes. The data fork, resource fork and comment that follow each start on a multiple of it.
    /// </summary>
    public const int Size = 128;

    /// <summary>
    /// The value of <see cref="VersionWritten"/> in a MacBinary II header.
    /// </summary>
    public const byte MacBinaryIIVersion = 129;

    /// <summary>
    /// The value of <see cref="VersionWritten"/> in a MacBinary III header.
    /// </summary>
    public const byte MacBinaryIIIVersion = 130;

    /// <summary>
    /// The longest fork MacBinary I allows; MacBinary I headers with a longer fork are not recognised.
    /// </summary>
    public const uint MaxMacBinaryIForkLength = 0x7FFFFF;

    // The offset and length of the part of the header the CRC covers.
    private const int CrcOffset = 124;

    // MacBinary III's signature, "mBIN".
    private const uint MacBinaryIIISignature = 0x6D42494E;

    /// <summary>
    /// Gets the old version number at offset 0, always 0.
    /// </summary>
    public byte OldVersion { get; }

    /// <summary>
    /// Gets the length of the file name in bytes, 1 to 63.
    /// </summary>
    public byte FileNameLength { get; }

    /// <summary>
    /// Gets the file name, in Mac OS Roman.
    /// </summary>
    public String63 FileName { get; }

    /// <summary>
    /// Gets the file type, such as <c>TEXT</c>.
    /// </summary>
    public String4 FileType { get; }

    /// <summary>
    /// Gets the file's creator, such as <c>ttxt</c>.
    /// </summary>
    public String4 Creator { get; }

    /// <summary>
    /// Gets the Finder flags: the high byte from offset 73, and in MacBinary II and III the low byte from offset 101.
    /// </summary>
    public FinderFlags FinderFlags { get; }

    /// <summary>
    /// Gets the vertical position of the file's icon in its window.
    /// </summary>
    public short VerticalPosition { get; }

    /// <summary>
    /// Gets the horizontal position of the file's icon in its window.
    /// </summary>
    public short HorizontalPosition { get; }

    /// <summary>
    /// Gets the window or folder ID.
    /// </summary>
    public short WindowOrFolderId { get; }

    /// <summary>
    /// Gets whether the file is protected (bit 0 of offset 81).
    /// </summary>
    public bool IsProtected { get; }

    /// <summary>
    /// Gets the length of the data fork in bytes.
    /// </summary>
    public uint DataForkLength { get; }

    /// <summary>
    /// Gets the length of the resource fork in bytes.
    /// </summary>
    public uint ResourceForkLength { get; }

    /// <summary>
    /// Gets the date the file was created.
    /// </summary>
    public MacBinaryTimestamp CreationDate { get; }

    /// <summary>
    /// Gets the date the file was last modified.
    /// </summary>
    public MacBinaryTimestamp ModificationDate { get; }

    /// <summary>
    /// Gets the length of the Finder's Get Info comment that follows the resource fork (MacBinary II and III).
    /// </summary>
    public ushort CommentLength { get; }

    /// <summary>
    /// Gets the signature at offset 102: <c>mBIN</c> in MacBinary III.
    /// </summary>
    public String4 Signature { get; }

    /// <summary>
    /// Gets the script of the file name (<c>fdScript</c>, MacBinary III).
    /// </summary>
    public byte ScriptCode { get; }

    /// <summary>
    /// Gets the extended Finder flags (<c>fdXFlags</c>, MacBinary III).
    /// </summary>
    public byte ExtendedFinderFlags { get; }

    /// <summary>
    /// Gets the total length of the file when unpacked, for files a program compressed (MacBinary II and III).
    /// </summary>
    public uint UnpackedLength { get; }

    /// <summary>
    /// Gets the length of the secondary header that follows this header (MacBinary II and III).
    /// </summary>
    public ushort SecondaryHeaderLength { get; }

    /// <summary>
    /// Gets the version of MacBinary the writer followed: 129 for MacBinary II, 130 for MacBinary III.
    /// </summary>
    public byte VersionWritten { get; }

    /// <summary>
    /// Gets the version of MacBinary a reader needs: 129.
    /// </summary>
    public byte MinimumVersion { get; }

    /// <summary>
    /// Gets the CRC of bytes 0 to 123 (MacBinary II and III).
    /// </summary>
    public ushort Crc { get; }

    /// <summary>
    /// Gets the two reserved bytes at offset 126.
    /// </summary>
    public ushort Reserved { get; }

    /// <summary>
    /// Gets whether <see cref="Crc"/> matches the header's bytes.
    /// </summary>
    public bool IsCrcValid { get; }

    /// <summary>
    /// Gets the version of MacBinary the header follows: MacBinary III if it has the signature, MacBinary II if its
    /// CRC is valid, and MacBinary I otherwise.
    /// </summary>
    public MacBinaryVersion Version { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="MacBinaryHeader"/> struct from the 128 header bytes.
    /// </summary>
    /// <param name="data">The header bytes.</param>
    /// <exception cref="ArgumentException">Thrown when <paramref name="data"/> is not 128 bytes or is not a MacBinary header.</exception>
    public MacBinaryHeader(ReadOnlySpan<byte> data)
    {
        if (data.Length != Size)
        {
            throw new ArgumentException($"Data must be exactly {Size} bytes in length.", nameof(data));
        }

        if (data[0] != 0 || data[74] != 0 || data[82] != 0)
        {
            throw new ArgumentException("Invalid MacBinary header: the bytes at offsets 0, 74 and 82 must be 0.", nameof(data));
        }

        if (data[1] > String63.Size)
        {
            throw new ArgumentException($"Invalid MacBinary header: the file name is longer than {String63.Size} bytes.", nameof(data));
        }

        OldVersion = data[0];
        FileNameLength = data[1];
        FileName = new String63(data.Slice(2, FileNameLength));
        FileType = new String4(data.Slice(65, 4));
        Creator = new String4(data.Slice(69, 4));
        VerticalPosition = BinaryPrimitives.ReadInt16BigEndian(data[75..]);
        HorizontalPosition = BinaryPrimitives.ReadInt16BigEndian(data[77..]);
        WindowOrFolderId = BinaryPrimitives.ReadInt16BigEndian(data[79..]);
        IsProtected = (data[81] & 0x01) != 0;
        DataForkLength = BinaryPrimitives.ReadUInt32BigEndian(data[83..]);
        ResourceForkLength = BinaryPrimitives.ReadUInt32BigEndian(data[87..]);
        CreationDate = new MacBinaryTimestamp(data[91..]);
        ModificationDate = new MacBinaryTimestamp(data[95..]);
        CommentLength = BinaryPrimitives.ReadUInt16BigEndian(data[99..]);
        Signature = new String4(data.Slice(102, 4));
        ScriptCode = data[106];
        ExtendedFinderFlags = data[107];
        UnpackedLength = BinaryPrimitives.ReadUInt32BigEndian(data[116..]);
        SecondaryHeaderLength = BinaryPrimitives.ReadUInt16BigEndian(data[120..]);
        VersionWritten = data[122];
        MinimumVersion = data[123];
        Crc = BinaryPrimitives.ReadUInt16BigEndian(data[CrcOffset..]);
        Reserved = BinaryPrimitives.ReadUInt16BigEndian(data[126..]);
        IsCrcValid = Crc16.Compute(data[..CrcOffset]) == Crc;

        Version = Signature.Value == MacBinaryIIISignature ? MacBinaryVersion.MacBinaryIII
            : IsCrcValid && VersionWritten >= MacBinaryIIVersion ? MacBinaryVersion.MacBinaryII
            : MacBinaryVersion.MacBinaryI;

        // MacBinary I has only the high byte of the Finder flags; the bytes after offset 99 are 0.
        FinderFlags = (FinderFlags)(data[73] << 8 | (Version == MacBinaryVersion.MacBinaryI ? 0 : data[101]));
        if (Version == MacBinaryVersion.MacBinaryI)
        {
            CommentLength = 0;
            SecondaryHeaderLength = 0;
        }

        if (DataForkLength > int.MaxValue || ResourceForkLength > int.MaxValue)
        {
            throw new ArgumentException("Invalid MacBinary header: a fork is longer than 2 GB.", nameof(data));
        }
    }

    /// <summary>
    /// Determines whether bytes start with a MacBinary header, as a reader that is not told the format decides:
    /// offsets 0, 74 and 82 hold 0, and either the CRC of a MacBinary II or III header is valid or the header follows
    /// MacBinary I (a name of 1 to 63 bytes, forks no longer than 8 MB, and bytes 99 to 125 all 0).
    /// </summary>
    /// <param name="data">The first bytes of a file; at least 128 for a header to be recognised.</param>
    /// <returns><see langword="true"/> if the bytes start with a MacBinary header.</returns>
    public static bool IsMacBinary(ReadOnlySpan<byte> data)
    {
        if (data.Length < Size || data[0] != 0 || data[74] != 0 || data[82] != 0 || data[1] > String63.Size)
        {
            return false;
        }

        uint dataLength = BinaryPrimitives.ReadUInt32BigEndian(data[83..]);
        uint resourceLength = BinaryPrimitives.ReadUInt32BigEndian(data[87..]);
        if (dataLength > int.MaxValue || resourceLength > int.MaxValue)
        {
            return false;
        }

        if (Crc16.Compute(data[..CrcOffset]) == BinaryPrimitives.ReadUInt16BigEndian(data[CrcOffset..]))
        {
            // A header of zeros has a valid CRC of 0, so a valid CRC also needs a version.
            return data[122] >= MacBinaryIIVersion;
        }

        return data[1] >= 1 && dataLength <= MaxMacBinaryIForkLength && resourceLength <= MaxMacBinaryIForkLength
            && !data[99..126].ContainsAnyExcept((byte)0);
    }
}
