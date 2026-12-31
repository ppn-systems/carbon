// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Rendering.World.Structures;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs.Geometry;

/// <summary>
/// How opaque the roof of a house is (ADR-027 D15): whole from outside, see-through while it covers the body of a hero
/// who stands outside, lifted off the house the hero stands in. <see cref="Follow"/>, once a frame, moves the shown
/// values there.
/// </summary>
internal sealed class RoofOpacity(HousesInView houses, PlayerPlace place, RoofArea area) : IRoofOpacity
{
    /// <summary>UI: opacity of a roof that covers the body of a hero who stands outside.</summary>
    internal const float OverHero = 0.35f;

    private readonly RoofFade _fade = new();
    private readonly List<bool> _covering = new(64);

    /// <summary>The opacity a roof is wanted with.</summary>
    /// <param name="inside">Whether the hero stands in a room of the house.</param>
    /// <param name="coversHero">Whether its roof covers the body of a hero who stands outside.</param>
    internal static float WantedFor(bool inside, bool coversHero) => inside ? 0f : coversHero ? OverHero : 1f;

    /// <summary>Gets whether the roof of the building is lifted off.</summary>
    public bool IsCutAway(int building) => building == place.Standing;

    /// <summary>Moves every roof in view one frame toward what the hero's place asks for.</summary>
    /// <param name="hero">The box of the hero's body in world pixels.</param>
    /// <param name="dt">Frame time in seconds.</param>
    /// <param name="reduceMotion">Whether roofs jump instead of fading.</param>
    public void Follow(in RectangleF hero, float dt, bool reduceMotion)
    {
        _covering.Clear();
        for (int i = 0; i < houses.BuildingCount; i++)
        {
            _covering.Add(false);
        }

        int standing = place.Standing;
        for (int i = 0; standing < 0 && i < houses.RoomCount; i++)
        {
            if (area.Covers(i, in hero))
            {
                _covering[houses.BuildingOf(i)] = true;
            }
        }

        for (int i = 0; i < houses.BuildingCount; i++)
        {
            _fade.Advance(houses.BoundsOf(i), WantedFor(i == standing, _covering[i]), dt, reduceMotion);
        }
    }

    /// <summary>Gets the opacity the roof of a building is shown with.</summary>
    public float Of(int building) => _fade.ShownOf(houses.BoundsOf(building));

    /// <summary>
    /// Gets the opacity of the front of a building and of its shadow: a roof that lets a hero show through keeps its
    /// front, and only a lifted roof takes the front with it.
    /// </summary>
    public float FrontOf(int building) => MathF.Min(1f, this.Of(building) / OverHero);

    /// <summary>Gets the opacity of the roof over a tile; 0 for a tile under no roof.</summary>
    public float OfTile(int tileX, int tileY) =>
        houses.TryGetRoomOfTile(tileX, tileY, out int room) ? this.Of(houses.BuildingOf(room)) : 0f;
}
