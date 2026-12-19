using MacTypes;

namespace MacBinaryReader.Tests;

public class MacBinaryFileTests
{
    // The files the samples were made from with macOS's `macbinary encode -t 1|2|3`: name, type, creator, Finder
    // flags, creation and modification dates. The forks are in Samples/Expected.
    public static TheoryData<string, string, string, string, FinderFlags, DateTime, DateTime> Sources() => new()
    {
        { "Expenses", "Expenses", "XLBN", "XCEL", FinderFlags.None, new(1985, 6, 14, 9, 30, 0), new(1985, 7, 1, 17, 45, 12) },
        { "Résumé ƒ", "", "TEXT", "ttxt", FinderFlags.HasBundle, new(1984, 1, 24, 8, 0, 0), new(1999, 12, 31, 23, 59, 59) },
        { "Resource Only", "Resource Only", "rsrc", "RSED", FinderFlags.IsInvisible, new(1990, 9, 9, 10, 10, 10), new(1990, 9, 9, 10, 10, 10) },
        { "Runs", "Runs", "BINA", "????", FinderFlags.None, new(2003, 3, 3, 3, 3, 3), new(2004, 4, 4, 4, 4, 4) },
        { "Empty", "Empty", "TEXT", "MPS ", FinderFlags.None, new(1988, 2, 29, 12, 0, 0), new(1988, 2, 29, 12, 0, 1) },
    };

    [Theory]
    [MemberData(nameof(Sources))]
    public void Ctor_EveryVersion_ReadsTheFileAsEncoded(string source, string name, string type, string creator, FinderFlags flags, DateTime created, DateTime modified)
    {
        byte[] data = File.ReadAllBytes(Path.Combine("Samples", "Expected", source + ".data"));
        byte[] resource = File.ReadAllBytes(Path.Combine("Samples", "Expected", source + ".rsrc"));
        foreach (var version in new[] { MacBinaryVersion.MacBinaryI, MacBinaryVersion.MacBinaryII, MacBinaryVersion.MacBinaryIII })
        {
            using var stream = File.OpenRead(Path.Combine("Samples", $"{source}.mb{(int)version}"));
            var file = new MacBinaryFile(stream);
            var header = file.Header;

            Assert.Equal(version, header.Version);
            // macOS's encoder writes a name with characters outside ASCII as empty.
            Assert.Equal(name, header.FileName.ToString());
            Assert.True(header.FileName.Equals(name));
            Assert.Equal(type, header.FileType.ToString());
            Assert.True(header.FileType.Equals(type));
            Assert.Equal(creator, (string)header.Creator);
            Assert.Equal(created, header.CreationDate.ToDateTime());
            Assert.Equal(modified, header.ModificationDate.ToDateTime());
            // Classic Mac OS stored local time with no time zone, so the dates are wall-clock times.
            Assert.Equal(DateTimeKind.Unspecified, header.CreationDate.ToDateTime().Kind);
            Assert.Equal(created.ToString("s"), header.CreationDate.ToString());
            Assert.Equal((uint)data.Length, header.DataForkLength);
            Assert.Equal((uint)resource.Length, header.ResourceForkLength);
            Assert.Equal(data, file.GetDataFork());
            Assert.Equal(resource, file.GetResourceFork());
            Assert.Empty(file.GetSecondaryHeader());
            Assert.Equal("", file.GetComment());
            Assert.False(header.IsProtected);

            // MacBinary I keeps only the high byte of the Finder flags, which holds all of these.
            Assert.Equal(flags, header.FinderFlags);
            Assert.Equal(version != MacBinaryVersion.MacBinaryI, header.IsCrcValid);
            Assert.Equal(version switch { MacBinaryVersion.MacBinaryII => 129, MacBinaryVersion.MacBinaryIII => 130, _ => 0 }, header.VersionWritten);
            Assert.Equal(version == MacBinaryVersion.MacBinaryIII, header.Signature.Equals("mBIN"));
            Assert.Equal(MacBinaryHeader.Size, file.DataForkOffset);
            Assert.Equal(0, file.ResourceForkOffset % MacBinaryHeader.Size);
        }
    }

