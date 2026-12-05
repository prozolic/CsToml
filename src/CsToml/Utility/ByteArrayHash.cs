using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;

namespace CsToml.Utility;

internal static class ByteArrayHash
{
    private static readonly byte[] Key = RandomNumberGenerator.GetBytes(SipHash.KeySize);
    private static readonly ulong K0 = BinaryPrimitives.ReadUInt64LittleEndian(Key);
    private static readonly ulong K1 = BinaryPrimitives.ReadUInt64LittleEndian(Key.AsSpan(8));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int ToInt32(ReadOnlySpan<byte> span)
        => unchecked((int)SipHash.HashToUInt64(span, K0, K1));
}
