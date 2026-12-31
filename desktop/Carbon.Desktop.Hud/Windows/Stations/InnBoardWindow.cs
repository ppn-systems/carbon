// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Minimap.Markers;
using Carbon.Desktop.Hud.Minimap.Travel;
using Carbon.Maps.Building;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks.Places;

namespace Carbon.Desktop.Hud.Windows.Stations;

/// <summary>
/// The board of a wayfarer inn (ADR-212 D5): the way to the nearest village and cave mouth. The client works it out from
/// the seed, off the frame, and keeps the answer; nothing is asked of the server and nothing goes on the map.
/// </summary>
public sealed class InnBoardWindow : HudWindow
{
    private readonly HudSurface _surface;
    private readonly InnBoardWidget _widget;
    private (ulong Seed, int TileX, int TileY) _read;

    internal InnBoardWindow(HudSurface surface, KnownVillages? villages = null)
    {
        _surface = surface;
        _widget = new InnBoardWidget(villages);
    }

    internal override bool TakesPointerOnly => true;

    /// <summary>Gets the tile of the board the window was opened at.</summary>
    public (int TileX, int TileY) Tile { get; private set; }

    /// <summary>Gets the answer of the board last opened, running or done; <see langword="null"/> where there is none to read.</summary>
    internal Task<BoardReading>? Reading { get; private set; }

    /// <summary>Opens the window at the board on a tile and reads it when it has not been read.</summary>
    public void Open(IWorldReadModel world, int tileX, int tileY)
    {
        ArgumentNullException.ThrowIfNull(world);
        this.Tile = (tileX, tileY);
        (ulong, int, int) asked = (world.WorldSeed, tileX, tileY);
        if ((this.Reading is null || this.Reading.IsFaulted || _read != asked) &&
            world.ChunkWorld.Generator is ProceduralWorldGenerator generator)
        {
            _read = asked;
            this.Reading = Task.Run(() => BoardReading.At(generator, tileX, tileY));
        }

        this.Registry.Open(this);
    }

    /// <summary>Shows the window with an answer already known.</summary>
    internal void Show(int tileX, int tileY, BoardReading reading)
    {
        this.Tile = (tileX, tileY);
        this.Reading = Task.FromResult(reading);
        this.Registry.Open(this);
    }

    internal override void Render(in HudWindowFrame f)
    {
        f.DrawScrim(110);
        _widget.Render(in f, this.Reading is { IsCompletedSuccessfully: true } done ? done.Result : null, this.Tile, _surface.State.PointerDown);
    }

    internal override bool StaysOpen(IWorldSession session) =>
        StationWindowReach.CanStillReach(session, this.Tile.TileX, this.Tile.TileY, InteractionReach.Of(StructureKind.InnBoard));

    internal override void Sync(IWorldSession session, float dt)
    {
        if (this.IsOpen && (this.Registry.IsCovered(this) || !this.StaysOpen(session)))
        {
            this.Registry.Close(this);
        }
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height)
    {
        Graphics.Batching.Common.RectangleF panel = InnBoardLayout.Panel(width, height);
        return InnBoardLayout.Close(in panel).Contains(mouse);
    }

    internal override bool Contains(Vector2 mouse, int width, int height) => InnBoardLayout.Panel(width, height).Contains(mouse);

    internal override bool HandlePointer(IWorldSession session, in HudWindowInput pointer)
    {
        Graphics.Batching.Common.RectangleF panel = InnBoardLayout.Panel(pointer.ViewportWidth, pointer.ViewportHeight);
        if (!panel.Contains(pointer.Mouse) || InnBoardLayout.Close(in panel).Contains(pointer.Mouse))
        {
            this.Registry.Close(this);
        }

        return true;
    }

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
        Graphics.Batching.Common.RectangleF panel = InnBoardLayout.Panel(width, height);
        targets.Add(InnBoardLayout.Close(in panel));
    }
}
