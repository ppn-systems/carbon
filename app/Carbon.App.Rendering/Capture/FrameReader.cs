// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Silk.NET.OpenGL;

namespace Carbon.App.Rendering.Capture;

/// <summary>Reads the frame drawn so far out of OpenGL.</summary>
public static class FrameReader
{
    /// <summary>Gets the back buffer's pixels, top row first. Call it after drawing and before the swap.</summary>
    public static FramePicture Read(GL gl, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(gl);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        byte[] rgb = new byte[checked(width * height * 3)];
        ReadColor(gl, width, height, rgb, width * 3, blueFirst: false);
        FlipRows(rgb, width * 3);
        return new FramePicture(width, height, rgb);
    }

    // RGBA and unsigned bytes are the one read-back that OpenGL 3.3 and OpenGL ES 3.0 both promise; ES has no BGR.
    internal static void ReadColor(GL gl, int width, int height, Span<byte> pixels, int stride, bool blueFirst)
    {
        byte[] rgba = new byte[checked(width * height * 4)];
        gl.PixelStore(PixelStoreParameter.PackAlignment, 1);
        gl.ReadPixels(0, 0, (uint)width, (uint)height, PixelFormat.Rgba, PixelType.UnsignedByte, rgba.AsSpan());
        DropAlpha(rgba, width, pixels, stride, blueFirst);
    }

    // Rows of three bytes a pixel, each row stride bytes after the one before.
    internal static void DropAlpha(ReadOnlySpan<byte> rgba, int width, Span<byte> pixels, int stride, bool blueFirst)
    {
        int red = blueFirst ? 2 : 0;
        for (int row = 0; row < rgba.Length / (width * 4); row++)
        {
            ReadOnlySpan<byte> from = rgba.Slice(row * width * 4, width * 4);
            Span<byte> to = pixels.Slice(row * stride, width * 3);
            for (int x = 0; x < width; x++)
            {
                to[(x * 3) + red] = from[x * 4];
                to[(x * 3) + 1] = from[(x * 4) + 1];
                to[(x * 3) + 2 - red] = from[(x * 4) + 2];
            }
        }
    }

    // OpenGL gives the bottom row first.
    internal static void FlipRows(Span<byte> pixels, int stride)
    {
        byte[] row = new byte[stride];
        for (int top = 0, bottom = pixels.Length - stride; top < bottom; top += stride, bottom -= stride)
        {
            pixels.Slice(top, stride).CopyTo(row);
            pixels.Slice(bottom, stride).CopyTo(pixels.Slice(top, stride));
            row.CopyTo(pixels.Slice(bottom, stride));
        }
    }
}
