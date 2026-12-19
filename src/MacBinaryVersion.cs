namespace MacBinaryReader;

/// <summary>
/// The version of MacBinary a header follows.
/// </summary>
public enum MacBinaryVersion
{
    /// <summary>MacBinary I (1985): no CRC and no signature.</summary>
    MacBinaryI = 1,

    /// <summary>MacBinary II (1987): adds the low byte of the Finder flags, the header CRC and the version bytes.</summary>
    MacBinaryII = 2,

    /// <summary>MacBinary III (1996): adds the <c>mBIN</c> signature, the script code and the extended Finder flags.</summary>
    MacBinaryIII = 3,
}
