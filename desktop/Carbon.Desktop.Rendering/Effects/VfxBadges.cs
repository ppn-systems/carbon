// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Effects;

/// <summary>
/// The rules of the shield, sword and clock signs shown above a head: which sheets are badges, how they queue on one figure,
/// where they stand, how long they stay and at what size they are drawn.
/// </summary>
internal static class VfxBadges
{
    /// <summary>Times a badge's sheet is halved when it loads.</summary>
    public const int Halvings = 2;

    /// <summary>How long a badge stays before it starts to fade.</summary>
    public const float HoldSeconds = 0.45f;

    /// <summary>How long a badge is in play.</summary>
    public const float Seconds = HoldSeconds + FadeSeconds;

    private const float FadeSeconds = 0.2f;
    private const float StaggerSeconds = 0.15f;

    // The last frame before the sheet turns into a white outline.
    private const int HeldFrame = 6;

    // World units a sign's picture reaches across, inside the frame of its sheet.
    private const float SignSize = 32f;

    private const float Rise = 56f;
    private const float Spacing = 30f;

    // World units per sheet pixel without pixel art: 48 units for a 128-pixel frame.
    private const float SmoothScale = 0.375f;

    /// <summary>Gets whether the clip is the shield, sword or clock sign.</summary>
    public static bool IsBadge(VfxClipId clipId) =>
        clipId is VfxClipId.SpellDefenseLarge or VfxClipId.SpellAttackLarge or VfxClipId.SpellHasteLarge;

    /// <summary>Puts a badge behind the ones already on the same figure: a moment after the last and one place along.</summary>
    public static void Queue(ref SheetInstance badge, ReadOnlySpan<SheetInstance> playing)
    {
        int ahead = 0;
        for (int i = 0; i < playing.Length; i++)
        {
            ref readonly SheetInstance other = ref playing[i];
            bool sameFigure = IsBadge(other.ClipId) &&
                other.FollowEntityId == badge.FollowEntityId &&
                other.FollowLocalPlayer == badge.FollowLocalPlayer &&
                (other.FollowLocalPlayer || other.FollowEntityId != 0UL || other.Position == badge.Position);
            if (!sameFigure)
            {
                continue;
            }

            ahead++;
            float otherStartsIn = other.DelayRemaining > 0f ? other.DelayRemaining : -other.Elapsed;
            badge.DelayRemaining = MathF.Max(badge.DelayRemaining, otherStartsIn + StaggerSeconds);
        }

        badge.Slot = ahead % 3;
        badge.Rotation = 0f;
        badge.Duration = Seconds;
    }

    /// <summary>Gets where the badge in <paramref name="slot"/> stands from its figure: centre, right, then left.</summary>
    public static Vector2 Offset(int slot) => new(slot == 0 ? 0f : slot == 1 ? Spacing : -Spacing, -Rise);

    /// <summary>Gets the box in world units around the badges that show over the own character; empty without one.</summary>
    public static RectangleF HeroBox(ReadOnlySpan<SheetInstance> playing)
    {
        Vector2 min = new(float.MaxValue, float.MaxValue);
        Vector2 max = new(float.MinValue, float.MinValue);
        foreach (ref readonly SheetInstance badge in playing)
        {
            if (!badge.FollowLocalPlayer || badge.DelayRemaining > 0f || !IsBadge(badge.ClipId))
            {
                continue;
            }

            Vector2 centre = badge.Position + Offset(badge.Slot);
            min = Vector2.Min(min, centre - new Vector2(SignSize * 0.5f));
            max = Vector2.Max(max, centre + new Vector2(SignSize * 0.5f));
        }

        return min.X > max.X ? default : new RectangleF(min.X, min.Y, max.X - min.X, max.Y - min.Y);
    }

    /// <summary>Gets the frame a badge shows.</summary>
    public static int Frame(float elapsed, float fps, int frames) => Math.Min((int)(elapsed * fps), Math.Min(HeldFrame, frames - 1));

    /// <summary>Gets the world units per pixel of the badge's file: one art pixel for each pixel of the halved sheet.</summary>
    public static float Scale(float artPixel, float shrink) => artPixel > 0f ? artPixel / shrink : SmoothScale;
}
