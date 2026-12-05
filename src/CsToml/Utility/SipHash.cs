// -----------------------------------------------------------------------------------------------------------------------------
// This is a port of the SipHash reference C implementation (SipHash-1-3: cROUNDS = 1, dROUNDS = 3, 64-bit output).
//
// Original source: https://github.com/veorq/SipHash/blob/master/siphash.c
// Copyright (c) 2012-2022 Jean-Philippe Aumasson <jeanphilippe.aumasson@gmail.com>
// Copyright (c) 2012-2014 Daniel J. Bernstein <djb@cr.yp.to>
// Licensed under CC0 1.0, MIT or Apache 2.0 with LLVM exceptions: https://github.com/veorq/SipHash#intellectual-property
// -----------------------------------------------------------------------------------------------------------------------------

using CsToml.Extension;
using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace CsToml.Utility;

internal static class SipHash
{
    public const int KeySize = 16;

    public static ulong HashToUInt64(ReadOnlySpan<byte> source, ulong k0, ulong k1)
    {
        ulong v0 = 0x736f6d6570736575UL;
        ulong v1 = 0x646f72616e646f6dUL;
        ulong v2 = 0x6c7967656e657261UL;
        ulong v3 = 0x7465646279746573UL;
        v3 ^= k1;
        v2 ^= k0;
        v1 ^= k1;
        v0 ^= k0;

        var end = source.Length & ~7;
        var left = source.Length & 7;
        var b = (ulong)(uint)source.Length << 56;

        for (var i = 0; i < end; i += 8)
        {
            // U8TO64_LE
            var m = BinaryPrimitives.ReadUInt64LittleEndian(MemoryMarshal.CreateReadOnlySpan(ref source.At(i), 8));
            v3 ^= m;

            SipRound(ref v0, ref v1, ref v2, ref v3);

            v0 ^= m;
        }

        switch (left)
        {
            case 7:
                b |= (ulong)source.At(end + 6) << 48;
                goto case 6;
            case 6:
                b |= (ulong)source.At(end + 5) << 40;
                goto case 5;
            case 5:
                b |= (ulong)source.At(end + 4) << 32;
                goto case 4;
            case 4:
                b |= (ulong)source.At(end + 3) << 24;
                goto case 3;
            case 3:
                b |= (ulong)source.At(end + 2) << 16;
                goto case 2;
            case 2:
                b |= (ulong)source.At(end + 1) << 8;
                goto case 1;
            case 1:
                b |= source.At(end);
                break;
            case 0:
                break;
        }

        v3 ^= b;

        SipRound(ref v0, ref v1, ref v2, ref v3);

        v0 ^= b;
        v2 ^= 0xFF;

        SipRound(ref v0, ref v1, ref v2, ref v3);
        SipRound(ref v0, ref v1, ref v2, ref v3);
        SipRound(ref v0, ref v1, ref v2, ref v3);

        return v0 ^ v1 ^ v2 ^ v3;
    }

    // #define SIPROUND
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void SipRound(ref ulong v0, ref ulong v1, ref ulong v2, ref ulong v3)
    {
        v0 += v1;
        v1 = BitOperations.RotateLeft(v1, 13);
        v1 ^= v0;
        v0 = BitOperations.RotateLeft(v0, 32);
        v2 += v3;
        v3 = BitOperations.RotateLeft(v3, 16);
        v3 ^= v2;
        v0 += v3;
        v3 = BitOperations.RotateLeft(v3, 21);
        v3 ^= v0;
        v2 += v1;
        v1 = BitOperations.RotateLeft(v1, 17);
        v1 ^= v2;
        v2 = BitOperations.RotateLeft(v2, 32);
    }
}
