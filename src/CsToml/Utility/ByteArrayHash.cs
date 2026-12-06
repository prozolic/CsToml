using System.IO.Hashing;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;

namespace CsToml.Utility;

internal static class ByteArrayHash
{
    private static readonly long Seed = GenerateSeed();

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int ToInt32(ReadOnlySpan<byte> span)
        => unchecked((int)XxHash3.HashToUInt64(span, Seed));

    private static long GenerateSeed()
    {
        Span<byte> bytes = stackalloc byte[sizeof(long)];
        RandomNumberGenerator.Fill(bytes);
        return BitConverter.ToInt64(bytes);
    }
}

