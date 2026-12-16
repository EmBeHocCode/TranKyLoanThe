using System;

namespace TranKyLoanThe.GameServer.Battle
{
    // CopyInfoDto.resetStarNum and addStarNumByBitDecimal. This merges a
    // resolved outcome, it does not determine victory or award missing stars.
    public static class ChapterStars
    {
        public static int Count(int bits)
        {
            if (bits < 0 || bits > 7) throw new ArgumentOutOfRangeException(nameof(bits));
            return (bits & 1) + ((bits >> 1) & 1) + ((bits >> 2) & 1);
        }

        public static (int Stars, int Bits) Merge(int previous, int previousBits, int normal, int eliteBits)
        {
            if (previous < 0 || previous > 3) throw new ArgumentOutOfRangeException(nameof(previous));
            if (eliteBits == 0 && previousBits == 0 && normal >= 1 && normal <= 3)
                return (Math.Max(previous, normal), 0);
            if (normal != 0 || eliteBits <= 0 || eliteBits > 7 || Count(previousBits) != previous)
                throw new ArgumentException("Inconsistent elite result.");
            int combined = previousBits | eliteBits;
            return (Count(combined), combined);
        }
    }
}
