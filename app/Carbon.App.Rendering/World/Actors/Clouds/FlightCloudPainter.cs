// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Rendering.Cells;
using Carbon.App.Rendering.Common;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Simulation.ECS.Components;

namespace Carbon.App.Rendering.World.Actors.Clouds;

/// <summary>
/// Draws the cloud of a flyer in the art pixels of the figures: overlapping puffs of four values with curled ends, lit from
/// the upper left, in two passes so that the figure stands in it. The part behind is drawn before the figure, and the lip
/// over its soles after it. It is shaped in cells of <see cref="FlightCloudLook.CellSize"/>, so that it is as large on
/// every preset.
/// </summary>
internal sealed class FlightCloudPainter
{
    // How far the shape reaches in cells: to either side, above the soles and below them.
    private const int HalfWidth = 36;
    private const int Above = 20;
    private const int Below = 22;

    // The art pixels a cell may take, and so the largest mask there is.
    private const float LeastScale = 0.75f;
    private const float MostScale = 3f;

    private const int MostCells = 2 * (int)(HalfWidth * MostScale) * (int)((Above + Below) * MostScale);

    // What a cell of the mask holds: none, or one of the four values, later puffs over earlier ones.
    private const byte Empty = 0;
    private const byte Deep = 1;
    private const byte Shade = 2;
    private const byte Body = 3;
    private const byte Lit = 4;

    // Centre and half widths of each puff in cells from the point under the soles, painted in this order. Three shapes, so
    // that two flyers side by side do not look stamped.
    private static readonly (float X, float Y, float Rx, float Ry)[][] s_shapes =
    [
        [
            (-5.4f, -1.9f, 4.2f, 4.2f), (5.6f, -1.1f, 3.8f, 3.6f), (-9.6f, 1.0f, 3.6f, 3.0f), (9.4f, 1.4f, 3.0f, 2.6f),
            (0.8f, -0.2f, 4.4f, 3.4f), (-4.4f, 2.0f, 4.0f, 3.0f), (5.0f, 2.2f, 3.8f, 2.8f), (0.0f, 2.8f, 4.0f, 3.0f),
        ],
        [
            (5.8f, -2.1f, 4.4f, 4.3f), (-4.8f, -0.9f, 3.6f, 3.4f), (9.8f, 1.2f, 3.4f, 2.9f), (-8.8f, 1.5f, 3.2f, 2.6f),
            (-0.6f, 0.0f, 4.8f, 3.4f), (4.4f, 2.1f, 4.2f, 3.0f), (-5.0f, 2.3f, 3.6f, 2.8f), (0.4f, 2.9f, 3.8f, 3.0f),
        ],
        [
            (-7.2f, -0.6f, 3.8f, 3.6f), (7.4f, -0.8f, 3.9f, 3.7f), (0.2f, -1.4f, 4.4f, 4.2f), (-10.4f, 1.8f, 2.8f, 2.4f),
            (10.6f, 1.7f, 2.8f, 2.4f), (-3.6f, 2.0f, 4.0f, 3.0f), (3.8f, 2.1f, 4.0f, 3.0f), (0.0f, 3.0f, 3.6f, 2.8f),
        ],
    ];

    // Fewer and smaller on Low.
    private static readonly (float X, float Y, float Rx, float Ry)[] s_plain =
    [
        (-4.2f, -0.8f, 3.8f, 3.6f),
        (4.4f, -0.4f, 3.6f, 3.2f),
        (-6.4f, 1.4f, 2.8f, 2.4f),
        (6.8f, 1.5f, 2.8f, 2.4f),
        (0.2f, 1.2f, 7.2f, 2.8f),
    ];

    // The largest mask, kept so that the two passes of one cloud share what the first one painted.
    private readonly byte[] _mask = new byte[MostCells];
    private (ulong Key, float Time, float Scale)? _painted;
    private GeometryBatch? _batch;
    private GeometryCellCanvas? _canvas;

