// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Common.LightingAndWeather;

/// <summary>The colours of snow that has just fallen, on the ground and on top of what stands.</summary>
internal static class FreshSnow
{
    public static readonly ColorRgba Light = new(0xEE, 0xF4, 0xFC, 255);

    public static readonly ColorRgba Shade = new(0xC4, 0xCE, 0xE4, 255);

    /// <summary>The calm tone of the sheet on the ground, under the drifts.</summary>
    public static readonly ColorRgba Sheet = new(0xBA, 0xC9, 0xE0, 255);

    /// <summary>What a dark shade over the ground turns to under the sheet: a joint of paving is a pale blue groove.</summary>
    public static readonly ColorRgba Joint = new(0x80, 0x92, 0xB8, 255);
}
