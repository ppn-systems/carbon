// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>The colours more than one sheet uses.</summary>
internal static class SheetColours
{
    public static readonly ColorRgba Black = new(0, 0, 0, 255);
    public static readonly ColorRgba Gold = new(250, 204, 21, 255);
    public static readonly ColorRgba White = new(241, 245, 249, 255);
    public static readonly ColorRgba Cyan = new(125, 211, 252, 255);

    /// <summary>The back of one cell of a film.</summary>
    public static readonly ColorRgba Cell = new(20, 26, 38, 255);

    /// <summary>The page most films are drawn on.</summary>
    public static readonly Vector4 Page = new(0.07f, 0.09f, 0.12f, 1.0f);

    /// <summary>The deep water the water creatures are drawn over.</summary>
    public static readonly Vector4 DeepWater = new(0.03f, 0.12f, 0.18f, 1.0f);

    /// <summary>The open water of the boat and fishing pages.</summary>
    public static readonly Vector4 Water = new(0.22f, 0.52f, 0.64f, 1.0f);
}
