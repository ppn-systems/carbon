// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.VectorArt.Rendering.Shapes;

/// <summary>
/// The colour a struck body flashes to.
/// </summary>
internal static class HitFlash
{
    internal static ColorRgba Apply(ColorRgba src, float flash)
    {
        if (flash <= 0.001f)
        {
            return src;
        }

        return ColorRgba.MixKeepingAlpha(src, new ColorRgba(255, 220, 220), flash);
    }
}
