// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Rendering.Effects.Skills;
using Carbon.Desktop.Rendering.World.Shots.Shapes;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Shots;

/// <summary>
/// Paints the end of a shot from its form, element, size and age alone, along its last way, in three steps: a hard peak, the
/// parts apart, a few cells left. An arrow or bolt splinters, venom splashes and leaves drops, an orb breaks into a ring, a
/// shard into pieces and a wave falls flat.
/// </summary>
internal static class ShotBurstPainter
{
    /// <summary>How long a burst lasts.</summary>
    public const float Seconds = 0.2f;

    private const int Steps = 3;
    private const int MaxParts = 18;

    /// <summary>Paints the burst of <paramref name="kind"/> at <paramref name="age"/> seconds.</summary>
    public static void Paint(ref PixelSurface surface, ShotKind kind, Vector2 at, Vector2 way, float age, in ShotSettings settings)
    {
        ArgumentNullException.ThrowIfNull(kind);
        if (age < 0f || age >= Seconds)
        {
            return;
        }

        int step = (int)(age / Seconds * Steps);
        float opacity = 1f;
        if (settings.ReduceMotion)
        {
            // One still picture, which fades.
            step = 1;
            opacity = 1f - (age / Seconds);
        }

        Span<BurstPart> parts = stackalloc BurstPart[MaxParts];
        BurstParts list = new(parts, way, kind.Size switch { ShotSize.Heavy => 1.5f, ShotSize.Small => 0.75f, ShotSize.Normal or _ => 1f }, settings.Low || surface.IsLow);
        ElementInks inks = ElementInks.Of(kind.Element);
        // No white peak under Reduce Flashes: the peak has the element's own colour.
        ColorRgba peak = settings.ReduceFlashes ? inks.Middle : inks.Core;
        switch (kind.Form)
        {
            case ShotForm.Arrow:
            case ShotForm.Bolt:
                Splinters(ref list, step, peak, inks, kind.Element);
                break;
            case ShotForm.Venom:
                Splash(ref list, step, peak, inks);
                break;
            case ShotForm.Orb:
                Ring(ref list, step, peak, inks);
                break;
            case ShotForm.Shard:
                Pieces(ref list, step, peak, inks);
                break;
            case ShotForm.Wave:
            default:
                Fall(ref list, step, peak, inks);
                break;
        }

        list.Flush(ref surface, at, opacity);
    }

    // A star at the head, then shafts flying on and apart, then crumbs.
    private static void Splinters(ref BurstParts list, int step, ColorRgba peak, ElementInks inks, Element element)
    {
        ColorRgba wood = element == Element.Plain ? ShotPalette.Wood : inks.Middle;
        ColorRgba steel = element == Element.Plain ? ShotPalette.Steel : inks.Core;
        if (step == 0)
        {
            list.Star(peak, 7);
            list.Flare(peak, 4);
            list.Line(-4f, 3f, -1, 1, 4, wood);
            list.Line(-4f, -3f, -1, -1, 4, wood);
        }
        else if (step == 1)
        {
            list.Line(3f, 4f, 1, 1, 6, wood);
            list.Line(4f, -4f, 1, -1, 6, wood);
            list.Line(-1f, 7f, 0, 1, 4, wood);
            list.Line(7f, 1f, 1, 0, 4, steel);
            list.Line(1f, -7f, 0, -1, 4, steel);
            list.Dot(-4f, -3f, 2, steel);
            list.Dot(0f, 0f, 2, wood);
        }
        else
        {
            list.Dot(7f, 8f, 3, wood);
            list.Dot(10f, -6f, 3, steel);
            list.Dot(0f, 10f, 3, wood);
            list.Dot(-3f, -10f, 2, wood);
            list.Dot(12f, 2f, 2, steel);
        }
    }

