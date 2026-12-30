// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.World.Fishing.Painters;
using Carbon.Graphics.Animation.Directions;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Rendering.World.Fishing;

/// <summary>
/// Resolves a cast frame by frame: one's own, followed from what the server says, and another's from what was told of it.
/// </summary>
internal sealed class CastDirector
{
    private readonly CastLog _log = new();

    /// <summary>
    /// Gets whether a rod is in a fisher's hand: one stands, on their own feet, holding an item that can fish. How the art
    /// carries it is the art's matter.
    /// </summary>
    public static bool HoldsRod(ItemArchetype? held, bool downed, bool riding, bool aboard) =>
        !downed && !riding && !aboard && held is not null && (held.Capabilities & ToolCapabilities.Fishing) != 0;

    /// <summary>Resolves the cast for this frame.</summary>
    /// <param name="view">What the server says.</param>
    /// <param name="fisher">The fisher's position.</param>
    /// <param name="tileSize">World units of a tile.</param>
    /// <param name="hasRod">Whether a rod is in the fisher's hand.</param>
    /// <param name="feel">Motion options.</param>
    /// <param name="time">Render clock in seconds.</param>
    /// <param name="slipping">Whether the fish of a contest is off the zone.</param>
    public CastScene Prepare(
        in FishingView view, Vector2 fisher, float tileSize, bool hasRod, ImpactFeelOptions feel, float time, bool slipping = false)
    {
        CastReport report = _log.Note(in view, fisher, time);
        return Scene(in report, fisher, tileSize, hasRod, feel, time) with { Slipping = slipping };
    }

    /// <summary>Resolves another player's cast for this frame (ADR-153).</summary>
    public static CastScene OfAnother(in RemoteCast cast, Vector2 fisher, float tileSize, bool hasRod, ImpactFeelOptions feel, float time)
    {
        CastReport report = SeenCastStory.Of(in cast, feel.ReduceMotion);
        return Scene(in report, fisher, tileSize, hasRod, feel, time);
    }

    /// <summary>Gets where the float lies on a water tile: the middle of it.</summary>
    public static Vector2 WaterOf(int tileX, int tileY, float tileSize) => new((tileX + 0.5f) * tileSize, (tileY + 0.5f) * tileSize);

    private static CastScene Scene(in CastReport report, Vector2 fisher, float tileSize, bool hasRod, ImpactFeelOptions feel, float time)
    {
        CastBeat beat = CastStory.Of(
            report.Before, report.Now, report.Age, NibbleSchedule.SeedOf(report.TileX, report.TileY), feel.ReduceMotion);
        if (!hasRod || beat.Moment == CastMoment.None)
        {
            return default;
        }

        Vector2 water = WaterOf(report.TileX, report.TileY, tileSize);
        // A catch is shown to the one who looks on.
        Direction8 facing = beat.Moment == CastMoment.Hold
            ? Direction8.South
            : DirectionExtensions.FromVector(water - fisher, Direction8.South);
        return new CastScene(beat, water, facing, report.ItemId, time, feel, Size: report.Size);
    }
}
