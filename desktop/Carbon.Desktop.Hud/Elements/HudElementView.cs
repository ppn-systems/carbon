// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.World;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>
/// One screen-space element of the HUD: what it draws in each of the three passes and what it advances per frame. A pass an
/// element has nothing to draw in is left to this class, so no pass of one element can reach into another.
/// </summary>
public abstract class HudElementView
{
    /// <summary>Gets the name <see cref="HudComposition"/> orders this element by.</summary>
    internal abstract HudElement Element { get; }

    /// <summary>Gets whether the overlay list holding only this element is drawn at all.</summary>
    internal virtual bool IsShown => true;

    /// <summary>
    /// Says whether <paramref name="mouse"/>, in window pixels, is on a plate of this element that takes a press, going by
    /// the rectangles it draws. An element with nothing to press takes nothing.
    /// </summary>
    internal virtual PlateKind HitPlate(IWorldReadModel world, Vector2 mouse, int windowWidth, int windowHeight) => PlateKind.None;

    /// <summary>Advances the element's clocks, before the GPU resources are ensured.</summary>
    internal virtual void Step(in HudStep step)
    {
    }

    /// <summary>Reads the world for the frame about to be drawn.</summary>
    internal virtual void Prepare(in HudStep step)
    {
    }

    internal virtual void DrawSkin(SpriteBatch spriteBatch, in HudFrame frame)
    {
    }

    internal virtual void DrawGeometry(in HudFrame frame)
    {
    }

    internal virtual void DrawText(SpriteBatch spriteBatch, in HudFrame frame)
    {
    }
}
