// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.IO;

namespace Carbon.Items.LuckyWheel;

/// <summary>What the two spins of the wheel cost in tickets: one roll, or a batch of them (ADR-082).</summary>
/// <param name="Single">Tickets of a single spin.</param>
/// <param name="MultiCount">Rolls of a multi-spin batch.</param>
/// <param name="Multi">Tickets of a multi-spin batch.</param>
internal readonly record struct LuckyWheelSpinPrices(int Single, int MultiCount, int Multi)
{
    /// <summary>Gets the tickets a spin of <paramref name="spinCount"/> rolls costs, or <c>-1</c> if there is no such spin.</summary>
    public int CostOf(int spinCount)
    {
        if (spinCount == 1)
        {
            return this.Single;
        }

        return spinCount == this.MultiCount ? this.Multi : -1;
    }

    /// <summary>Gets the prices <paramref name="document"/> names.</summary>
    /// <exception cref="InvalidDataException">A price or the number of rolls is out of range.</exception>
    public static LuckyWheelSpinPrices From(LuckyWheelDocument document)
    {
        if (document.SingleSpinCost < 1 ||
            document.MultiSpinCount is < 2 or > LuckyWheelTable.MaxMultiSpinCount ||
            document.MultiSpinCost < 1)
        {
            throw new InvalidDataException("lucky_wheel.json requires singleSpinCost >= 1, 2 <= multiSpinCount <= 20, and multiSpinCost >= 1.");
        }

        return new LuckyWheelSpinPrices(document.SingleSpinCost, document.MultiSpinCount, document.MultiSpinCost);
    }
}
