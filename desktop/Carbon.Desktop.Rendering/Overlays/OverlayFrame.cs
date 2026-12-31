// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.World.Terrain.Roofs;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Building;

namespace Carbon.Desktop.Rendering.Overlays;

/// <summary>What one frame hands to everything that floats over the world.</summary>
internal readonly record struct OverlayFrame
{
    public required IWorldReadModel World { get; init; }

    public IVectorArtLibrary? Art { get; init; }

    public required CombatFeedbackTracker Feedback { get; init; }

    public required CameraRig2D Camera { get; init; }

    public required GameFontSet Fonts { get; init; }

    public NumberFontSet? Numbers { get; init; }

    public required OverlayScale Scale { get; init; }

    /// <summary>Gets the width of the window in pixels.</summary>
    public required int Width { get; init; }

    public required int Height { get; init; }

    /// <summary>Gets the animation time in seconds.</summary>
    public float Time { get; init; }

    /// <summary>Gets how dark the night is, 0 to 1.</summary>
    public float Darkness { get; init; }

    /// <summary>Gets the lights of the frame, which a plate is bright by.</summary>
    public List<PointLight>? Lights { get; init; }

    /// <summary>Gets whether the hero is in a fight, when nothing stands over them.</summary>
    public bool InFight => this.Feedback.InFight(this.World, this.World);

    public bool RealmTitles { get; init; }

    public bool CombatNumbers { get; init; }

    public BuildingGrid? Buildings { get; init; }

    /// <summary>Gets the houses whose yard is masked; none while the hero is outdoors.</summary>
    public HousesInView? InteriorHouses { get; init; }

    /// <summary>Gets the house the hero is in, or -1.</summary>
    public int ActiveBuilding { get; init; }

    /// <summary>Gets the box of the world the plate of a fresh catch takes, which no name plate may be laid on.</summary>
    public RectangleF CatchPlate { get; init; }

    public ImpactFeelOptions Feel { get; init; }

    /// <summary>Gets whether the quality preset is Low.</summary>
    public bool Plain { get; init; }

    public ReadOnlySpan<PointLight> LightSpan => this.Lights is null ? default : CollectionsMarshal.AsSpan(this.Lights);

    /// <summary>Gets whether <paramref name="position"/> is outside the house the hero is in, where nothing is named.</summary>
    public bool IsMaskedOut(Vector2 position) =>
        this.ActiveBuilding >= 0 && this.InteriorHouses is not null && this.Buildings is not null &&
        !this.InteriorHouses.IsWorldPositionInBuilding(this.Buildings, position, this.ActiveBuilding);

    /// <summary>Gets a rectangle of the world as it lies on the screen.</summary>
    public RectangleF OnScreen(RectangleF world)
    {
        Vector2 min = new(world.X, world.Y);
        Vector2 max = new(world.X + world.Width, world.Y + world.Height);
        Vector2 a = this.Camera.Camera.WorldToScreen(in min);
        Vector2 b = this.Camera.Camera.WorldToScreen(in max);
        return new RectangleF(a.X, a.Y, b.X - a.X, b.Y - a.Y);
    }
}
