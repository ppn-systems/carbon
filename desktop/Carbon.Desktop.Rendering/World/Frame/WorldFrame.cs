// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Atmospherics.Biomes;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Frame;

/// <summary>
/// What one frame of the world is: made once after the clocks have moved, read by every pass, written by none. It holds
/// data of the frame only.
/// </summary>
internal readonly struct WorldFrame
{
    public IWorldReadModel World { get; init; }

    public ChunkWorld2D Chunks { get; init; }

    public CameraRig2D Camera { get; init; }

    /// <summary>Gets the view before the shake: what is culled by.</summary>
    public ViewBounds View { get; init; }

    /// <summary>Gets the camera with its shake, snapped to the low-resolution grid (ADR-051).</summary>
    public Matrix4x4 ViewProj { get; init; }

    public Vector2 Hero { get; init; }

    /// <summary>Gets the animation time in seconds.</summary>
    public float Time { get; init; }

    public float Dt { get; init; }

    public int Width { get; init; }

    public int Height { get; init; }

    public int PixelScale { get; init; }

    /// <summary>Gets the least width of a stroke in world units; zero outside pixel-art mode.</summary>
    public float ArtPixel { get; init; }

    public float TileSize => this.Chunks.TileSize;

    public GraphicsQuality Quality { get; init; }

    /// <summary>Gets whether the preset is Low.</summary>
    public bool Plain => this.Quality == GraphicsQuality.Low;

    public ImpactFeelOptions Feel { get; init; }

    public SkyFrame Sky { get; init; }

    public SkyLight Light { get; init; }

    public SunShadow.State Sun { get; init; }

    /// <summary>Gets the wind of the frame.</summary>
    public WindField Wind { get; init; }

    /// <summary>Gets the wind that carries leaves and petals: none with reduced motion, where they only rise and fall.</summary>
    public WindField LeafWind => this.Feel.ReduceMotion ? this.Wind.Sheltered : this.Wind;

    /// <summary>Gets the light and air of the land under the hero.</summary>
    public BiomeMood Mood { get; init; }

    public PlayerLightProfile HeroLight { get; init; }

    public bool IsNight { get; init; }

    /// <summary>Gets whether the hero is drawn downed for a preview.</summary>
    public bool Downed { get; init; }

    /// <summary>Gets whether solid tiles are shown (debugging).</summary>
    public bool ShowSolids { get; init; }
}