    /// <summary>Draws the mist, the wisps and what of the cloud lies behind the figure.</summary>
    public void DrawBehind(GeometryBatch batch, in CloudScene scene)
    {
        _painted = null;
        if (!scene.Shows)
        {
            return;
        }

        bool lively = !scene.Still && !scene.Plain;
        if (lively && scene.Attached)
        {
            this.DrawRing(batch, in scene);
        }

        this.DrawWisps(batch, in scene);
        if (scene.Still || scene.Attached || scene.Age < FlightCloudLook.FlattenSeconds)
        {
            this.Draw(batch, in scene, front: false);
        }

        if (lively && scene.Attached && scene.Age < FlightCloudLook.SpiralSeconds)
        {
            this.DrawSpiral(batch, in scene);
        }

        if (lively && scene.Attached)
        {
            this.DrawGust(batch, in scene);
        }

        if (lively && !scene.Attached)
        {
            this.DrawBurst(batch, in scene);
        }
    }

    /// <summary>Draws the lip over the soles; a cloud that comes apart has none.</summary>
    public void DrawFront(GeometryBatch batch, in CloudScene scene)
    {
        if (scene.Shows && scene.Attached)
        {
            this.Draw(batch, in scene, front: true);
        }
    }

    // The soles sink one or two cells: the lip is not a straight edge across them. In art pixels.
    private static int LipRow(int column, float scale)
    {
        int cell = (int)MathF.Floor((column + 0.5f) / scale);
        return (int)MathF.Round((((cell + 63) % 6) is 0 or 1 or 2 ? -2 : -1) * scale);
    }

    private static float Ease(float t) => t * t * (3f - (2f * t));

    // How large the cloud is as it takes off: a little too large, and then it settles.
    private static float Swell(in CloudScene scene)
    {
        float since = scene.Age - FlightCloudLook.SwellAfterSeconds;
        return scene.Still || scene.Plain || !scene.Attached || since < 0f
            ? 1f
            : 1f + (FlightCloudLook.SwellShare * MathF.Sin(MathF.Tau * since / FlightCloudLook.SwellSeconds)
                * MathF.Exp(-since * FlightCloudLook.SwellDecay));
    }

    // Paints every puff into the mask; apart and small while the cloud gathers, flat as it lands.
    private static void Mask(in CloudScene scene, in Grid grid)
    {
        (float X, float Y, float Rx, float Ry)[] lumps = scene.Plain ? s_plain : s_shapes[(int)(scene.Key % (ulong)s_shapes.Length)];
        float whole = scene.Still || !scene.Attached ? 1f : Ease(scene.Presence);
        float apart = (1f - whole) * 1.3f;
        float size = (0.3f + (0.7f * whole)) * Swell(in scene);
        float flatten = scene.Still || scene.Attached ? 0f : Math.Clamp(scene.Age / FlightCloudLook.FlattenSeconds, 0f, 1f);

        // Scraps are long and low, as wisps are; they round out as they meet.
        float flat = (0.5f + (0.5f * whole)) * (1f - (0.55f * flatten));
        float wide = 1f + (0.35f * flatten);

        float speed = scene.Stretch.Length();
        Vector2 way = speed > 0.01f ? scene.Stretch / speed : Vector2.Zero;
        bool formed = whole > 0.5f && !scene.Plain && flatten <= 0f;
        if (formed && speed > 0.2f)
        {
            Streams(in scene, in grid, way, speed);
        }

        for (int i = 0; i < lumps.Length; i++)
        {
            (float x, float y, float rx, float ry) = lumps[i];

            // One puff after another swells and sinks.
            float breath = scene.Still
                ? 0f
                : MathF.Sin((scene.Breath * MathF.Tau / FlightCloudLook.BreathSeconds) - (i * 1.7f)) * FlightCloudLook.BreathCells;

            // The end that leads rounds up in a fast flight.
            float front = MathF.Max(0f, -(way.X * x / 10f)) * MathF.Min(speed, 1f);
            float cx = (x * (1f + apart) * wide) + (scene.Stretch.X * FlightCloudLook.StretchShare * (way.X * x > 0f ? 1f : 0.2f));
            float cy = y + (apart * (y - 1f)) + (scene.Stretch.Y * (0.4f + (MathF.Abs(x) / 10f))) + (scene.Bank * x)
                - (front * 0.8f) - (breath * 0.5f) + (flatten * 2f);
            // And they roll slowly over each other, each on a small round of its own.
            if (!scene.Still)
            {
                float roll = (scene.Breath * MathF.Tau / FlightCloudLook.RollSeconds * (i % 2 == 0 ? 1f : -1f)) + (i * 2.3f);
                cx += MathF.Cos(roll) * FlightCloudLook.RollCells;
                cy += MathF.Sin(roll) * FlightCloudLook.RollCells * 0.6f;
            }

            Puff(in grid, cx, cy, (rx + (breath * 0.5f) + front) * size * wide, (ry + breath + front) * size * flat);
        }

        if (formed)
        {
            Curl(in scene, in grid, -11.5f, 1f);
            Curl(in scene, in grid, 11.5f, -1f);
        }
    }

