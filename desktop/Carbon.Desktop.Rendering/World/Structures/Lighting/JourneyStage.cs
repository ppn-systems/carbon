// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Maps.Travel;
using Carbon.Desktop.Abstractions.World.Exploration;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Building.Structures;

namespace Carbon.Desktop.Rendering.World.Structures.Lighting;

/// <summary>
/// Stages the preparations in view (ADR-187 D5): how long each has run, the runes at the feet, and which balloon's burner
/// flares. The player's own journey is told in full; of another's only that they prepare, so what carries them is read
/// from what they stand beside.
/// </summary>
internal sealed class JourneyStage
{
    private const int Travellers = 32;
    private const ulong OwnKey = ulong.MaxValue;

    // How fast another's ring fills is a picture only: the server alone decides when they leave.
    private const float OtherRingFill = 5f;
    private const float OtherBalloonFill = 2f;

    // A traveller not seen for this long has begun anew when seen again.
    private const float ForgetSeconds = 0.3f;

    private readonly Traveller[] _travellers = new Traveller[Travellers];
    private readonly (int X, int Y)[] _flaring = new (int, int)[4];
    private int _flares;
    private readonly PointLight[] _glows = new PointLight[Travellers];
    private int _lit;

    /// <summary>Gets the tiles of the balloons someone is about to board this frame.</summary>
    public ReadOnlySpan<(int X, int Y)> Flaring => _flaring.AsSpan(0, _flares);

    /// <summary>Gets the light each ring of runes casts this frame, so it reads at night.</summary>
    public ReadOnlySpan<PointLight> Glows => _glows.AsSpan(0, _lit);

    /// <summary>Forgets the frame before.</summary>
    public void Begin() => (_flares, _lit) = (0, 0);

    /// <summary>Draws the runes of the player's own journey, if one is being prepared.</summary>
    public void DrawOwn(GeometryBatch batch, IWorldTerrainView terrain, ITravelSession travel, Vector2 foot, float time, bool reduceMotion, bool reduceFlashes)
    {
        ArgumentNullException.ThrowIfNull(travel);
        JourneyView journey = travel.Journey;
        if (journey.Preparing)
        {
            this.Draw(batch, terrain, foot, OwnKey, journey.Serial, journey.Kind, journey.Milliseconds / 1000f, time, reduceMotion, reduceFlashes);
        }
    }

    /// <summary>Draws the runes of another player who prepares.</summary>
    public void DrawOther(
        GeometryBatch batch, IWorldTerrainView terrain, ulong networkId, Vector2 foot, float time, bool reduceMotion, bool reduceFlashes)
    {
        ArgumentNullException.ThrowIfNull(terrain);
        JourneyKind kind = Near(terrain, foot, StructureKind.AirshipBalloon, out _)
            ? JourneyKind.Balloon
            : Near(terrain, foot, StructureKind.Waystone, out _) ? JourneyKind.Waystone : JourneyKind.Recall;
        float seconds = kind == JourneyKind.Balloon ? OtherBalloonFill : OtherRingFill;
        this.Draw(batch, terrain, foot, networkId, 0U, kind, seconds, time, reduceMotion, reduceFlashes);
    }

    private static bool Near(IWorldTerrainView terrain, Vector2 position, StructureKind kind, out (int X, int Y) found)
    {
        float tile = terrain.ChunkWorld.TileSize;
        int cx = (int)MathF.Floor(position.X / tile);
        int cy = (int)MathF.Floor(position.Y / tile);
        for (int dy = -2; dy <= 2; dy++)
        {
            for (int dx = -2; dx <= 2; dx++)
            {
                if (terrain.ChunkWorld.Buildings.TryGetStructure(cx + dx, cy + dy, out StructureTile standing) && standing.Type == kind)
                {
                    found = (cx + dx, cy + dy);
                    return true;
                }
            }
        }

        found = default;
        return false;
    }

    private void Draw(
        GeometryBatch batch, IWorldTerrainView terrain, Vector2 foot, ulong key, uint serial, JourneyKind kind, float seconds, float time,
        bool reduceMotion, bool reduceFlashes)
    {
        float elapsed = this.Elapsed(key, serial, time);
        if (kind == JourneyKind.Balloon && _flares < _flaring.Length && Near(terrain, foot, StructureKind.AirshipBalloon, out (int X, int Y) balloon))
        {
            _flaring[_flares++] = balloon;
        }

        if (_lit < _glows.Length)
        {
            float progress = Math.Clamp(elapsed / MathF.Max(0.1f, seconds), 0f, 1f);
            _glows[_lit++] = new PointLight(foot, 90f + (50f * progress), JourneyRunes.Hue(kind), 0.35f + (0.4f * progress));
        }

        JourneyRunes.Draw(batch, foot, kind, elapsed, seconds, time, reduceMotion, reduceFlashes);
    }

    private float Elapsed(ulong key, uint serial, float time)
    {
        int free = 0;
        for (int i = 0; i < _travellers.Length; i++)
        {
            ref Traveller traveller = ref _travellers[i];
            if (traveller.Key == key)
            {
                if (traveller.Serial != serial || time - traveller.Seen > ForgetSeconds || time < traveller.Since)
                {
                    traveller = new Traveller(key, serial, time, time);
                }

                traveller.Seen = time;
                return time - traveller.Since;
            }

            if (_travellers[i].Seen < _travellers[free].Seen)
            {
                free = i;
            }
        }

        _travellers[free] = new Traveller(key, serial, time, time);
        return 0f;
    }

    private record struct Traveller(ulong Key, uint Serial, float Since, float Seen);
}
