using BenchmarkDotNet.Attributes;
using MacBinaryReader.Utilities;

namespace MacBinaryReader.Benchmarks;

[MemoryDiagnoser]
public class MacBinaryBenchmarks
{
    private byte[] _fileBytes = null!;
    private byte[] _headerBytes = null!;
    private MemoryStream _stream = null!;
    private MacBinaryFile _file = null!;

    [GlobalSetup]
    public void Setup()
    {
        // An Excel worksheet with a 15,333-byte data fork, in MacBinary III.
        _fileBytes = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Samples", "Expenses.mb3"));
        _headerBytes = _fileBytes[..MacBinaryHeader.Size];
        _stream = new MemoryStream(_fileBytes);
        _file = new MacBinaryFile(_stream);
    }

    [Benchmark(Description = "Parse header")]
    public MacBinaryHeader ParseHeader() => new(_headerBytes);

    [Benchmark(Description = "Detect MacBinary")]
    public bool Detect() => MacBinaryHeader.IsMacBinary(_headerBytes);

    [Benchmark(Description = "Header CRC")]
    public ushort Crc() => Crc16.Compute(_headerBytes.AsSpan(0, 124));

    [Benchmark(Description = "Open file")]
    public MacBinaryFile Open()
    {
        _stream.Position = 0;
        return new MacBinaryFile(_stream);
    }

    [Benchmark(Description = "Read data fork")]
    public byte[] ReadDataFork() => _file.GetDataFork();

    [Benchmark(Description = "File name to string")]
    public string FileName() => _file.Header.FileName.ToString();
}
