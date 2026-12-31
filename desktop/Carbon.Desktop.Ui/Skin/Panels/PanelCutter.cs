// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Graphics.Assets.Decoders;

namespace Carbon.Desktop.Ui.Skin.Panels;

/// <summary>
/// Cuts a panel picture into body and frame. A picture of at least <c>96x96</c> pixels keeps every second one. The body is
/// the opaque area reached from the centre, and the clear pixels enclosed by the art, so a moat inside the border stays
/// filled; it comes out white, to take any tint. Everything else that shows is the frame.
/// </summary>
internal static class PanelCutter
{
    private const int HalvedFrom = 96;
    private const byte Solid = 128;

    public static PanelImage Cut(DecodedImage picture)
    {
        int factor = picture.Width >= HalvedFrom && picture.Height >= HalvedFrom ? 2 : 1;
        int width = picture.Width / factor;
        int height = picture.Height / factor;
        byte[] pixels = Sample(picture, factor, width, height);
        bool[] centre = CentreArea(pixels, width, height);
        (int[] rowMin, int[] rowMax) = Spans(pixels, lines: height, length: width, lineStep: width, step: 1);
        (int[] colMin, int[] colMax) = Spans(pixels, lines: width, length: height, lineStep: 1, step: width);

        byte[] body = new byte[pixels.Length];
        byte[] frame = new byte[pixels.Length];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int p = (y * width) + x;
                int o = p * 4;
                byte alpha = pixels[o + 3];
                bool enclosed = x > rowMin[y] && x < rowMax[y] && y > colMin[x] && y < colMax[x];
                if (centre[p] || (alpha == 0 && enclosed))
                {
                    body.AsSpan(o, 4).Fill(255);
                }
                else if (alpha > 0)
                {
                    pixels.AsSpan(o, 4).CopyTo(frame.AsSpan(o, 4));
                }
            }
        }

        return new PanelImage(width, height, body, frame);
    }

    private static byte[] Sample(DecodedImage picture, int factor, int width, int height)
    {
        ReadOnlySpan<byte> raw = picture.Pixels;
        byte[] pixels = new byte[width * height * 4];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int source = ((y * factor * picture.Width) + (x * factor)) * 4;
                raw.Slice(source, 4).CopyTo(pixels.AsSpan(((y * width) + x) * 4, 4));
            }
        }

        return pixels;
    }

    // Flood fill from the centre over the solid pixels.
    private static bool[] CentreArea(byte[] pixels, int width, int height)
    {
        bool[] area = new bool[width * height];
        Queue<int> open = new();
        Reach(width / 2, height / 2);
        while (open.TryDequeue(out int at))
        {
            int x = at % width;
            int y = at / width;
            Reach(x - 1, y);
            Reach(x + 1, y);
            Reach(x, y - 1);
            Reach(x, y + 1);
        }

        return area;

        void Reach(int x, int y)
        {
            if ((uint)x >= (uint)width || (uint)y >= (uint)height)
            {
                return;
            }

            int at = (y * width) + x;
            if (!area[at] && pixels[(at * 4) + 3] > Solid)
            {
                area[at] = true;
                open.Enqueue(at);
            }
        }
    }

    // The first and last solid pixel of every row, or of every column, by how far apart lines and their pixels lie.
    private static (int[] Min, int[] Max) Spans(byte[] pixels, int lines, int length, int lineStep, int step)
    {
        int[] min = new int[lines];
        int[] max = new int[lines];
        for (int line = 0; line < lines; line++)
        {
            min[line] = int.MaxValue;
            max[line] = -1;
            for (int i = 0; i < length; i++)
            {
                if (pixels[(((line * lineStep) + (i * step)) * 4) + 3] > Solid)
                {
                    min[line] = Math.Min(min[line], i);
                    max[line] = i;
                }
            }
        }

        return (min, max);
    }
}
