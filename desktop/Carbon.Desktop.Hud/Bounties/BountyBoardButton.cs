// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.World.Bounties;
using Carbon.Desktop.Ui.Skin;

namespace Carbon.Desktop.Hud.Bounties;

/// <summary>
/// What a card's button says and does. Only a contract that can be handed in gets the ember button, so the board has at
/// most one accent; abandoning is red only while it asks.
/// </summary>
internal readonly record struct BountyBoardButton(string LabelKey, UiButtonKind Kind, bool Enabled, bool Dimmed)
{
    public static BountyBoardButton For(in BountyContractView c, bool hasActive, bool noTurnsLeft, bool asking)
    {
        bool dimmed = c.State == BountySlotState.Available && !hasActive && noTurnsLeft;
        return c.State switch
        {
            BountySlotState.Available => new(
                hasActive ? "bounty.locked" : noTurnsLeft ? "bounty.no_turns" : "bounty.accept", UiButtonKind.Secondary, !hasActive && !noTurnsLeft, dimmed),
            BountySlotState.Completed => new("bounty.claim", UiButtonKind.Primary, true, dimmed),
            BountySlotState.Accepted or _ => new(asking ? "bounty.abandon_confirm" : "bounty.abandon", asking ? UiButtonKind.Danger : UiButtonKind.Secondary, true, dimmed),
        };
    }
}
