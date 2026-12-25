// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Silk.NET.OpenGL;

namespace Carbon.Desktop.Rendering.Capture;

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
        gl.PixelStore(PixelStoreParameter.PackAlignment, 1);
        gl.ReadPixels(0, 0, (uint)width, (uint)height, PixelFormat.Rgb, PixelType.UnsignedByte, rgb.AsSpan());
        FlipRows(rgb, width * 3);
        return new FramePicture(width, height, rgb);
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
