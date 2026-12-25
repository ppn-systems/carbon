// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>The HUD's elements, one per <see cref="HudElement"/>, and the only walk over a <see cref="HudComposition"/> list.</summary>
internal sealed class HudElementRegistry
{
    private readonly HudElementView?[] _views = new HudElementView?[Enum.GetValues<HudElement>().Length];

    public HudElementView this[HudElement element] =>
        _views[(int)element] ?? throw new InvalidOperationException($"HUD element {element} is not registered.");

    public T Register<T>(T view)
        where T : HudElementView
    {
        ArgumentNullException.ThrowIfNull(view);
        if (_views[(int)view.Element] is not null)
        {
            throw new InvalidOperationException($"HUD element {view.Element} is registered twice.");
        }

        _views[(int)view.Element] = view;
        return view;
    }

    public void Step(ReadOnlySpan<HudElement> order, in HudStep step)
    {
        for (int i = 0; i < order.Length; i++)
        {
            this[order[i]].Step(in step);
        }
    }

    public void Prepare(ReadOnlySpan<HudElement> order, in HudStep step)
    {
        for (int i = 0; i < order.Length; i++)
        {
            this[order[i]].Prepare(in step);
        }
    }

    /// <summary>Returns the plate of the first of <paramref name="elements"/> that <paramref name="mouse"/> is on.</summary>
    public PlateKind HitPlate(ReadOnlySpan<HudElement> elements, IWorldReadModel world, Vector2 mouse, int windowWidth, int windowHeight)
    {
        for (int i = 0; i < elements.Length; i++)
        {
            PlateKind hit = this[elements[i]].HitPlate(world, mouse, windowWidth, windowHeight);
            if (hit != PlateKind.None)
            {
                return hit;
            }
        }

        return PlateKind.None;
    }

    public void DrawSkins(ReadOnlySpan<HudElement> elements, SpriteBatch spriteBatch, in HudFrame frame)
    {
        for (int i = 0; i < elements.Length; i++)
        {
            this[elements[i]].DrawSkin(spriteBatch, in frame);
        }
    }

    public void DrawGeometries(ReadOnlySpan<HudElement> elements, in HudFrame frame)
    {
        for (int i = 0; i < elements.Length; i++)
        {
            this[elements[i]].DrawGeometry(in frame);
        }
    }

    public void DrawTexts(ReadOnlySpan<HudElement> elements, SpriteBatch spriteBatch, in HudFrame frame)
    {
        for (int i = 0; i < elements.Length; i++)
        {
            this[elements[i]].DrawText(spriteBatch, in frame);
        }
    }
}
