// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Presence;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.VectorArt.Compiled.Rigs;

/// <summary>
/// The rules of how rank and boss phase look on a monster's body: which overlays it wears, the ink of its outline and the
/// mark above its head. Painting is <c>RigOverlayPainter</c>'s.
/// </summary>
internal static class RigRankLook
{
    private const float InkShare = 0.6f;
    private const float ShardPeriodSeconds = 1.2f;
    private const float ShardBobUnits = 0.6f;
    private const float MarkGapUnits = 1f;

    private static readonly ColorRgba s_veteranInk = new(30, 78, 122, 255);
    private static readonly ColorRgba s_eliteInk = new(183, 121, 31, 255);
    private static readonly ColorRgba s_championInk = new(126, 63, 208, 255);

    /// <summary>Gets the ink of a mythic monster, which its shards are cut from as well.</summary>
    internal static ColorRgba MythicInk { get; } = new(192, 38, 75, 255);

    /// <summary>Gets whether a rank is worn on the head, so nothing else (an event hat) may sit there.</summary>
    internal static bool IsRankMarked(MonsterRank rank) => rank >= MonsterRank.Elite;

    /// <summary>Gets the overlays a monster of <paramref name="rank"/> wears; <paramref name="eliteRig"/> is the art catalog's mark.</summary>
    internal static RigOverlay RankOverlays(MonsterRank rank, bool eliteRig)
    {
        RigOverlay crown = eliteRig ? RigOverlay.EliteCrown : RigOverlay.None;
        return rank switch
        {
            MonsterRank.Veteran => crown | RigOverlay.Veteran,
            MonsterRank.Elite => RigOverlay.EliteCrown | RigOverlay.Elite,
            MonsterRank.Champion => crown | RigOverlay.Champion,
            MonsterRank.Mythic => crown | RigOverlay.Mythic,
            MonsterRank.Boss => RigOverlay.EliteCrown,
            MonsterRank.Normal or _ => crown,
        };
    }

    /// <summary>
    /// Gets the look a monster keeps between its moves: rank and boss phase. A <paramref name="fallen"/> boss died of its
    /// wounds, so it keeps its rage palette and shapes, without flames.
    /// </summary>
    internal static RigOverlay Lasting(MonsterRank rank, bool eliteRig, float currentHealth, float maxHealth, bool fallen)
    {
        RigOverlay look = RankOverlays(rank, eliteRig);
        if (fallen)
        {
            return rank == MonsterRank.Boss ? look | RigOverlay.Rage | RigOverlay.Fallen : look | RigOverlay.Fallen;
        }

        if (BossEnrage.IsEnraged(rank, currentHealth, maxHealth))
        {
            return look | RigOverlay.Rage;
        }

        return BossPhase.Resolve(rank, currentHealth, maxHealth) == 2 ? look | RigOverlay.BossPhaseTwo : look;
    }

    /// <summary>Gets an outline colour with the rank ink mixed in; the colour as it is for unranked rigs.</summary>
    internal static ColorRgba InkOutline(ColorRgba outline, RigOverlay overlays)
    {
        ColorRgba ink = (overlays & RigOverlay.Mythic) != 0 ? MythicInk
            : (overlays & RigOverlay.Champion) != 0 ? s_championInk
            : (overlays & RigOverlay.Elite) != 0 ? s_eliteInk
            : (overlays & RigOverlay.Veteran) != 0 ? s_veteranInk
            : default;
        return ink.A == 0
            ? outline
            : new ColorRgba(Mix(outline.R, ink.R), Mix(outline.G, ink.G), Mix(outline.B, ink.B), outline.A);

        static byte Mix(byte from, byte to) => (byte)MathF.Round(from + ((to - from) * InkShare));
    }

    /// <summary>Gets the mark above the head. The Low preset draws neither horns nor shards.</summary>
    internal static RigHeadMark HeadMark(RigOverlay overlays, bool lowDetail)
    {
        if (!lowDetail && (overlays & RigOverlay.Mythic) != 0)
        {
            return RigHeadMark.Shards;
        }

        if (!lowDetail && (overlays & RigOverlay.Champion) != 0)
        {
            return RigHeadMark.Horns;
        }

        return (overlays & RigOverlay.EliteCrown) != 0 ? RigHeadMark.Crown : RigHeadMark.None;
    }

    /// <summary>
    /// Gets where a head mark stands: at the rig's crown marker, or above the highest thing the rig draws when that is
    /// higher, so no mark covers a disc or a crest.
    /// </summary>
    internal static Vector2 MarkAnchor(Vector2 crown, float drawnTop) => new(crown.X, MathF.Min(crown.Y, drawnTop - MarkGapUnits));

    /// <summary>Gets the height the mythic shards float at, in rig units; 0 when they are held still.</summary>
    internal static float ShardBob(float time, bool still) =>
        still ? 0f : MathF.Sin(time * MathF.Tau / ShardPeriodSeconds) * ShardBobUnits;
}
