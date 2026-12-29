// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Desktop.Rendering.World.Fishing;

/// <summary>What the plate of a catch says and where it hangs, while a fish is held up.</summary>
/// <param name="ItemId">The fish.</param>
/// <param name="Anchor">The point of the world the plate stands on: just above the fish.</param>
/// <param name="Alpha">0 to 1 as it comes and goes.</param>
/// <param name="IsPerfect">Whether the contest for it was perfect.</param>
internal readonly record struct CatchCard(uint ItemId, Vector2 Anchor, float Alpha, bool IsPerfect = false)
{
    private const float EnterSeconds = 0.18f;
    private const float LeaveSeconds = 0.13f;

    /// <summary>Gets the card of a cast, or <see langword="null"/> while nothing is held up.</summary>
    public static CatchCard? Of(in CastScene scene, Vector2 fisher)
    {
        CastBeat beat = scene.Beat;
        if (beat.Moment != CastMoment.Hold)
        {
            return null;
        }

        float alpha = Math.Clamp(MathF.Min(beat.Age / EnterSeconds, (CastStory.HoldSeconds - beat.Age) / LeaveSeconds), 0f, 1f);
        Vector2 anchor = fisher - new Vector2(0f, FishingCatchPainter.HeldHeight + (FishingCatchPainter.HeldSize * 0.5f));
        return new CatchCard(scene.ItemId, anchor, alpha);
    }
}
