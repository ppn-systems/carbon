// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Effects.Forge;

/// <summary>The smithy's colours (docs/art/look.md rules 3 to 5): calm wall and iron, saturated only at the fire.</summary>
internal static class ForgePalette
{
    public static readonly ColorRgba Ink = new(15, 23, 42, 255);
    public static readonly ColorRgba Shadow = new(18, 22, 40, 255);

    public static readonly ColorRgba Mortar = new(17, 18, 30, 255);
    public static readonly ColorRgba Brick = new(32, 31, 46, 255);
    public static readonly ColorRgba BrickLight = new(41, 39, 55, 255);
    public static readonly ColorRgba BrickDark = new(27, 27, 42, 255);
    public static readonly ColorRgba Floor = new(31, 28, 38, 255);
    public static readonly ColorRgba FloorSeam = new(19, 18, 28, 255);
    public static readonly ColorRgba FloorEdge = new(50, 45, 56, 255);

    public static readonly ColorRgba Stone = new(84, 80, 96, 255);
    public static readonly ColorRgba StoneLight = new(122, 114, 122, 255);
    public static readonly ColorRgba StoneDark = new(52, 49, 70, 255);
    public static readonly ColorRgba Soot = new(12, 9, 16, 255);

    public static readonly ColorRgba Fire = new(255, 154, 60, 255);
    public static readonly ColorRgba FireHot = new(255, 214, 110, 255);
    public static readonly ColorRgba FireCore = new(255, 246, 204, 255);
    public static readonly ColorRgba Ember = new(214, 82, 34, 255);
    public static readonly ColorRgba EmberDeep = new(132, 36, 28, 255);

    public static readonly ColorRgba Gold = new(255, 214, 92, 255);
    public static readonly ColorRgba GoldPale = new(255, 244, 196, 255);
    public static readonly ColorRgba Glint = new(226, 248, 255, 255);
    public static readonly ColorRgba GlintCool = new(130, 206, 255, 255);

    public static readonly ColorRgba Smoke = new(112, 112, 134, 255);
    public static readonly ColorRgba SmokeLight = new(148, 148, 168, 255);
    public static readonly ColorRgba DullSpark = new(176, 186, 204, 255);
}