    // Two or three streams curl away behind a flight, longer the faster it goes.
    private static void Streams(in CloudScene scene, in Grid grid, Vector2 way, float speed)
    {
        Vector2 across = new(-way.Y, way.X);
        int streams = speed > 0.75f ? 3 : 2;

        // Up and down the screen the world is foreshortened and the tail stays shorter, or it would hang like a drop.
        float length = 0.35f + (0.65f * MathF.Abs(way.X));
        for (int stream = 0; stream < streams; stream++)
        {
            float side = streams == 3 ? stream - 1f : (stream * 2f) - 1f;
            int puffs = Math.Min(10, (int)MathF.Round(FlightCloudLook.StreamPuffs * speed * length * (side == 0f ? 1.25f : 1f)));
            for (int k = puffs; k >= 1; k--)
            {
                float along = FlightCloudLook.StreamFrom + (k * FlightCloudLook.StreamStep * MathF.Max(1f, speed));
                float wave = MathF.Sin((k * 0.9f) - (scene.Breath * FlightCloudLook.StreamRadiansPerSecond) + (stream * 2f))
                    * FlightCloudLook.StreamWave * (k / 7f);
                float aside = (side * FlightCloudLook.StreamSpread * (1f + (k * 0.08f))) + wave;
                float radius = 2.5f - (1.7f * k / puffs);
                Thin(
                    in grid, (way.X * along) + (across.X * aside), 1.8f + (way.Y * along * 0.6f) + (across.Y * aside * 0.6f),
                    radius * 1.25f, radius);
            }
        }
    }

    // A curled end: a round tip with a spiral of shade wound into it, turning slowly.
    private static void Curl(in CloudScene scene, in Grid grid, float x, float turning)
    {
        float turn = scene.Still ? 0f : scene.Breath * MathF.Tau / FlightCloudLook.CurlSeconds * turning;
        float y = 0.6f + (scene.Bank * x);
        float reach = FlightCloudLook.CurlRadius;
        Disc(in grid, x, y, reach, reach * 0.9f, Deep);
        Disc(in grid, x - 0.3f, y - 0.6f, reach - 0.4f, (reach * 0.9f) - 0.6f, Body);
        Disc(in grid, x - 0.9f, y - 1.3f, reach * 0.5f, reach * 0.35f, Lit);
        for (int k = 0; k < 14; k++)
        {
            float angle = turn + (k * 0.5f * turning);
            float radius = reach * 0.72f * (1f - (k / 15f));
            Disc(in grid, x + (MathF.Cos(angle) * radius), y + (MathF.Sin(angle) * radius * 0.85f), 0.7f, 0.7f, Shade);
        }
    }

    // A puff of a stream is thin air: mostly light, so that the streams read apart and not as one dark bag.
    private static void Thin(in Grid grid, float cx, float cy, float rx, float ry)
    {
        Disc(in grid, cx, cy, rx, ry, Deep);
        Disc(in grid, cx, cy - 0.5f, rx, ry - 0.2f, Body);
        Disc(in grid, cx - 0.4f, cy - 1f, rx * 0.65f, ry * 0.6f, Lit);
    }

    // One puff of four values: deep shade under it, the shade, the body above that, and the light to its upper left.
    private static void Puff(in Grid grid, float cx, float cy, float rx, float ry)
    {
        Disc(in grid, cx, cy, rx, ry, Deep);
        Disc(in grid, cx - 0.4f, cy - 0.9f, rx - 0.5f, ry - 0.6f, Shade);
        Disc(in grid, cx - 1f, cy - 1.7f, rx - 1.2f, ry - 1.3f, Body);
        Disc(in grid, cx - (rx * 0.32f) - 0.3f, cy - (ry * 0.36f) - 1f, rx * 0.44f, ry * 0.36f, Lit);
    }