    [Fact]
    public void Ctor_MacRomanName_DecodesIt()
    {
        // Résumé ƒ.mb2 with its name written in Mac OS Roman and the CRC recomputed.
        using var stream = File.OpenRead(Path.Combine("Samples", "Mac Roman Name.mb2"));
        var header = new MacBinaryFile(stream).Header;
        Assert.Equal(MacBinaryVersion.MacBinaryII, header.Version);
        Assert.Equal(8, header.FileName.Length);
        Assert.Equal([0x52, 0x8E, 0x73, 0x75, 0x6D, 0x8E, 0x20, 0xC4], header.FileName.Bytes.ToArray());
        Assert.Equal("Résumé ƒ", header.FileName.ToString());
        Span<char> buffer = stackalloc char[63];
        Assert.True(header.FileName.TryFormat(buffer, out int written));
        Assert.Equal("Résumé ƒ", buffer[..written].ToString());
    }

    [Fact]
    public void Ctor_OtherWriter_ReadsIt()
    {
        // An Excel 1.03 worksheet copied off an HFS disk image by another MacBinary II writer.
        using var stream = File.OpenRead(Path.Combine("Samples", "Other", "Formulas.experimental.bin"));
        var file = new MacBinaryFile(stream);
        Assert.Equal(MacBinaryVersion.MacBinaryII, file.Header.Version);
        Assert.Equal("Formulas.experimental", file.Header.FileName.ToString());
        Assert.Equal("XLPG", file.Header.FileType.ToString());
        Assert.Equal("XCEL", file.Header.Creator.ToString());
        Assert.Equal(1356, file.GetDataFork().Length);
        Assert.Empty(file.GetResourceFork());
    }

    [Fact]
    public void GetForks_ToStream_CopiesTheSameBytes()
    {
        using var stream = File.OpenRead(Path.Combine("Samples", "Mac Roman Name.mb2"));
        var file = new MacBinaryFile(stream);
        using var data = new MemoryStream();
        using var resource = new MemoryStream();
        Assert.Equal(40, file.GetDataFork(data));
        Assert.Equal(1854, file.GetResourceFork(resource));
        Assert.Equal(file.GetDataFork(), data.ToArray());
        Assert.Equal(file.GetResourceFork(), resource.ToArray());
    }

    [Fact]
    public void Ctor_StreamNotAtStart_ReadsFromItsPosition()
    {
        byte[] sample = File.ReadAllBytes(Path.Combine("Samples", "Runs.mb3"));
        using var stream = new MemoryStream([.. new byte[300], .. sample]);
        stream.Position = 300;
        var file = new MacBinaryFile(stream);
        Assert.Equal(File.ReadAllBytes(Path.Combine("Samples", "Expected", "Runs.data")), file.GetDataFork());
    }

    public static TheoryData<string, bool> Recognised() => new()
    {
        { "Expenses.mb1", true },
        { "Expenses.mb2", true },
        { "Expenses.mb3", true },
        { "Resource Only.mb1", true },
        { "Empty.mb1", true },
        { "Mac Roman Name.mb2", true },
        { "Résumé ƒ.mb2", true },
        { "Résumé ƒ.mb3", true },
        { "Other/Formulas.experimental.bin", true },
        // MacBinary I has no CRC, so a header is recognised only with a name, and macOS's encoder wrote none.
        { "Résumé ƒ.mb1", false },
        { "Expected/Expenses.data", false },
        { "Expected/Résumé ƒ.rsrc", false },
    };

    [Theory]
    [MemberData(nameof(Recognised))]
    public void IsMacBinary_Samples(string sample, bool expected)
    {
        byte[] bytes = File.ReadAllBytes(Path.Combine("Samples", sample));
        Assert.Equal(expected, MacBinaryHeader.IsMacBinary(bytes));
        using var stream = new MemoryStream(bytes);
        Assert.Equal(expected, MacBinaryFile.IsMacBinary(stream));
        Assert.Equal(0, stream.Position);
    }

