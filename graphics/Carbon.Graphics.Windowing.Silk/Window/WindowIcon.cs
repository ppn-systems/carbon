// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Silk.NET.Core;
using Silk.NET.Windowing;

namespace Carbon.Graphics.Windowing.Silk.Window;

/// <summary>
/// The picture of the window's icon: the one of the Windows executable where there is one, else the given RGBA8 picture
/// in its own size and three small ones.
/// </summary>
internal sealed class WindowIcon
{
    private readonly byte[]? _rgba;
    private readonly int _width;
    private readonly int _height;

    public WindowIcon(byte[]? rgba, int width, int height)
    {
        _rgba = rgba;
        _width = width;
        _height = height;
    }

    /// <summary>Sets the icon of a window that has its native window.</summary>
    public void Apply(IWindow window)
    {
        if (OperatingSystem.IsWindows() &&
            window.Native?.Win32 is { Hwnd: nint hwnd } &&
            hwnd != 0 &&
            Win32WindowIcon.TryApplyFromExecutable(hwnd))
        {
            return;
        }

        if (_rgba is not { Length: > 0 } rgba || _width <= 0 || _height <= 0)
        {
            return;
        }

        // Provide small + standard sizes alongside the full source icon for platforms/hosts without a Win32 icon resource.
        Span<RawImage> icons =
        [
            DownsampleIcon(rgba, _width, _height, 16),
            DownsampleIcon(rgba, _width, _height, 32),
            DownsampleIcon(rgba, _width, _height, 48),
            new(_width, _height, new Memory<byte>(rgba)),
        ];
        window.SetWindowIcon(icons);
    }

    private static RawImage DownsampleIcon(byte[] sourceRgba, int srcW, int srcH, int targetSize)
    {
        if (srcW <= targetSize || srcH <= targetSize)
        {
            return new RawImage(srcW, srcH, new Memory<byte>(sourceRgba));
        }

        byte[] dst = new byte[targetSize * targetSize * 4];
        for (int dy = 0; dy < targetSize; dy++)
        {
            int sy0 = dy * srcH / targetSize;
            int sy1 = Math.Max(sy0 + 1, (dy + 1) * srcH / targetSize);
            for (int dx = 0; dx < targetSize; dx++)
            {
                int sx0 = dx * srcW / targetSize;
                int sx1 = Math.Max(sx0 + 1, (dx + 1) * srcW / targetSize);
                int r = 0;
                int g = 0;
                int b = 0;
                int a = 0;
                int count = 0;
                for (int sy = sy0; sy < sy1; sy++)
                {
                    int rowOffset = sy * srcW * 4;
                    for (int sx = sx0; sx < sx1; sx++)
                    {
                        int p = rowOffset + (sx * 4);
                        int alpha = sourceRgba[p + 3];
                        r += sourceRgba[p] * alpha;
                        g += sourceRgba[p + 1] * alpha;
                        b += sourceRgba[p + 2] * alpha;
                        a += alpha;
                        count++;
                    }
                }

                int dstIdx = ((dy * targetSize) + dx) * 4;
                if (count > 0 && a > 0)
                {
                    dst[dstIdx] = (byte)(r / a);
                    dst[dstIdx + 1] = (byte)(g / a);
                    dst[dstIdx + 2] = (byte)(b / a);
                    dst[dstIdx + 3] = (byte)(a / count);
                }
            }
        }

        return new RawImage(targetSize, targetSize, new Memory<byte>(dst));
    }
}