    // A disc of the deepest value adds to the shape; the upper values only recolour what is covered.
    private static void Disc(in Grid grid, float cx, float cy, float rx, float ry, byte value)
    {
        if (rx < 0.5f || ry < 0.5f)
        {
            return;
        }

        bool adds = value == Deep;
        (cx, cy, rx, ry) = (cx * grid.Scale, cy * grid.Scale, rx * grid.Scale, ry * grid.Scale);
        int first = Math.Max(-grid.Top, (int)MathF.Floor(cy - ry));
        int last = Math.Min(grid.Bottom - 1, (int)MathF.Ceiling(cy + ry));
        for (int row = first; row <= last; row++)
        {
            float dy = (row + 0.5f - cy) / ry;
            for (int column = Math.Max(-grid.Left, (int)MathF.Floor(cx - rx)); column <= Math.Min(grid.Left - 1, (int)MathF.Ceiling(cx + rx)); column++)
            {
                float dx = (column + 0.5f - cx) / rx;
                if ((dx * dx) + (dy * dy) <= 1f && (adds || grid.At(column, row) != Empty))
                {
                    grid.Set(column, row, value);
                }
            }
        }
    }

    // The line where the cloud meets the air, a bright rim inside it toward the upper left, the light of the crest the
    // soles stand in, and else what the puffs painted. A cloud still in scraps has no line: lined, they read as bubbles.
    private static ColorRgba ToneOf(in Grid mask, in CloudShades shades, int column, int row, bool crest, bool scraps)
    {
        bool under = mask.At(column, row + 1) == Empty;
        if (scraps)
        {
            // Their blue underside from the first moment, or they are lost on snow.
            return under ? shades.Rim
                : mask.At(column, row + (int)MathF.Ceiling(2f * mask.Scale)) == Empty ? shades.Deep
                : mask.At(column - 1, row) == Empty || mask.At(column + 1, row) == Empty ? shades.Shade
                : shades.Body;
        }

        bool left = mask.At(column - 1, row) == Empty;
        bool above = mask.At(column, row - 1) == Empty;
        if (under || mask.At(column + 1, row) == Empty)
        {
            return shades.Rim;
        }

        if (left || above)
        {
            return row < 2f * mask.Scale && column < 5f * mask.Scale ? shades.Deep : shades.Rim;
        }

        // The side of the light is brighter than anything else.
        bool glint = row < 4f * mask.Scale && column < 7f * mask.Scale
            && (mask.At(column - 2, row) == Empty || mask.At(column, row - 2) == Empty);
        return glint ? shades.Glint
            : crest ? shades.Lit
            : mask.At(column, row) switch
            {
                Deep => shades.Deep,
                Shade => shades.Shade,
                Lit => shades.Lit,
                _ => shades.Body,
            };
    }

    private void Draw(GeometryBatch batch, in CloudScene scene, bool front)
    {
        float scale = Math.Clamp(FlightCloudLook.CellSize / WildPixels.Of(batch), LeastScale, MostScale);
        int half = (int)MathF.Ceiling(HalfWidth * scale);
        int top = (int)MathF.Ceiling(Above * scale);
        int bottom = (int)MathF.Ceiling(Below * scale);
        Grid mask = new(_mask.AsSpan(0, 2 * half * (top + bottom)), half, top, bottom, scale);

        // The lip comes right after the part behind of the same cloud, and takes its mask.
        if (!front || _painted != (scene.Key, scene.Time, scale))
        {
            _mask.AsSpan().Clear();
            Mask(in scene, in mask);
        }

        _painted = front ? null : (scene.Key, scene.Time, scale);
        CloudShades shades = FlightCloudLook.Shades(scene.Light);
        GeometryCellCanvas canvas = this.CanvasOn(batch, scene.Soles, WildPixels.Of(batch));
        canvas.Opacity = Math.Clamp(scene.Presence * (scene.Still ? 1f : 1.7f), 0f, 1f);
        bool scraps = !scene.Still && scene.Attached && scene.Presence < FlightCloudLook.ScrapsBelow;
        for (int row = -top; row < bottom; row++)
        {
            int from = -half;
            ColorRgba run = default;
            for (int column = -half; column <= half; column++)
            {
                ColorRgba tone = mask.At(column, row) != Empty && (!scene.Attached || (row >= LipRow(column, scale)) == front)
                    ? ToneOf(in mask, in shades, column, row, scene.Attached && row == LipRow(column, scale), scraps)
                    : default;
                if (tone != run)
                {
                    if (run.A > 0)
                    {
                        canvas.Span(from, column, row, run);
                    }

                    (from, run) = (column, tone);
                }
            }
        }
    }

