// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Items.Repair;

/// <summary>What a repair is priced with: the step size, the material share of each tier and the smith's fee.</summary>
public sealed class RepairPrices
{
    private readonly int[] _tierPercent;

    internal RepairPrices(int stepPercent, int[] tierPercent, SmithFee smith)
    {
        this.StepPercent = stepPercent;
        _tierPercent = tierPercent;
        this.Smith = smith;
    }

    /// <summary>Gets the durability one step restores, in percent of the item's maximum.</summary>
    public int StepPercent { get; }

    /// <summary>Gets the steps of a full repair (0 to max).</summary>
    public int StepsPerFullRepair => 100 / this.StepPercent;

    /// <summary>Gets the blacksmith's fee.</summary>
    public SmithFee Smith { get; }

    /// <summary>Gets the material share of <paramref name="steps"/> steps of an item of <paramref name="tier"/>, over <c>100 x steps per full repair</c>.</summary>
    internal int MaterialScale(int tier, int steps) => _tierPercent[tier] * steps;
}
