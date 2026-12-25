// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Sky;

/// <summary>Draws the rock under a chunk's rim and what hangs and floats below it.</summary>
internal sealed class RockPainter
{
    private const float DuskRed = 1.04f;
    private const float DuskGreen = 0.86f;
    private const float DuskBlue = 0.84f;

    private static readonly ColorRgba s_blossom = new(0xF4, 0x8C, 0xC0);
    private static readonly ColorRgba s_blossomLight = new(0xFF, 0xD0, 0xE4);
    private static readonly ColorRgba s_root = new(0x8A, 0x56, 0x3C);
    private static readonly ColorRgba s_rootShade = new(0x56, 0x34, 0x34);

    private static readonly ColorRgba[] s_day =
    [
        RockColors.Outline, RockColors.Light, RockColors.Mid, RockColors.Shade,
        new(0x92, 0x80, 0x8E), new(0x6C, 0x5C, 0x7C), new(0x46, 0x3A, 0x64),
        new(0xA8, 0xD8, 0x60), new(0x5E, 0xA8, 0x52), new(0x2E, 0x66, 0x56),
        new(0xFF, 0xFF, 0xFF), new(0xDC, 0xEA, 0xF8), new(0x96, 0xA8, 0xD4),
        new(0xE4, 0xD4, 0xB4), new(0xBC, 0xA8, 0x94), new(0x7C, 0x6C, 0x7C),
        new(0xC4, 0xF4, 0xFF), new(0x5C, 0xB4, 0xE8),
    ];

    private readonly ColorRgba[] _colors = new ColorRgba[RockTone.Count];

    /// <summary>Takes the hour's colour: the low sun warms the rock; night is the light map's work.</summary>
    public void Tint(float hour, float night)
    {
        float warm = SkyTones.WarmthAt(hour) * (1f - night);
        for (int i = 0; i < _colors.Length; i++)
        {
            _colors[i] = CellColors.Mix(s_day[i], CellColors.Tint(s_day[i], DuskRed, DuskGreen, DuskBlue), warm);
        }
    }

    public void Paint(ICellCanvas canvas, in SkyView view, ChunkSky sky)
    {
        ArgumentNullException.ThrowIfNull(sky);
        int left = view.CellOf(view.Bounds.X) - 2;
        int right = view.CellOf(view.Bounds.X + view.Bounds.Width) + 2;
        int top = view.CellOf(view.Bounds.Y) - 2;
        int bottom = view.CellOf(view.Bounds.Y + view.Bounds.Height) + 2;
        foreach (CellRun run in sky.Rock)
        {
            if (run.X < right && run.X + run.Width > left && run.Y < bottom && run.Y + run.Height > top)
            {
                canvas.Fill(run.X, run.Y, run.Width, run.Height, _colors[run.Tone - 1]);
            }
        }

        foreach (Hanging hanging in sky.Hangings)
        {
            if (hanging.X < left - 8 || hanging.X > right + 8 || hanging.Y > bottom || hanging.Y + hanging.Size + 4 < top)
            {
                continue;
            }

            if (hanging.Kind == HangingKind.Stone)
            {
                if (!view.Low)
                {
                    this.Stone(canvas, in view, in hanging);
                }
            }
            else
            {
                this.Strand(canvas, in view, in hanging);
            }
        }
    }

    /// <summary>Returns the art pixels a loose stone stands off its place: it rises and sinks by one.</summary>
    public static int Bob(float time, int seed) => (int)MathF.Round(MathF.Sin((time * 1.1f) + (seed * 2.3f)));

    // A pointed stone: lit on the upper left, shaded on the right, outlined all round.
    private void Stone(ICellCanvas canvas, in SkyView view, in Hanging stone)
    {
        int y = stone.Y + (view.ReduceMotion ? 0 : Bob(view.Time, stone.Seed));
        int half = Math.Max(1, stone.Size / 2);
        int rows = stone.Size + 2;
        for (int row = 0; row <= rows; row++)
        {
            int width = row < 2 ? half + row - 1 : half - ((row - 2) * half / Math.Max(1, rows - 2));
            canvas.Fill(stone.X - width - 1, y + row, (2 * width) + 3, 1, _colors[RockTone.Outline - 1]);
            if (row > 0 && row < rows)
            {
                canvas.Fill(stone.X - width, y + row, width + 1, 1, _colors[RockTone.Light - 1]);
                canvas.Fill(stone.X + 1, y + row, width, 1, _colors[(row < 2 ? RockTone.Mid : RockTone.Shade) - 1]);
            }
        }
    }

    private void Strand(ICellCanvas canvas, in SkyView view, in Hanging strand)
    {
        bool root = strand.Kind == HangingKind.Root;
        ColorRgba stem = root ? s_root : _colors[RockTone.Grass + 1 - 1];
        ColorRgba dark = root ? s_rootShade : _colors[RockTone.Grass + 2 - 1];

        // The whole strand sways, its foot furthest: two art pixels at most.
        float sway = view.ReduceMotion || view.Low || root ? 0f : MathF.Sin((view.Time * 1.5f) + strand.Seed) * 2f;
        // The stem is painted a straight stretch at a time.
        int x = strand.X;
        int from = 0;
        for (int i = 0; i < strand.Size; i++)
        {
            float down = i / (float)strand.Size;
            int next = strand.X + (int)MathF.Round((MathF.Sin((i * (root ? 0.7f : 0.36f)) + strand.Seed) * (root ? 1.4f : 1f)) + (sway * down));
            if (i > 0 && (next != x || i == (strand.Size / 2) + 1))
            {
                canvas.Fill(x, strand.Y + from, 1, i - from, from > strand.Size / 2 ? dark : stem);
                from = i;
            }

            x = next;
            if (!root && i % 4 == 2)
            {
                int side = i / 4 % 2 == 0 ? -1 : 1;
                canvas.Fill(x + (side < 0 ? -2 : 1), strand.Y + i, 2, 1, stem);
                canvas.Dot(x + side, strand.Y + i + 1, dark);
            }
        }

        canvas.Fill(x, strand.Y + from, 1, strand.Size - from, from > strand.Size / 2 ? dark : stem);
        if (strand.Kind == HangingKind.BlossomVine)
        {
            canvas.Fill(x - 1, strand.Y + strand.Size, 3, 2, s_blossom);
            canvas.Dot(x - 1, strand.Y + strand.Size, s_blossomLight);
        }
    }
}
