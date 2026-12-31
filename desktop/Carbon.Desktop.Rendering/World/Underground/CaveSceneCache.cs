// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.Common.Mines;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Underground;

/// <summary>
/// The landmarks and puddles of the squares that have been in view, found once each: finding one reads a whole square of
/// tiles. Allocation-free once the squares in view are known.
/// </summary>
internal sealed class CaveSceneCache
{
    private const int Most = 256;

    private readonly Dictionary<(int X, int Y), CaveLandmark?> _landmarks = new(Most);
    private readonly Dictionary<(int X, int Y), PuddleSpot?> _puddles = new(Most);
    private ChunkWorld2D? _world;

    /// <summary>Gets the landmark of a square, if it has one in a cave.</summary>
    public bool TryGetLandmark(ChunkWorld2D world, int squareX, int squareY, out CaveLandmark landmark)
    {
        this.Keep(world);
        if (!_landmarks.TryGetValue((squareX, squareY), out CaveLandmark? known))
        {
            WorldRock rock = new(world);
            known = CaveLandmarks.TryFind(squareX, squareY, in rock, out CaveLandmark found) &&
                UndergroundPlaces.At(world.Generator, found.TileX, found.TileY).Place == UndergroundPlace.Cave
                    ? found
                    : null;
            _landmarks[(squareX, squareY)] = known;
        }

        landmark = known ?? default;
        return known is not null;
    }

    /// <summary>Gets the puddle of a square, if it has one.</summary>
    public bool TryGetPuddle(ChunkWorld2D world, int squareX, int squareY, out PuddleSpot spot)
    {
        this.Keep(world);
        if (!_puddles.TryGetValue((squareX, squareY), out PuddleSpot? known))
        {
            known = CavePuddles.TryFind(world, squareX, squareY, out PuddleSpot found) ? found : null;
            _puddles[(squareX, squareY)] = known;
        }

        spot = known ?? default;
        return known is not null;
    }

    // Another world, or far too many squares: start again.
    private void Keep(ChunkWorld2D world)
    {
        if (!ReferenceEquals(world, _world) || _landmarks.Count >= Most || _puddles.Count >= Most)
        {
            _world = world;
            _landmarks.Clear();
            _puddles.Clear();
        }
    }
}