    // A soft ring of mist runs out over the ground under a take-off.
    private void DrawRing(GeometryBatch batch, in CloudScene scene)
    {
        float u = scene.Age / FlightCloudLook.RingSeconds;
        if (u is < 0f or >= 1f)
        {
            return;
        }

        CloudShades shades = FlightCloudLook.Shades(scene.Light);
        Vector2 ground = scene.Soles + new Vector2(0f, CreativeColliders.FlightVisualHeight - scene.Dip);
        float radius = float.Lerp(FlightCloudLook.RingFrom, FlightCloudLook.RingTo, 1f - ((1f - u) * (1f - u)));
        for (int i = 0; i < FlightCloudLook.RingPuffs; i++)
        {
            float angle = MathF.Tau * i / FlightCloudLook.RingPuffs;
            GeometryCellCanvas canvas = this.Small(batch, ground + new Vector2(MathF.Cos(angle) * radius, MathF.Sin(angle) * radius * FlightCloudLook.RingFlat));
            canvas.Opacity = (1f - u) * FlightCloudLook.RingStrength;
            canvas.Span(-1, 2, 0, shades.Lit);
            canvas.Span(-2, 3, 1, shades.Deep);
        }
    }

    // Wisps circle in toward the feet as the cloud gathers.
    private void DrawSpiral(GeometryBatch batch, in CloudScene scene)
    {
        float u = Math.Clamp(scene.Age / FlightCloudLook.SpiralSeconds, 0f, 1f);
        CloudShades shades = FlightCloudLook.Shades(scene.Light);
        for (int i = 0; i < FlightCloudLook.SpiralArms; i++)
        {
            for (int tail = 0; tail < FlightCloudLook.SpiralDabs; tail++)
            {
                float angle = (MathF.Tau * i / FlightCloudLook.SpiralArms) + ((u - (tail * FlightCloudLook.SpiralLag)) * FlightCloudLook.SpiralTurn);
                float radius = (1f - u + (tail * FlightCloudLook.SpiralLag)) * FlightCloudLook.SpiralRadius;
                Vector2 at = scene.Soles + new Vector2(MathF.Cos(angle) * radius, (MathF.Sin(angle) * radius * FlightCloudLook.SpiralFlat) + FlightCloudLook.SpiralBelowFeet);
                GeometryCellCanvas canvas = this.Small(batch, at);
                canvas.Opacity = (0.35f + (0.65f * u)) * (1f - (tail * 0.3f));
                Dab(canvas, in shades, tail == 0 ? 2 : 1);
            }
        }
    }

    // A landing bursts the cloud into puffs that roll away and fade.
    private void DrawBurst(GeometryBatch batch, in CloudScene scene)
    {
        float u = Math.Clamp((scene.Age - (FlightCloudLook.FlattenSeconds * FlightCloudLook.BurstAfter)) / (FlightCloudLook.PartSeconds * FlightCloudLook.BurstShare), 0f, 1f);
        if (scene.Age < FlightCloudLook.FlattenSeconds * FlightCloudLook.BurstAfter)
        {
            return;
        }

        CloudShades shades = FlightCloudLook.Shades(scene.Light);
        float roll = 1f - ((1f - u) * (1f - u));
        for (int i = 0; i < FlightCloudLook.BurstPuffs; i++)
        {
            float angle = (MathF.Tau * i / FlightCloudLook.BurstPuffs) + FlightCloudLook.BurstTurn;
            float radius = float.Lerp(FlightCloudLook.BurstFrom, FlightCloudLook.BurstTo, roll);
            float hop = MathF.Abs(MathF.Sin((u * MathF.PI * 2f) + i)) * FlightCloudLook.BurstHop * (1f - u);
            Vector2 at = scene.Soles + new Vector2(MathF.Cos(angle) * radius, (MathF.Sin(angle) * radius * FlightCloudLook.BurstFlat) + FlightCloudLook.BurstBelowFeet - hop);
            GeometryCellCanvas canvas = this.Small(batch, at);
            canvas.Opacity = 1f - (u * u);
            Dab(canvas, in shades, u < 0.35f ? 3 : u < 0.7f ? 2 : 1);
        }
    }

