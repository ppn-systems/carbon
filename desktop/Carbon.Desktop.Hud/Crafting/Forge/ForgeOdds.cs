// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Enhancement;

namespace Carbon.Desktop.Hud.Crafting.Forge;

/// <summary>The chance of each outcome of one attempt, in <see cref="EnhancementStep.WeightTotal"/>ths.</summary>
internal readonly record struct ForgeOdds(int Success, int NoChange, int Downgrade, int Destroy)
{
    public const int Outcomes = 4;

    public int this[int index] => index switch
    {
        0 => this.Success,
        1 => this.NoChange,
        2 => this.Downgrade,
        _ => this.Destroy,
    };

    public static ForgeOdds Of((int Success, int NoChange, int Downgrade, int Destroy) odds) =>
        new(odds.Success, odds.NoChange, odds.Downgrade, odds.Destroy);
}
