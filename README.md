# MacBinaryReader

A lightweight .NET library for reading MacBinary files. MacBinary packs a classic Macintosh file, with its data fork,
resource fork and Finder information, into one stream of bytes, so that the file can be stored on other systems or sent
over a network without losing its type, creator or resource fork. Many `.bin` files from Mac archives and bulletin
boards are MacBinary.

## Features

- Reads MacBinary I (1985), MacBinary II (1987) and MacBinary III (1996)
- Reads the file name (Mac OS Roman), type, creator, Finder flags, icon position, dates and the Get Info comment
- Checks the header CRC and decides the version as other readers do
- Tells MacBinary from other data with `MacBinaryHeader.IsMacBinary`, without throwing
- Reads the forks on demand, as byte arrays or by copying them to a stream
- Parses the header without allocating
- Computes the CRC with `System.IO.Hashing`, which uses carry-less multiplication where the processor has it
- Reads the name, type, creator and dates as [MacTypes](https://github.com/hughbe/MacTypes) types, and decodes the comment with [MacOSRoman](https://github.com/hughbe/MacOSRoman)

## Installation

```sh
dotnet add package MacBinaryReader
```

## Usage

### Reading a MacBinary file

```csharp
using MacBinaryReader;

using var stream = File.OpenRead("Expenses.bin");
var file = new MacBinaryFile(stream);

MacBinaryHeader header = file.Header;
Console.WriteLine($"Version: {header.Version}");
Console.WriteLine($"Name: {header.FileName}");
Console.WriteLine($"Type: {header.FileType}, creator: {header.Creator}");
Console.WriteLine($"Created: {header.CreationDate.ToDateTime()}");
Console.WriteLine($"Data fork: {header.DataForkLength} bytes");
Console.WriteLine($"Resource fork: {header.ResourceForkLength} bytes");
```

### Extracting the forks

```csharp
byte[] data = file.GetDataFork();
byte[] resources = file.GetResourceFork();

// Or copy a fork to a stream without holding all of it in memory.
using var output = File.Create("Expenses");
file.GetDataFork(output);
```

### Checking whether a file is MacBinary

```csharp
using var stream = File.OpenRead("download.bin");
if (MacBinaryFile.IsMacBinary(stream))
{
    var file = new MacBinaryFile(stream);
}
```

`IsMacBinary` accepts a MacBinary II or III header whose CRC is valid. A header without a valid CRC is accepted as
MacBinary I only if it has a name, both forks are no longer than 8 MB and bytes 99 to 125 are 0, which is how other
MacBinary readers decide.

### Comparing codes without allocating

```csharp
if (header.FileType.Equals("XLBN") && header.Creator.Equals("XCEL"))
{
    Console.WriteLine("An Excel 1.x worksheet");
}
```

## API overview

### MacBinaryFile

| Member | Description |
|--------|-------------|
| `MacBinaryFile(Stream)` | Reads the header from the stream's position. The stream must be seekable and stay open. |
| `Header` | The 128-byte header. |
| `DataForkOffset`, `ResourceForkOffset`, `CommentOffset` | Where each part starts, from the start of the file. |
| `GetDataFork()`, `GetDataFork(Stream)` | The data fork. |
| `GetResourceFork()`, `GetResourceFork(Stream)` | The resource fork. |
| `GetComment()` | The Finder's Get Info comment (MacBinary II and III). |
| `GetSecondaryHeader()` | The secondary header (MacBinary II and III), which no known program writes. |
| `IsMacBinary(Stream)` | Whether the stream holds a MacBinary file. |

### MacBinaryHeader

| Offset | Size | Property | Description |
|-------:|-----:|----------|-------------|
| 0 | 1 | `OldVersion` | Always 0. |
| 1 | 64 | `FileName` | A `Str63`: a length byte, 0 to 63, then the name in Mac OS Roman. |
| 65 | 4 | `FileType` | A `FourCharCode`, such as `TEXT`. |
| 69 | 4 | `Creator` | A `FourCharCode`, such as `ttxt`. |
| 73 | 1 | `FinderFlags` | The high byte of the Finder flags. |
| 74 | 1 | | Always 0. |
| 75 | 2 | `VerticalPosition` | The icon's position in its window. |
| 77 | 2 | `HorizontalPosition` | |
| 79 | 2 | `WindowOrFolderId` | |
| 81 | 1 | `IsProtected` | Bit 0. |
| 82 | 1 | | Always 0. |
| 83 | 4 | `DataForkLength` | |
| 87 | 4 | `ResourceForkLength` | |
| 91 | 4 | `CreationDate` | A `MacTimestamp`: seconds since 1 January 1904, local time. |
| 95 | 4 | `ModificationDate` | |
| 99 | 2 | `CommentLength` | MacBinary II and III. |
| 101 | 1 | `FinderFlags` | The low byte of the Finder flags, MacBinary II and III. |
| 102 | 4 | `Signature` | `mBIN` in MacBinary III. |
| 106 | 1 | `ScriptCode` | MacBinary III. |
| 107 | 1 | `ExtendedFinderFlags` | MacBinary III. |
| 108 | 8 | | Not used. |
| 116 | 4 | `UnpackedLength` | MacBinary II and III. |
| 120 | 2 | `SecondaryHeaderLength` | MacBinary II and III. |
| 122 | 1 | `VersionWritten` | 129 for MacBinary II, 130 for MacBinary III. |
| 123 | 1 | `MinimumVersion` | 129. |
| 124 | 2 | `Crc` | CRC-16/XMODEM of bytes 0 to 123. |
| 126 | 2 | `Reserved` | |

`Version` is MacBinary III if the header has the `mBIN` signature, MacBinary II if its CRC is valid and
`VersionWritten` is at least 129, and MacBinary I otherwise. MacBinary I has only the high byte of the Finder flags, so
`FinderFlags` leaves the low byte out for it.

The data fork starts at 128, after the secondary header if there is one, and the resource fork and the comment follow
it. Each part starts on a multiple of 128 bytes.

### Other types

| Type | Description |
|------|-------------|
| `FinderFlags` | The Finder flags, with `GetColor()` for the label colour. |
| `Crc16` | CRC-16/XMODEM, computed with `System.IO.Hashing`. |

The file name, the four-character codes and the dates use the types of
[MacTypes](https://github.com/hughbe/MacTypes): `Str63`, `FourCharCode` and `MacTimestamp`. They are stored inline
without allocating. `MacTimestamp.ToDateTime()` gives the wall-clock time the Mac stored, as a `DateTime` of
`Unspecified` kind, since classic Mac OS recorded local time with no time zone.

## Building

```sh
dotnet build
dotnet test
```

## Dumper CLI

```sh
dotnet run --project dumper -- info Expenses.bin
dotnet run --project dumper -- extract Expenses.bin -o out
```

`info` shows every header field. `extract` writes the data fork, and the resource fork beside it with `.rsrc` added to
its name.

## Benchmarks

```sh
dotnet run --project benchmarks -c Release
```

Results on an Apple M4 with .NET 10, measured while the machine was heavily loaded (load average around 30), so an idle
machine runs faster:

| Benchmark | Mean | Allocated |
|-----------|-----:|----------:|
| Parse header | 146 ns | 0 B |
| Detect MacBinary | 29 ns | 0 B |
| Header CRC | 26 ns | 0 B |
| Open file | 117 ns | 184 B |
| Read a 15,333-byte data fork | 720 ns | 15,360 B |
| File name to string | 18 ns | 40 B |

## Tests

The samples in `tests/Samples` were made with macOS's `macbinary encode -t 1`, `-t 2` and `-t 3` from five files whose
type, creator, Finder flags, dates and forks were set with `SetFile`. `Expected` holds the forks they were made from.
`Mac Roman Name.mb2` has a name outside ASCII, which macOS's encoder leaves empty, and `Other` holds a file written by
another MacBinary II encoder.

## Requirements

- .NET 10.0 or later

## Releasing

Pushing a version tag such as `v1.0.1` runs `.github/workflows/release.yml`. It builds and tests the library, packs
it with the tag's version, and publishes the package and its symbols to NuGet with Trusted Publishing, so no API key
is stored. It needs a Trusted Publishing policy on nuget.org for this repository and `release.yml`, and the
repository secret `NUGET_USER` set to the nuget.org account name.

```bash
git tag v1.0.1
git push origin v1.0.1
```

## License

MIT License. See [LICENSE](LICENSE) for details.

Copyright (c) 2026 Hugh Bellamy

## About MacBinary

Dennis Brothers proposed MacBinary in 1985 so that files could be moved between Macs through computers that know
nothing of forks. MacBinary II, from 1987, added a CRC and room for more of the Finder's information, and MacBinary III,
from 1996, added a signature and the script of the file name.

## Related projects

- [BinHexReader](https://github.com/hughbe/BinHexReader): BinHex 4.0 (`.hqx`) files
- [AppleSingleReader](https://github.com/hughbe/AppleSingleReader): AppleSingle and AppleDouble files
- [ResourceForkReader](https://github.com/hughbe/ResourceForkReader): Macintosh resource forks
- [HfsReader](https://github.com/hughbe/HfsReader): HFS volumes
- [MfsReader](https://github.com/hughbe/MfsReader): MFS volumes
- [DiskCopyReader](https://github.com/hughbe/DiskCopyReader): Disk Copy 4.2 images
