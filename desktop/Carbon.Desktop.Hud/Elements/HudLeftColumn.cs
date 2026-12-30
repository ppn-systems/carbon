// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Party;
using Carbon.Desktop.Hud.Pets;
using Carbon.Desktop.Hud.PlayerFrame;
using Carbon.Desktop.Hud.Targeting;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>
/// The stack of the top-left column: the player frame, the targeted player, the party and the pet, 6 px apart. When its
/// foot would come nearer than <see cref="ChatClearance"/> to the chat box, the party rows shrink to name and health.
/// Drawing and hit testing read the same instance, arranged once a frame.
/// </summary>
public sealed class HudLeftColumn
{
    /// <summary>Left edge of every frame of the column.</summary>
    public const float X = HudColumnLayout.EdgeMargin;

    /// <summary>Width of every frame of the column.</summary>
    public const float Width = HudColumnLayout.ColumnWidth;

    /// <summary>Space between the frames.</summary>
    public const float Gap = 6f;

    /// <summary>The space kept above the chat box.</summary>
    public const float ChatClearance = 8f;

    internal HudLeftColumn() => this.Arrange(float.MaxValue, targets: 0, members: 0, pet: false);

    /// <summary>Gets where the targeted player's card starts.</summary>
    public float TargetTop { get; private set; }

    /// <summary>Gets the party frame's place.</summary>
    public PartyLayout Party { get; private set; }

    /// <summary>Gets where the pet frame starts.</summary>
    public float PetTop { get; private set; }

    /// <summary>Gets the foot of the column.</summary>
    public float Bottom { get; private set; }

    /// <summary>Stacks the frames that show this frame above <paramref name="chatTop"/>.</summary>
    internal void Arrange(float chatTop, int targets, int members, bool pet)
    {
        this.TargetTop = PlayerFrameWidget.Top + PlayerFrameWidget.Height + Gap;
        this.Stack(targets, members, pet, PartyLayout.FullRow);
        if (members > 0 && this.Bottom > chatTop - ChatClearance)
        {
            this.Stack(targets, members, pet, PartyLayout.CompactRow);
        }
    }

    private void Stack(int targets, int members, bool pet, float rowHeight)
    {
        float next = this.TargetTop;
        float bottom = PlayerFrameWidget.Top + PlayerFrameWidget.Height;
        if (targets > 0)
        {
            bottom = next + PlayerTargetWidget.HeightOf(targets);
            next = bottom + Gap;
        }

        this.Party = new PartyLayout(next, rowHeight);
        if (members > 0)
        {
            bottom = next + PartyFrameWidget.HeightOf(members, rowHeight);
            next = bottom + Gap;
        }

        this.PetTop = next;
        this.Bottom = pet ? next + PetFrameWidget.Height : bottom;
    }
}
