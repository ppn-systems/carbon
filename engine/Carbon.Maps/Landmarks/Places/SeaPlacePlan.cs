// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Primitives.Hashing;

namespace Carbon.Maps.Landmarks.Places;

/// <summary>
/// How a wreck or a drowned temple lies (ADR-211 D2). Only the anchor's tile says it, so the client draws from the
/// structure it sees what the server laid the chest and the guards by.
/// </summary>
/// <param name="Layout">Which picture of the kind, 0 to <see cref="Layouts"/> - 1.</param>
/// <param name="Mirrored">Whether it is turned left to right.</param>
public readonly record struct SeaPlacePlan(int Layout, bool Mirrored)
{
    /// <summary>How many pictures each kind has.</summary>
    public const int Layouts = 3;

    /// <summary>The farthest a guard's post lies from the anchor, in tiles.</summary>
    public const int PostReach = 12;

    /// <summary>Gets how many posts a place has for guards.</summary>
    public static int Posts => 5;

    /// <summary>Gets the plan of the place anchored on a tile.</summary>
    public static SeaPlacePlan Of(int anchorX, int anchorY)
    {
        ulong hash = SpatialHash.MixCell(0x534541504C414E21UL, anchorX, anchorY);
        return new SeaPlacePlan((int)(hash % Layouts), ((hash >> 32) & 1UL) != 0UL);
    }

    /// <summary>Gets where the chest lies from the anchor, in tiles.</summary>
    public static (int X, int Y) ChestOffset(PlaceKind kind) => kind == PlaceKind.SunkenTemple ? (0, 4) : (0, 3);

    /// <summary>
    /// Gets the post of a guard from the anchor, in tiles; the first is the champion's, by the chest. The others stand
    /// far enough apart to be drawn off one at a time.
    /// </summary>
    public static (int X, int Y) Post(int index) => index switch
    {
        0 => (2, 5),
        1 => (-12, 0),
        2 => (12, -1),
        3 => (-8, -10),
        4 => (8, -10),
        _ => throw new ArgumentOutOfRangeException(nameof(index), index, "A place has five posts."),
    };
}
