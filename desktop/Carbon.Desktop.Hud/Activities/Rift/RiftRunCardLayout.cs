// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Rift;

namespace Carbon.Desktop.Hud.Activities.Rift;

/// <summary>
/// The shape of the rift run's card: one line; a second when a member is down or away; the rules and the leave button only
/// while it is open, which it is while the cursor rests on it or it asks whether to leave.
/// </summary>
internal static class RiftRunCardLayout
{
    public const float Width = 300f;
    public const float LineHeight = 34f;
    public const float FallenHeight = 20f;
    public const float DetailHeight = 58f;

    private const float ButtonWidth = 88f;
    private const float ButtonHeight = 26f;

    /// <summary>Gets the members of <paramref name="view"/> who are down or away, as a mask by member index.</summary>
    public static int FallenMask(in RiftView view) =>
        (view.DownMask | view.AwayMask) & ((1 << Math.Min((int)view.MemberCount, RiftRules.MaxMembers)) - 1);

    /// <summary>Gets the card's place on a canvas <paramref name="viewportWidth"/> wide.</summary>
    public static RectangleF Panel(int viewportWidth, in RiftView view, bool open, float top) =>
        new(
            MathF.Round((viewportWidth - Width) * 0.5f),
            top,
            Width,
            LineHeight + (FallenMask(in view) != 0 ? FallenHeight : 0f) + (open ? DetailHeight : 0f));

    /// <summary>Gets the leave button of an open card.</summary>
    public static RectangleF LeaveButton(in RectangleF panel) =>
        new(panel.Right - ButtonWidth - 8f, panel.Bottom - ButtonHeight - 6f, ButtonWidth, ButtonHeight);

    /// <summary>
    /// Gets whether the card is open: it asks whether to leave, or the cursor is on it as it is drawn now, so it does not
    /// close while the cursor goes down to its button.
    /// </summary>
    public static bool IsOpen(int viewportWidth, in RiftView view, bool wasOpen, bool asking, Vector2? cursor, float top) =>
        view.IsRunning && (asking || (cursor is Vector2 at && Panel(viewportWidth, in view, wasOpen, top).Contains(at)));
}