    // A sharp turn or a stop throws a puff on ahead, which spreads and fades.
    private void DrawGust(GeometryBatch batch, in CloudScene scene)
    {
        float u = scene.GustAge / FlightCloudLook.GustSeconds;
        if (u is < 0f or >= 1f)
        {
            return;
        }

        CloudShades shades = FlightCloudLook.Shades(scene.Light);
        float far = float.Lerp(FlightCloudLook.GustFrom, FlightCloudLook.GustTo, 1f - ((1f - u) * (1f - u)));
        float toward = MathF.Atan2(scene.GustWay.Y, scene.GustWay.X);
        for (int i = -1; i <= 1; i++)
        {
            float angle = toward + (i * FlightCloudLook.GustFan);
            Vector2 at = scene.Soles + new Vector2(MathF.Cos(angle) * far, (MathF.Sin(angle) * far * FlightCloudLook.GustFlat) + FlightCloudLook.GustBelowFeet);
            GeometryCellCanvas canvas = this.Small(batch, at);
            canvas.Opacity = 1f - (u * u);
            Dab(canvas, in shades, i == 0 && u < 0.5f ? 3 : u < 0.75f ? 2 : 1);
        }
    }

    private void DrawWisps(GeometryBatch batch, in CloudScene scene)
    {
        WispTrail trail = scene.Wisps;
        CloudShades shades = FlightCloudLook.Shades(scene.Light);
        for (int i = 0; i < trail.Count; i++)
        {
            Wisp wisp = trail[i];
            float age = (scene.Time - wisp.Born) / FlightCloudLook.WispSeconds;
            if (age is < 0f or >= 1f)
            {
                continue;
            }

            GeometryCellCanvas canvas = this.Small(batch, wisp.At);
            canvas.Opacity = (1f - age) * 0.9f * scene.Presence;
            Dab(canvas, in shades, age < 0.35f ? 3 : age < 0.65f ? 2 : 1);
        }
    }

    // A little cloud of three sizes.
    private static void Dab(GeometryCellCanvas canvas, in CloudShades shades, int size)
    {
        switch (size)
        {
            case 3:
                canvas.Span(-1, 2, -2, shades.Lit);
                canvas.Span(-3, 3, -1, shades.Lit);
                canvas.Span(-4, 4, 0, shades.Body);
                canvas.Span(-3, 3, 1, shades.Deep);
                canvas.Span(-2, 2, 2, shades.Rim);
                break;
            case 2:
                canvas.Span(-1, 1, -1, shades.Lit);
                canvas.Span(-2, 3, 0, shades.Body);
                canvas.Span(-1, 2, 1, shades.Deep);
                canvas.Span(-1, 1, 2, shades.Rim);
                break;
            default:
                canvas.Span(-1, 1, 0, shades.Lit);
                canvas.Span(-1, 1, 1, shades.Deep);
                break;
        }
    }

    // The canvas of a little puff, its cells whole art pixels.
    private GeometryCellCanvas Small(GeometryBatch batch, Vector2 at) =>
        this.CanvasOn(batch, at, WildPixels.Length(FlightCloudLook.CellSize, WildPixels.Of(batch)));

    // The canvas with cells of the side given, its cell (0, 0) at the art pixel nearest the point.
    private GeometryCellCanvas CanvasOn(GeometryBatch batch, Vector2 at, float side)
    {
        if (!ReferenceEquals(_batch, batch))
        {
            (_batch, _canvas) = (batch, new GeometryCellCanvas(batch));
        }

        GeometryCellCanvas canvas = _canvas!;
        canvas.CellSize = side;
        canvas.Origin = WildPixels.Snap(at, WildPixels.Of(batch));
        return canvas;
    }

    // The mask of one cloud in art pixels, (0, 0) under the soles.
    private readonly ref struct Grid(Span<byte> cells, int left, int top, int bottom, float scale)
    {
        private readonly Span<byte> _cells = cells;

        public int Left { get; } = left;

        public int Top { get; } = top;

        public int Bottom { get; } = bottom;

        // Art pixels to a cell.
        public float Scale { get; } = scale;

        public byte At(int column, int row) =>
            column >= -this.Left && column < this.Left && row >= -this.Top && row < this.Bottom
                ? _cells[((row + this.Top) * 2 * this.Left) + column + this.Left]
                : Empty;

        public void Set(int column, int row, byte value) => _cells[((row + this.Top) * 2 * this.Left) + column + this.Left] = value;
    }
}
