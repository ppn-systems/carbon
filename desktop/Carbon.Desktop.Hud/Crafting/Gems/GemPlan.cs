// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Crafting.Drilling;
using Carbon.Economy.Gems;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Crafting.Gems;

/// <summary>What the gem tab means now for the chosen piece: the one action it offers, its price and why it cannot run.</summary>
/// <param name="Target">The chosen piece or loose gem; empty when none.</param>
/// <param name="Sockets">How many sockets the piece has.</param>
/// <param name="Socket">The picked socket.</param>
/// <param name="Action">Insert, remove, combine or cut.</param>
/// <param name="Price">What it costs.</param>
/// <param name="Reason">The text key of why it cannot run, or null.</param>
/// <param name="GemSlot">The bag slot of the gem an insert takes, or -1.</param>
/// <param name="Held">For a loose gem, how many the bag holds.</param>
/// <param name="Need">For a combine, how many it takes.</param>
/// <param name="Loose">The chosen loose gem, when the target is one.</param>
internal readonly record struct GemPlan(
    ItemSlot Target,
    int Sockets,
    int Socket,
    SocketAction Action,
    long Price,
    string? Reason,
    int GemSlot,
    int Held,
    int Need,
    Gem Loose)
{
    /// <summary>Gets what drilling the picked socket offers; <see cref="DrillQuote.IsOffered"/> is false once it is drilled.</summary>
    public DrillQuote Drill { get; init; }

    /// <summary>Gets the gem a combine gives.</summary>
    public Gem Result => Gem.Of(this.Loose.Kind, this.Loose.Level + 1);

    public bool Enabled => !this.Target.IsEmpty && this.Reason is null;
}
