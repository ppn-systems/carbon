// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Hud.Composition;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.App.Hud.Elements;

/// <summary>The only walks over an <see cref="ElementOrder"/> list: each takes one pass of each element, in the list's order.</summary>
internal static class ElementPasses
{
    public static void Step(ReadOnlySpan<ElementView> order, in ElementStep step)
    {
        for (int i = 0; i < order.Length; i++)
        {
            order[i].Step(in step);
        }
    }

    public static void Prepare(ReadOnlySpan<ElementView> order, in ElementStep step)
    {
        for (int i = 0; i < order.Length; i++)
        {
            order[i].Prepare(in step);
        }
    }

    /// <summary>Returns the plate of the first of <paramref name="elements"/> that <paramref name="mouse"/> is on.</summary>
    public static PlateKind HitPlate(ReadOnlySpan<ElementView> elements, Vector2 mouse, int windowWidth, int windowHeight)
    {
        for (int i = 0; i < elements.Length; i++)
        {
            PlateKind hit = elements[i].HitPlate(mouse, windowWidth, windowHeight);
            if (hit != PlateKind.None)
            {
                return hit;
            }
        }

        return PlateKind.None;
    }

    public static void DrawSkins(ReadOnlySpan<ElementView> elements, SpriteBatch spriteBatch, in ElementFrame frame)
    {
        for (int i = 0; i < elements.Length; i++)
        {
            elements[i].DrawSkin(spriteBatch, in frame);
        }
    }

    public static void DrawGeometries(ReadOnlySpan<ElementView> elements, in ElementFrame frame)
    {
        for (int i = 0; i < elements.Length; i++)
        {
            elements[i].DrawGeometry(in frame);
        }
    }

    public static void DrawTexts(ReadOnlySpan<ElementView> elements, SpriteBatch spriteBatch, in ElementFrame frame)
    {
        for (int i = 0; i < elements.Length; i++)
        {
            elements[i].DrawText(spriteBatch, in frame);
        }
    }
}
