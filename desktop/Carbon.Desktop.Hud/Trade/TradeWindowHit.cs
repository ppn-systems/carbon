// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Trade;

/// <summary>A hit-test result of the trader window.</summary>
/// <param name="Target">What was hit.</param>
/// <param name="Index">Stock slot, bag slot or line index, or -1.</param>
public readonly record struct TradeWindowHit(TradeWindowTarget Target, int Index = -1)
{
    /// <summary>Gets the empty hit.</summary>
    public static TradeWindowHit None => new(TradeWindowTarget.None);

    /// <summary>Gets whether the hit lands on the "To sell" card or one of its controls.</summary>
    public bool IsSellCard => this.Target is TradeWindowTarget.SellArea or TradeWindowTarget.SellMinus or TradeWindowTarget.SellPlus or
        TradeWindowTarget.SellButton or TradeWindowTarget.ClearSell or TradeWindowTarget.SellScrollUp or TradeWindowTarget.SellScrollDown or
        TradeWindowTarget.SellMaterials;
}
