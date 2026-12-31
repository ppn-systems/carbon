// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Skin.Elements;

namespace Carbon.Desktop.Hud.Activities.Bounties;

/// <summary>What the pane's button says and does. A contract that nothing can be done with has none.</summary>
internal readonly record struct BountyBoardButton(string LabelKey, UiButtonKind Kind)
{
    /// <summary>The button of a pane, or <see langword="null"/>; abandoning is red only while it asks.</summary>
    public static BountyBoardButton? For(BountyPaneKind pane, bool asking) => pane switch
    {
        BountyPaneKind.Sealed => new("bounty.accept", UiButtonKind.Primary),
        BountyPaneKind.Ready => new("bounty.claim", UiButtonKind.Primary),
        BountyPaneKind.Active => asking ? new("bounty.abandon_confirm", UiButtonKind.Danger) : new("bounty.abandon", UiButtonKind.Secondary),
        BountyPaneKind.Exhausted or BountyPaneKind.Locked or BountyPaneKind.Paid or _ => null,
    };
}
