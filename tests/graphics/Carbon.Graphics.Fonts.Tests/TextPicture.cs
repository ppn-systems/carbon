// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Numerics;
using System.Security.Cryptography;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Testing;
using Silk.NET.OpenGL;

namespace Carbon.Graphics.Fonts.Tests;

/// <summary>
/// What a sprite batch would put on the screen, worked out on the CPU: every queued quad sampled from the captured atlas
/// with linear filtering and laid over the ones before it. Text is drawn in layout units and shown
/// <c>pixelsPerUnit</c> screen pixels to the unit.
/// </summary>
internal sealed class TextPicture
{
    private const int VertexBytes = 20;

    // Premultiplied red, green, blue and coverage of each pixel.
    private readonly float[] _pixels;

    private TextPicture(int width, int height)
    {
        this.Width = width;
        this.Height = height;
        _pixels = new float[width * height * 4];
    }

    public int Width { get; }

    public int Height { get; }

    /// <summary>Draws what <paramref name="draw"/> queues into a picture of the given size in screen pixels.</summary>
    public static TextPicture Of(
        GraphicsDevice device,
        ReadOnlyMemory<byte> atlas,
        uint atlasWidth,
        uint atlasHeight,
        float pixelsPerUnit,
        int width,
        int height,
        Action<SpriteBatch> draw)
    {
        TextPicture picture = new(width, height);
        using SpriteBatch batch = new(device);
        foreach (HeadlessGl.BufferUpload upload in HeadlessGl.CaptureDraws(() =>
        {
            batch.Begin();
            draw(batch);
            batch.End();
        }).OfType<HeadlessGl.BufferUpload>().Where(static upload => upload.Target == (uint)BufferTargetARB.ArrayBuffer))
        {
            for (int at = 0; at < upload.Bytes.Length; at += VertexBytes * 4)
            {
                picture.Lay(upload.Bytes.AsSpan(at, VertexBytes * 4), atlas.Span, (int)atlasWidth, (int)atlasHeight, pixelsPerUnit);
            }
        }

        return picture;
    }

    /// <summary>The coverage of a pixel, 0 to 255; nothing outside the picture.</summary>
    public int Alpha(int x, int y) => this.Channel(x, y, 3);

    /// <summary>Premultiplied channel <paramref name="channel"/> (red, green, blue, coverage) of a pixel.</summary>
    public int Channel(int x, int y, int channel) =>
        x < 0 || y < 0 || x >= this.Width || y >= this.Height ? 0 : (int)MathF.Round(_pixels[(((y * this.Width) + x) * 4) + channel]);

    /// <summary>The largest difference of any channel of any pixel from <paramref name="other"/>.</summary>
    public int LargestDifference(TextPicture other)
    {
        int largest = 0;
        for (int i = 0; i < _pixels.Length; i++)
        {
            largest = Math.Max(largest, Math.Abs((int)MathF.Round(_pixels[i]) - (int)MathF.Round(other._pixels[i])));
        }

        return largest;
    }

    public static string Digest(params TextPicture[] pictures)
    {
        byte[] bytes = [.. pictures.SelectMany(static picture => picture._pixels.Select(static value => (byte)MathF.Round(value)))];
        return Convert.ToHexStringLower(SHA256.HashData(bytes))[..16];
    }

    private void Lay(ReadOnlySpan<byte> quad, ReadOnlySpan<byte> atlas, int atlasWidth, int atlasHeight, float pixelsPerUnit)
    {
        // The corners come top left, top right, bottom right, bottom left.
        (Vector2 from, Vector2 fromUv) = Corner(quad, 0);
        (Vector2 to, Vector2 toUv) = Corner(quad, 2);
        ReadOnlySpan<byte> color = quad.Slice(8, 4);
        from *= pixelsPerUnit;
        to *= pixelsPerUnit;

        for (int y = Math.Max(0, (int)MathF.Ceiling(from.Y - 0.5f)); y < Math.Min(this.Height, to.Y - 0.5f); y++)
        {
            float v = fromUv.Y + ((y + 0.5f - from.Y) / (to.Y - from.Y) * (toUv.Y - fromUv.Y));
            for (int x = Math.Max(0, (int)MathF.Ceiling(from.X - 0.5f)); x < Math.Min(this.Width, to.X - 0.5f); x++)
            {
                float u = fromUv.X + ((x + 0.5f - from.X) / (to.X - from.X) * (toUv.X - fromUv.X));
                float alpha = Sample(atlas, atlasWidth, atlasHeight, (u * atlasWidth) - 0.5f, (v * atlasHeight) - 0.5f) / 255f * (color[3] / 255f);
                int target = ((y * this.Width) + x) * 4;
                for (int c = 0; c < 4; c++)
                {
                    float source = c == 3 ? 255f : color[c];
                    _pixels[target + c] = (source * alpha) + (_pixels[target + c] * (1f - alpha));
                }
            }
        }
    }

    private static (Vector2 Position, Vector2 Uv) Corner(ReadOnlySpan<byte> quad, int corner)
    {
        ReadOnlySpan<byte> vertex = quad[(corner * VertexBytes)..];
        return (
            new Vector2(BitConverter.ToSingle(vertex), BitConverter.ToSingle(vertex[4..])),
            new Vector2(BitConverter.ToSingle(vertex[12..]), BitConverter.ToSingle(vertex[16..])));
    }

    private static float Sample(ReadOnlySpan<byte> atlas, int width, int height, float x, float y)
    {
        int left = (int)MathF.Floor(x);
        int top = (int)MathF.Floor(y);
        float tx = x - left;
        float ty = y - top;
        int x0 = Math.Clamp(left, 0, width - 1);
        int x1 = Math.Clamp(left + 1, 0, width - 1);
        int y0 = Math.Clamp(top, 0, height - 1);
        int y1 = Math.Clamp(top + 1, 0, height - 1);
        float upper = float.Lerp(atlas[(y0 * width) + x0], atlas[(y0 * width) + x1], tx);
        float lower = float.Lerp(atlas[(y1 * width) + x0], atlas[(y1 * width) + x1], tx);
        return float.Lerp(upper, lower, ty);
    }
}
