// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Graphics.Animation.Directions;

namespace Carbon.Desktop.Rendering.World.Fishing;

/// <summary>The own cast, resolved for one frame.</summary>
/// <param name="Shows">Whether anything of it is drawn.</param>
/// <param name="Clip">The clip the fisher holds, or <see langword="null"/> for their own.</param>
/// <param name="Facing">The way the fisher turns, to the float.</param>
/// <param name="RodAngle">The screen angle of the rod's tip, or <see langword="null"/> for the hand's own.</param>
/// <param name="Water">The point of the water the float lies on.</param>
/// <param name="Flight">0 to 1 of the cast's arc, 1 once landed.</param>
/// <param name="Reel">0 to 1 of the line being wound in, or negative.</param>
/// <param name="Leap">0 to 1 of the fish leaping in, or negative.</param>
/// <param name="Bite">Whether a fish has the hook.</param>
/// <param name="Under">The cells the float stands below its point.</param>
/// <param name="Age">Seconds since the server last spoke of it.</param>
/// <param name="ItemId">The fish of a catch.</param>
/// <param name="Time">Render clock of the frame.</param>
/// <param name="Still">Whether motion is reduced.</param>
internal readonly record struct FishingScene(
    bool Shows,
    string? Clip,
    Direction8 Facing,
    float? RodAngle,
    Vector2 Water,
    float Flight,
    float Reel,
    float Leap,
    bool Bite,
    int Under,
    float Age,
    uint ItemId,
    float Time,
    bool Still)
{
    public const string HoldClip = "fish";
    public const string HoldSideClip = "fish_side";
}
