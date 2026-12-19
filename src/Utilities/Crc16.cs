using System.Buffers.Binary;

namespace MacBinaryReader.Utilities;

/// <summary>
/// The CRC of a MacBinary II and III header: CRC-16/XMODEM (polynomial 0x1021, initial value 0, no reflection).
/// </summary>
public static class Crc16
{
    private const ushort Polynomial = 0x1021;

    // Four tables of 256 entries. Table k holds the CRC of a byte followed by k zero bytes, so four bytes can be
    // folded into the CRC with four independent lookups (slicing by four).
    private static readonly ushort[] s_tables = CreateTables();

    /// <summary>
    /// Computes the CRC of the given bytes.
    /// </summary>
    /// <param name="data">The bytes.</param>
    /// <param name="crc">The CRC of the bytes before these, to continue from.</param>
    /// <returns>The CRC.</returns>
    public static ushort Compute(ReadOnlySpan<byte> data, ushort crc = 0)
    {
        ReadOnlySpan<ushort> tables = s_tables;
        ReadOnlySpan<ushort> t0 = tables[..256];
        ReadOnlySpan<ushort> t1 = tables.Slice(256, 256);
        ReadOnlySpan<ushort> t2 = tables.Slice(512, 256);
        ReadOnlySpan<ushort> t3 = tables.Slice(768, 256);
        uint value = crc;
        while (data.Length >= 4)
        {
            uint word = BinaryPrimitives.ReadUInt32BigEndian(data) ^ (value << 16);
            value = (uint)(t3[(byte)(word >> 24)] ^ t2[(byte)(word >> 16)] ^ t1[(byte)(word >> 8)] ^ t0[(byte)word]);
            data = data[4..];
        }

        foreach (byte b in data)
        {
            value = (ushort)((value << 8) ^ t0[(byte)((value >> 8) ^ b)]);
        }

        return (ushort)value;
    }

    private static ushort[] CreateTables()
    {
        var tables = new ushort[4 * 256];
        for (int i = 0; i < 256; i++)
        {
            int crc = i << 8;
            for (int bit = 0; bit < 8; bit++)
            {
                crc = (crc & 0x8000) != 0 ? (crc << 1) ^ Polynomial : crc << 1;
            }

            tables[i] = (ushort)crc;
        }

        for (int k = 1; k < 4; k++)
        {
            for (int i = 0; i < 256; i++)
            {
                ushort previous = tables[(k - 1) * 256 + i];
                tables[k * 256 + i] = (ushort)((previous << 8) ^ tables[previous >> 8]);
            }
        }

        return tables;
    }
}
