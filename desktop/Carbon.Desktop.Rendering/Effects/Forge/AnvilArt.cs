// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Rendering.Effects.Forge.Sculpting;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Effects.Forge;

/// <summary>The anvil on its stump, horn to the left. Its origin is the middle of the face, on <see cref="SmithAnchors.AnvilTop"/>.</summary>
internal static class AnvilArt
{
    private static readonly Material s_iron = new(new ColorRgba(146, 152, 172, 255), new ColorRgba(86, 90, 114, 255), new ColorRgba(52, 52, 80, 255));
    private static readonly Material s_face = new(new ColorRgba(214, 220, 232, 255), new ColorRgba(146, 154, 176, 255), new ColorRgba(98, 102, 128, 255));
    private static readonly Material s_wood = new(new ColorRgba(150, 104, 64, 255), new ColorRgba(108, 72, 48, 255), new ColorRgba(70, 44, 44, 255));
    private static readonly Material s_grain = new(new ColorRgba(92, 58, 44, 255), new ColorRgba(78, 50, 42, 255), new ColorRgba(64, 40, 40, 255));
    private static readonly Material s_band = new(new ColorRgba(112, 112, 132, 255), new ColorRgba(70, 70, 92, 255), new ColorRgba(48, 46, 68, 255));
    private static readonly Material s_cut = new(new ColorRgba(196, 154, 104, 255), new ColorRgba(166, 122, 82, 255), new ColorRgba(126, 88, 62, 255));

    private static readonly PixelSprite s_sprite = PixelSculpt.Cut(
        -23,
        0,
        45,
        24,
        [
            // Stump: the sawn top, the bark, its grain and an iron hoop.
            new(s_wood, Box(-10, 12, 20, 12)),
            new(s_cut, Box(-11, 12, 22, 2)),
            new(s_grain, Box(-6, 14, 2, 10)),
            new(s_grain, Box(4, 14, 1, 10)),
            new(s_band, Box(-11, 19, 22, 2)),

            // Anvil: foot, waist, body, horn and the bright face.
            new(s_iron, [new(-7, 8), new(9, 8), new(12, 12), new(-10, 12)]),
            new(s_iron, Box(-5, 6, 12, 3)),
            new(s_iron, [new(-10, 2), new(19, 2), new(13, 7), new(-8, 7)]),
            new(s_iron, [new(-22, 1), new(-10, 0), new(-10, 5), new(-17, 3.5f)]),
            new(s_face, Box(-11, 0, 31, 3)),
        ]);

    public static void Paint(in StageCanvas canvas) => s_sprite.Paint(in canvas, SmithAnchors.CentreColumn, SmithAnchors.AnvilTop);

    private static Vector2[] Box(int x, int y, int width, int height) =>
        [new(x, y), new(x + width, y), new(x + width, y + height), new(x, y + height)];
}