    [Fact]
    public void IsMacBinary_ZerosOrShortData_IsFalse()
    {
        Assert.False(MacBinaryHeader.IsMacBinary(new byte[MacBinaryHeader.Size]));
        Assert.False(MacBinaryHeader.IsMacBinary(new byte[MacBinaryHeader.Size - 1]));
        Assert.False(MacBinaryHeader.IsMacBinary([]));
    }

    [Fact]
    public void IsMacBinary_StreamShorterThanItsForks_IsFalse()
    {
        byte[] bytes = File.ReadAllBytes(Path.Combine("Samples", "Expenses.mb2"));
        using var stream = new MemoryStream(bytes, 0, bytes.Length - 200);
        Assert.False(MacBinaryFile.IsMacBinary(stream));
    }

    [Fact]
    public void Header_DamagedCrc_ReadsAsMacBinaryI()
    {
        byte[] bytes = File.ReadAllBytes(Path.Combine("Samples", "Mac Roman Name.mb2"))[..MacBinaryHeader.Size];
        bytes[10] ^= 0xFF;
        var header = new MacBinaryHeader(bytes);
        Assert.False(header.IsCrcValid);
        Assert.Equal(MacBinaryVersion.MacBinaryI, header.Version);
        Assert.Equal(FinderFlags.HasBundle, header.FinderFlags);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(74)]
    [InlineData(82)]
    public void Header_NonZeroMarker_Throws(int offset)
    {
        byte[] bytes = File.ReadAllBytes(Path.Combine("Samples", "Expenses.mb2"))[..MacBinaryHeader.Size];
        bytes[offset] = 1;
        Assert.Throws<ArgumentException>("data", () => new MacBinaryHeader(bytes));
    }

    [Fact]
    public void Header_NameTooLong_Throws()
    {
        byte[] bytes = File.ReadAllBytes(Path.Combine("Samples", "Expenses.mb2"))[..MacBinaryHeader.Size];
        bytes[1] = 64;
        Assert.Throws<ArgumentException>("data", () => new MacBinaryHeader(bytes));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(127)]
    [InlineData(129)]
    public void Header_WrongSize_Throws(int size)
    {
        Assert.Throws<ArgumentException>("data", () => new MacBinaryHeader(new byte[size]));
    }

    [Fact]
    public void Ctor_Truncated_Throws()
    {
        byte[] bytes = File.ReadAllBytes(Path.Combine("Samples", "Resource Only.mb2"));
        Assert.Throws<ArgumentException>("stream", () => new MacBinaryFile(new MemoryStream(bytes[..^200])));
        Assert.Throws<ArgumentException>("stream", () => new MacBinaryFile(new MemoryStream(bytes[..100])));
    }

    [Fact]
    public void Ctor_NullStream_Throws()
    {
        Assert.Throws<ArgumentNullException>("stream", () => new MacBinaryFile(null!));
    }

    [Fact]
    public void Ctor_UnseekableStream_Throws()
    {
        using var stream = new UnseekableStream(File.ReadAllBytes(Path.Combine("Samples", "Runs.mb2")));
        Assert.Throws<ArgumentException>("stream", () => new MacBinaryFile(stream));
    }

    [Fact]
    public void Ctor_DamagedFiles_ReadOrThrowArgumentException()
    {
        // Stable seed, so a failure reproduces.
        var random = new Random(20261219);
        string[] samples = Directory.GetFiles("Samples", "*.mb?");
        for (int i = 0; i < 20_000; i++)
        {
            byte[] bytes = File.ReadAllBytes(samples[random.Next(samples.Length)]);
            int changes = random.Next(1, 8);
            for (int c = 0; c < changes; c++)
            {
                bytes[random.Next(Math.Min(bytes.Length, MacBinaryHeader.Size + 16))] = (byte)random.Next(256);
            }

            try
            {
                var file = new MacBinaryFile(new MemoryStream(bytes));
                _ = file.Header.FileName.ToString();
                _ = file.GetDataFork();
                _ = file.GetResourceFork();
                _ = file.GetComment();
            }
            catch (ArgumentException)
            {
            }
        }
    }

