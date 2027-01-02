// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.App.Rendering.Common;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.App.Rendering.World;

/// <summary>
/// The three charges as they lie on the ground, in art pixels, in the shapes of their icons: a tied bundle, an iron
/// ball with a collar, and a spiked ember shell. Which one it is follows from how far it reaches.
/// </summary>
internal static class ChargeArt
{
    // o = outline, b = body, h = lit side, d = shaded side, t = band, g = glow; anything else is empty.
    private static readonly string[] s_bundle =
    [
        "....ooo....",
        "...otttto..",
        "...ohbdo...",
        "..ohhbbdo..",
        ".ohhbbbbdo.",
        ".otttttttto",
        ".ohbbbbbdo.",
        ".obbbbbddo.",
        "..obbbddo..",
        "...ooooo...",
    ];

    private static readonly string[] s_ball =
    [
        "....ooo....",
        "...ohbdo...",
        "..ooooooo..",
        ".ohhbbbbdo.",
        "ohhbbbbbbdo",
        "ottttttttto",
        "otgtttgttto",
        "obbbbbbbddo",
        ".obbbbbddo.",
        "..ooooooo..",
    ];

    private static readonly string[] s_shell =
    [
        ".....o.....",
        "..o.obo.o..",
        "..oooooooo.",
        "..ohhbgbdo.",
        "oohbbgbbbdoo",
        "obbbggbgbddo",
        "oobgbbggbdoo",
        "..obbgbbdo.",
        "..oooooooo.",
        "..o..o..o..",
    ];

    /// <summary>Gets the reach class of a blast: 0 small, 1 iron, 2 ember.</summary>
    public static int Kind(float reachTiles) => reachTiles <= 1.75f ? 0 : reachTiles <= 2.25f ? 1 : 2;

    /// <summary>Gets where the fuse ends over the foot of a charge, in art pixels.</summary>
    public static Vector2 FuseTip(int kind) => kind == 0 ? new Vector2(4f, -12f) : kind == 1 ? new Vector2(4f, -13f) : new Vector2(4f, -12f);

    /// <summary>Draws a charge standing with its foot at <paramref name="foot"/>.</summary>
    /// <param name="batch">The batch to draw into.</param>
    /// <param name="kind">Which charge (<see cref="Kind"/>).</param>
    /// <param name="foot">Where it stands.</param>
    /// <param name="glow">How much the body is washed in the colour of the blast to come, 0 to 1.</param>
    /// <param name="alpha">How solid it is drawn, 0 to 1.</param>
    public static void Draw(GeometryBatch batch, int kind, Vector2 foot, float glow, float alpha = 1f)
    {
        float px = WildPixels.Of(batch);
        string[] art = kind == 0 ? s_bundle : kind == 1 ? s_ball : s_shell;
        Vector2 origin = WildPixels.Snap(foot - new Vector2(5.5f * px, art.Length * px), px);
        for (int row = 0; row < art.Length; row++)
        {
            string line = art[row];
            for (int column = 0; column < line.Length; column++)
            {
                char mark = line[column];
                if (mark == '.')
                {
                    continue;
                }

                ColorRgba color = Colour(kind, mark);
                if (glow > 0f && mark != 'o')
                {
                    color = Toward(color, glow);
                }

                WildPixels.Block(batch, origin, column, row, 1, 1, color.WithAlphaFactor(alpha), px);
            }
        }

        DrawFuse(batch, origin, px, alpha);
    }

    private static void DrawFuse(GeometryBatch batch, Vector2 origin, float px, float alpha)
    {
        ColorRgba cord = new ColorRgba(214, 190, 140, 255).WithAlphaFactor(alpha);
        WildPixels.Block(batch, origin, 6, -1, 1, 1, cord, px);
        WildPixels.Block(batch, origin, 7, -2, 2, 1, cord, px);
        WildPixels.Block(batch, origin, 9, -3, 1, 1, cord, px);
    }

    // Washed towards the white heat of the blast.
    private static ColorRgba Toward(ColorRgba color, float glow) =>
        new(
            (byte)float.Lerp(color.R, 255f, glow),
            (byte)float.Lerp(color.G, 222f, glow),
            (byte)float.Lerp(color.B, 150f, glow),
            color.A);

    private static ColorRgba Colour(int kind, char mark) => (kind, mark) switch
    {
        (_, 'o') => new ColorRgba(16, 14, 18, 255),
        (0, 'b') => new ColorRgba(150, 112, 72, 255),
        (0, 'h') => new ColorRgba(196, 158, 108, 255),
        (0, 'd') => new ColorRgba(104, 76, 50, 255),
        (0, _) => new ColorRgba(178, 58, 46, 255),
        (1, 'b') => new ColorRgba(104, 112, 128, 255),
        (1, 'h') => new ColorRgba(188, 198, 214, 255),
        (1, 'd') => new ColorRgba(62, 68, 82, 255),
        (1, 't') => new ColorRgba(72, 78, 92, 255),
        (1, _) => new ColorRgba(226, 232, 240, 255),
        (_, 'b') => new ColorRgba(74, 40, 40, 255),
        (_, 'h') => new ColorRgba(124, 66, 56, 255),
        (_, 'd') => new ColorRgba(48, 26, 30, 255),
        _ => new ColorRgba(255, 142, 40, 255),
    };
}
