// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Hud.Crafting.Drilling;
using Carbon.Economy.Gems;
using Carbon.Items.Containers;

namespace Carbon.App.Hud.Crafting.Gems;

/// <summary>What the gem tab means now for the chosen piece: the one action it offers, its price and why it cannot run.</summary>
/// <param name="Target">The chosen piece or loose gem; empty when none.</param>
/// <param name="Sockets">How many sockets the piece has.</param>
/// <param name="Socket">The picked socket.</param>
/// <param name="Action">Insert or remove.</param>
/// <param name="Price">What it costs.</param>
/// <param name="Reason">The text key of why it cannot run, or null.</param>
/// <param name="GemSlot">The bag slot of the gem an insert takes, or -1.</param>
internal readonly record struct GemPlan(
    ItemSlot Target,
    int Sockets,
    int Socket,
    SocketAction Action,
    long Price,
    string? Reason,
    int GemSlot)
{
    /// <summary>Gets what drilling the picked socket offers; <see cref="DrillQuote.IsOffered"/> is false once it is drilled.</summary>
    public DrillQuote Drill { get; init; }

    public bool Enabled => !this.Target.IsEmpty && this.Reason is null;
}