    [Fact]
    public void Header_TypeAndCreator_AreFourCharCodes()
    {
        byte[] bytes = File.ReadAllBytes(Path.Combine("Samples", "Expenses.mb2"))[..MacBinaryHeader.Size];
        var header = new MacBinaryHeader(bytes);
        Assert.Equal(FourCharCode.FromString("XLBN"), header.FileType);
        Assert.Equal(0x5843454Cu, header.Creator.Value);
        Assert.True(header.Creator == "XCEL");
    }

    [Fact]
    public void Header_MacRomanCreator_DecodesIt()
    {
        // A creator with a character outside ASCII: 0xC4 is ƒ in Mac OS Roman.
        byte[] bytes = File.ReadAllBytes(Path.Combine("Samples", "Expenses.mb1"))[..MacBinaryHeader.Size];
        bytes[69] = 0xC4;
        var header = new MacBinaryHeader(bytes);
        Assert.Equal("ƒCEL", header.Creator.ToString());
        Assert.Equal(FourCharCode.FromString("ƒCEL"), header.Creator);
    }

    [Fact]
    public void Header_NulInName_IsPartOfTheName()
    {
        // The length byte counts the name, so a NUL inside it is kept rather than ending the name.
        byte[] bytes = File.ReadAllBytes(Path.Combine("Samples", "Expenses.mb1"))[..MacBinaryHeader.Size];
        bytes[1] = 3;
        bytes[2] = (byte)'A';
        bytes[3] = 0;
        bytes[4] = (byte)'B';
        var header = new MacBinaryHeader(bytes);
        Assert.Equal(3, header.FileName.Length);
        Assert.Equal("A\0B", header.FileName.ToString());
    }

    [Fact]
    public void Header_63ByteName_ReadsAllOfIt()
    {
        byte[] bytes = File.ReadAllBytes(Path.Combine("Samples", "Expenses.mb1"))[..MacBinaryHeader.Size];
        bytes[1] = Str63.Capacity;
        bytes.AsSpan(2, Str63.Capacity).Fill((byte)'x');
        var header = new MacBinaryHeader(bytes);
        Assert.Equal(new string('x', Str63.Capacity), header.FileName.ToString());
    }

    [Fact]
    public void FinderFlags_GetColor_ReadsTheLabelBits()
    {
        Assert.Equal(5, ((FinderFlags)0x000A).GetColor());
        Assert.Equal(0, FinderFlags.HasBundle.GetColor());
    }

    private sealed class UnseekableStream(byte[] data) : MemoryStream(data)
    {
        public override bool CanSeek => false;
    }
}

public class Crc16Tests
{
    // CRC-16/XMODEM one bit at a time, to check the table-driven version against.
    private static ushort Reference(ReadOnlySpan<byte> data)
    {
        int crc = 0;
        foreach (byte b in data)
        {
            crc ^= b << 8;
            for (int bit = 0; bit < 8; bit++)
            {
                crc = (crc & 0x8000) != 0 ? (crc << 1) ^ 0x1021 : crc << 1;
            }
        }

        return (ushort)crc;
    }

    [Fact]
    public void Compute_CheckValue()
    {
        // The catalogued check value of CRC-16/XMODEM over "123456789".
        Assert.Equal(0x31C3, Utilities.Crc16.Compute("123456789"u8));
    }

    [Fact]
    public void Compute_MatchesBitwiseReference()
    {
        var random = new Random(1987);
        for (int length = 0; length < 3000; length += 7)
        {
            byte[] data = new byte[length];
            random.NextBytes(data);
            Assert.Equal(Reference(data), Utilities.Crc16.Compute(data));
        }
    }
}
