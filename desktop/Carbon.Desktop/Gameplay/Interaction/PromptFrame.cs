// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Maps.Travel;
using Carbon.Desktop.Abstractions.World.Exploration;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Status.Targeting;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Gameplay.Interaction;

/// <summary>
/// The prompt of a frame on screen: the box of the thing the interact key is on, or of the plot whose state shows.
/// Allocation-free.
/// </summary>
/// <param name="terrain">The world around the hero.</param>
/// <param name="travel">The journey.</param>
/// <param name="construction">What may be built.</param>
internal sealed class PromptFrame(IWorldTerrainView terrain, ITravelSession travel, IWorldConstructionView construction)
{
    private readonly IWorldTerrainView _terrain = terrain ?? throw new ArgumentNullException(nameof(terrain));
    private Vector2? _aim;

    /// <summary>Takes the cursor in world units: the plot under it is the one whose state shows.</summary>
    public void Aim(Vector2 world) => _aim = world;

    /// <summary>
    /// Builds the prompt for <paramref name="target"/> from the box of the thing it names; the widget puts it where it
    /// covers neither that nor the hero. <see langword="null"/> when nothing is in reach.
    /// </summary>
    /// <param name="target">What the interact key is on.</param>
    /// <param name="worldToScreen">Projects a world position to the screen (the scene's camera).</param>
    /// <param name="hero">The box of the hero in world units, from the feet to the hat.</param>
    /// <param name="textBox">The box of the plate or loot name of an entity on screen, which the prompt stands clear of.</param>
    /// <param name="heroPlate">The box of the hero's own name plate on screen, which the prompt stays off.</param>
    /// <returns>The prompt, or <see langword="null"/>.</returns>
    public InteractionPrompt? BuildPrompt(
        in InteractionTarget target,
        Func<Vector2, Vector2> worldToScreen,
        RectangleF hero,
        Func<ulong, RectangleF>? textBox,
        RectangleF heroPlate)
    {
        ArgumentNullException.ThrowIfNull(worldToScreen);

        // A journey being prepared has the cast bar where the prompt would stand (ADR-187 D5).
        if (travel.Journey.Preparing)
        {
            return null;
        }

        bool farm = target.Kind is InteractionKind.FarmPlant or InteractionKind.FarmWater or InteractionKind.FarmHarvest or InteractionKind.FarmClear;

        // A plot's state shows when the key is on it or has nothing else to do: the plot under the cursor, else the nearest.
        FarmPlotView? plot = null;
        if (farm || !target.Exists)
        {
            plot = FarmInteraction.Shown(_terrain, construction, _aim, in target);
        }

        if (plot is { } shown && (!target.Exists || shown.TileX != target.TileX || shown.TileY != target.TileY))
        {
            float size = _terrain.ChunkWorld.TileSize;
            Vector2 centre = new((shown.TileX + 0.5f) * size, (shown.TileY + 0.5f) * size);
            return new InteractionPrompt(InteractionKind.None, OnScreen(worldToScreen, PlotBox(centre, size)), OnScreen(worldToScreen, hero), shown);
        }

        if (!target.Exists)
        {
            return null;
        }

        float tile = _terrain.ChunkWorld.TileSize;
        RectangleF thing = OnScreen(worldToScreen, ThingBox(in target, tile));
        RectangleF text = target.NetworkId != 0UL && textBox is not null ? textBox(target.NetworkId) : default;
        if (text.Width > 0f && text.Y < thing.Y)
        {
            thing = new RectangleF(thing.X, text.Y, thing.Width, thing.Y + thing.Height - text.Y);
        }

        return new InteractionPrompt(target.Kind, thing, OnScreen(worldToScreen, hero), plot)
        {
            HeroPlate = heroPlate,
            ThingText = text,
            FliesBack = target.Kind == InteractionKind.Portal && string.Equals(_terrain.WorldId, WorldPortalTargets.Skyhaven, StringComparison.OrdinalIgnoreCase),
        };
    }

    // The room a thing takes as it is drawn, in world units around its position: a drop lies low, a person stands tall,
    // and what is built on a tile rises a little over it.
    private static RectangleF ThingBox(in InteractionTarget target, float tile)
    {
        Vector2 at = target.Position;
        if (target.Kind is InteractionKind.PickUp or InteractionKind.PickUpFull)
        {
            return new RectangleF(at.X - 10f, at.Y - 14f, 20f, 20f);
        }

        if (target.NetworkId != 0UL)
        {
            return new RectangleF(at.X - 12f, at.Y - 30f, 24f, 40f);
        }

        return target.Kind is InteractionKind.FarmPlant or InteractionKind.FarmWater or InteractionKind.FarmFill
            or InteractionKind.FarmHarvest or InteractionKind.FarmClear
            ? PlotBox(at, tile)
            : new RectangleF(at.X - (tile * 0.5f), at.Y - (tile * 0.75f), tile, tile * 1.25f);
    }

    private static RectangleF PlotBox(Vector2 centre, float tile) => new(centre.X - (tile * 0.5f), centre.Y - (tile * 0.5f), tile, tile);

    private static RectangleF OnScreen(Func<Vector2, Vector2> worldToScreen, RectangleF box)
    {
        Vector2 min = worldToScreen(new Vector2(box.X, box.Y));
        Vector2 max = worldToScreen(new Vector2(box.X + box.Width, box.Y + box.Height));
        return new RectangleF(min.X, min.Y, max.X - min.X, max.Y - min.Y);
    }
}