    // A blot, then drops thrown in a fan, then drops that lie.
    private static void Splash(ref BurstParts list, int step, ColorRgba peak, ElementInks inks)
    {
        if (step == 0)
        {
            list.Flare(inks.Middle, 6);
            list.Flare(peak, 3);
            list.Star(inks.Middle, 8);
        }
        else if (step == 1)
        {
            list.Dot(8f, 0f, 4, inks.Middle);
            list.Dot(5f, 7f, 3, inks.Middle);
            list.Dot(5f, -7f, 3, inks.Middle);
            list.Dot(-1f, 9f, 2, inks.Rim);
            list.Dot(-1f, -9f, 2, inks.Rim);
            list.Flare(inks.Rim, 3);
            list.Dot(12f, 5f, 2, inks.Core);
        }
        else
        {
            list.Flat(7f, 0f, 7, 3, inks.Middle, 3);
            list.Flat(3f, 9f, 5, 2, inks.Rim, 4);
            list.Flat(3f, -9f, 5, 2, inks.Rim, 2);
            list.Flat(0f, 0f, 4, 2, inks.Rim, 5);
            list.Flat(12f, 4f, 2, 2, inks.Middle, 2);
        }
    }

    // A full heart, then a ring, then the ring wider and broken thin.
    private static void Ring(ref BurstParts list, int step, ColorRgba peak, ElementInks inks)
    {
        if (step == 0)
        {
            list.Flare(inks.Middle, 7);
            list.Flare(peak, 4);
            list.Star(peak, 10);
            return;
        }

        float radius = step == 1 ? 8.5f : 12f;
        int count = step == 1 ? 10 : 8;
        for (int i = 0; i < count; i++)
        {
            (float sin, float cos) = MathF.SinCos(i * (MathF.Tau / count));
            list.Dot(cos * radius, sin * radius, 3, step == 1 ? (i & 1) == 0 ? inks.Middle : inks.Core : inks.Middle);
        }
    }

    // Sharp pieces: each a long sliver along its own flight.
    private static void Pieces(ref BurstParts list, int step, ColorRgba peak, ElementInks inks)
    {
        if (step == 0)
        {
            list.Flare(peak, 5);
            list.Star(peak, 11);
            list.Star(inks.Middle, 6);
        }
        else if (step == 1)
        {
            list.Line(5f, 4f, 1, 1, 7, inks.Middle);
            list.Line(5f, -4f, 1, -1, 7, inks.Core);
            list.Line(8f, 0f, 1, 0, 5, inks.Middle);
            list.Line(-2f, 6f, 0, 1, 5, inks.Rim);
            list.Line(-2f, -6f, 0, -1, 5, inks.Middle);
            list.Flare(inks.Core, 2);
        }
        else
        {
            list.Dot(13f, 10f, 3, inks.Middle);
            list.Dot(13f, -10f, 3, inks.Core);
            list.Dot(0f, 12f, 3, inks.Middle);
            list.Dot(0f, -12f, 3, inks.Rim);
            list.Dot(15f, 0f, 2, inks.Middle);
        }
    }

    // The wave rears, breaks over and lies flat, wider every step. It falls down the screen whichever way it flew.
    private static void Fall(ref BurstParts list, int step, ColorRgba peak, ElementInks inks)
    {
        if (step == 0)
        {
            list.Flat(2f, 0f, 5, 13, inks.Middle, -2);
            list.Flat(2f, 0f, 9, 5, inks.Middle, -6);
            list.Flat(3f, 0f, 3, 9, peak, -3);
            list.Flat(-3f, -6f, 3, 3, inks.Core, -3);
            list.Flat(-3f, 6f, 3, 3, inks.Core, -3);
        }
        else if (step == 1)
        {
            list.Flat(3f, 0f, 19, 4, inks.Middle, 3);
            list.Flat(3f, 0f, 13, 2, inks.Core, 1);
            list.Flat(0f, 12f, 3, 3, inks.Middle, 0);
            list.Flat(0f, -12f, 3, 3, inks.Middle, 0);
            list.Flat(6f, 4f, 2, 2, peak, -5);
            list.Flat(6f, -4f, 2, 2, peak, -4);
        }
        else
        {
            list.Flat(4f, 0f, 15, 2, inks.Middle, 6);
            list.Flat(4f, 12f, 7, 2, inks.Rim, 5);
            list.Flat(4f, -12f, 7, 2, inks.Rim, 5);
            list.Flat(2f, 6f, 3, 2, inks.Middle, 8);
        }
    }
}
