// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Composition;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>The only walks over a <see cref="HudComposition"/> list: each takes one pass of each element, in the list's order.</summary>
internal static class HudElementPasses
{
    public static void Step(ReadOnlySpan<HudElementView> order, in HudStep step)
    {
        for (int i = 0; i < order.Length; i++)
        {
            order[i].Step(in step);
        }
    }

    public static void Prepare(ReadOnlySpan<HudElementView> order, in HudStep step)
    {
        for (int i = 0; i < order.Length; i++)
        {
            order[i].Prepare(in step);
        }
    }

    /// <summary>Returns the plate of the first of <paramref name="elements"/> that <paramref name="mouse"/> is on.</summary>
    public static PlateKind HitPlate(ReadOnlySpan<HudElementView> elements, IWorldReadModel world, Vector2 mouse, int windowWidth, int windowHeight)
    {
        for (int i = 0; i < elements.Length; i++)
        {
            PlateKind hit = elements[i].HitPlate(world, mouse, windowWidth, windowHeight);
            if (hit != PlateKind.None)
            {
                return hit;
            }
        }

        return PlateKind.None;
    }

    public static void DrawSkins(ReadOnlySpan<HudElementView> elements, SpriteBatch spriteBatch, in HudFrame frame)
    {
        for (int i = 0; i < elements.Length; i++)
        {
            elements[i].DrawSkin(spriteBatch, in frame);
        }
    }

    public static void DrawGeometries(ReadOnlySpan<HudElementView> elements, in HudFrame frame)
    {
        for (int i = 0; i < elements.Length; i++)
        {
            elements[i].DrawGeometry(in frame);
        }
    }

    public static void DrawTexts(ReadOnlySpan<HudElementView> elements, SpriteBatch spriteBatch, in HudFrame frame)
    {
        for (int i = 0; i < elements.Length; i++)
        {
            elements[i].DrawText(spriteBatch, in frame);
        }
    }
}
