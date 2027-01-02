// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.VectorArt;
using Carbon.App.VectorArt.Compiled;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Caverns.Kinds;
using Carbon.Maps.Data;

namespace Carbon.App.Rendering.Feedback.NumbersAndImpacts;

/// <summary>
/// The colours a struck prop's chips have: the three largest fills of its own art, found once for each kind, so that
/// what flies off looks like the thing that was struck.
/// </summary>
internal sealed class PropChipColors(IVectorArtLibrary? art)
{
    private IVectorArtLibrary? _art = art;
    private const int Picks = 3;
    private const byte FaintAlpha = 160;

    private static readonly ColorRgba s_plain = new(148, 163, 184, 255);

    private readonly ColorRgba[] _colours = new ColorRgba[256 * Picks];
    private readonly bool[] _known = new bool[256];

    private int _palette;

    /// <summary>Gives the great rock's chips the colours of the kind of mine it stands in (ADR-228 D1).</summary>
    public void UseMine(MineKind mine)
    {
        _palette = (int)mine;
        _known[(byte)MapPropKind.GreatRock] = false;
    }

    /// <summary>Takes the colours from <paramref name="art"/> from now on, as after the art was loaded again.</summary>
    public void UseArt(IVectorArtLibrary? art)
    {
        _art = art;
        Array.Clear(_known);
    }

    /// <summary>Gets one of the three colours of a wall or other structure, by what it is built of.</summary>
    public static ColorRgba OfStructure(StructureMaterial material, int pick)
    {
        ColorRgba body = material switch
        {
            StructureMaterial.Stone => new ColorRgba(132, 140, 152, 255),
            StructureMaterial.Metal => new ColorRgba(120, 144, 168, 255),
            StructureMaterial.Wood or _ => new ColorRgba(168, 112, 62, 255),
        };
        return (pick % Picks) switch
        {
            0 => body,
            1 => Shade(body, 1.25f),
            _ => Shade(body, 0.75f),
        };
    }

    /// <summary>Gets one of the three colours of <paramref name="kind"/>, largest fill first.</summary>
    public ColorRgba Of(MapPropKind kind, int pick)
    {
        int at = (byte)kind;
        if (!_known[at])
        {
            this.Find(kind);
        }

        return _colours[(at * Picks) + (pick % Picks)];
    }

    private void Find(MapPropKind kind)
    {
        int first = (byte)kind * Picks;
        _known[(byte)kind] = true;
        Span<ColorRgba> colours = _colours.AsSpan(first, Picks);
        colours.Fill(s_plain);
        if (_art is null || !_art.TryGetProp((byte)kind, out CompiledPropArt? prop) || prop.GroundBodies[0].Length == 0)
        {
            return;
        }

        Span<float> areas = stackalloc float[Picks];
        CompiledVectorShape[][] bodies = prop.GroundBodies[0];
        Take(bodies[kind == MapPropKind.GreatRock ? _palette % bodies.Length : 0], colours, areas);
        if (prop.HasCanopy && prop.CanopyCrowns.Length > 0)
        {
            Take(prop.CanopyCrowns[0][0], colours, areas);
        }

        // Art of one or two colours: its own shades make up the three.
        for (int i = 1; i < Picks; i++)
        {
            if (areas[i] <= 0f && areas[0] > 0f)
            {
                colours[i] = Shade(colours[0], i == 1 ? 1.25f : 0.75f);
            }
        }
    }

    private static void Take(CompiledVectorShape[] shapes, Span<ColorRgba> colours, Span<float> areas)
    {
        foreach (CompiledVectorShape shape in shapes)
        {
            if (shape.Color.A < FaintAlpha)
            {
                continue;
            }

            float area = AreaOf(in shape);
            int held = -1;
            for (int i = 0; i < Picks; i++)
            {
                if (areas[i] > 0f && colours[i].Equals(shape.Color))
                {
                    held = i;
                }
            }

            // A colour painted twice counts once, with the larger of the two.
            int slot = held >= 0 ? held : Picks - 1;
            if (area <= areas[slot])
            {
                continue;
            }

            areas[slot] = area;
            colours[slot] = shape.Color;
            for (; slot > 0 && areas[slot] > areas[slot - 1]; slot--)
            {
                (areas[slot], areas[slot - 1]) = (areas[slot - 1], areas[slot]);
                (colours[slot], colours[slot - 1]) = (colours[slot - 1], colours[slot]);
            }
        }
    }

    private static float AreaOf(in CompiledVectorShape shape)
    {
        switch (shape.Kind)
        {
            case VectorShapeKind.Ellipse:
                return MathF.PI * MathF.Abs(shape.P1.X * shape.P1.Y);
            case VectorShapeKind.Rect:
                return MathF.Abs(shape.P1.X * shape.P1.Y);
            case VectorShapeKind.Capsule:
            case VectorShapeKind.Line:
                return Vector2.Distance(shape.P0, shape.P1) * shape.Thickness;
            case VectorShapeKind.Polygon:
            case VectorShapeKind.Ring:
            default:
                Vector2[] points = shape.PolygonPoints ?? [];
                float twice = 0f;
                for (int i = 0; i < points.Length; i++)
                {
                    Vector2 a = points[i];
                    Vector2 b = points[(i + 1) % points.Length];
                    twice += (a.X * b.Y) - (b.X * a.Y);
                }

                return MathF.Abs(twice) * 0.5f;
        }
    }

    private static ColorRgba Shade(ColorRgba colour, float by) => new(
        (byte)Math.Clamp(colour.R * by, 0f, 255f),
        (byte)Math.Clamp(colour.G * by, 0f, 255f),
        (byte)Math.Clamp(colour.B * by, 0f, 255f),
        colour.A);
}
