// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Abstractions;

namespace Carbon.Desktop.Rendering.World.Flight;

/// <summary>What one frame of a flight is drawn with and for.</summary>
/// <param name="Device">The graphics device.</param>
/// <param name="Art">The art the hero is drawn from.</param>
/// <param name="Terrain">The sky over the world.</param>
/// <param name="Inventory">What the hero wears.</param>
/// <param name="Profile">The hero's race and look.</param>
/// <param name="Sprites">The batch of the caption.</param>
/// <param name="Skin">The skin of the caption's plate.</param>
/// <param name="Font">The caption's font.</param>
/// <param name="Projection">The HUD canvas on the window.</param>
/// <param name="Window">The window in pixels.</param>
/// <param name="Canvas">The HUD canvas in its units.</param>
internal readonly record struct FlightRequest(
    IGraphicsDevice Device,
    IVectorArtLibrary? Art,
    IWorldTerrainView Terrain,
    IWorldInventoryView Inventory,
    ICharacterProfile Profile,
    SpriteBatch Sprites,
    NineSliceUiSkin Skin,
    BitmapFont Font,
    Matrix4x4 Projection,
    (int Width, int Height) Window,
    (int Width, int Height) Canvas)
{
    /// <summary>Gets the animation clock.</summary>
    public float Time { get; init; }

    /// <summary>Gets the hour of the day.</summary>
    public float Hour { get; init; }

    /// <summary>Gets the depth of the night, 0 to 1.</summary>
    public float Night { get; init; }

    /// <summary>Gets the rain, 0 to 1.</summary>
    public float Rain { get; init; }

    /// <summary>Gets the player's comfort and graphics choices.</summary>
    public FlightSettings Settings { get; init; }
}
