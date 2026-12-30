// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Overlays.LootAndFishing;

/// <summary>
/// The small pictures of the contest, a letter a cell: the fish that is the mark, the reel on the frame and the sign at the
/// goal of the gauge. One figure stands for every species, so that the mark tells nothing about what bites.
/// </summary>
internal static class FightArt
{
    /// <summary>Cells across the fish.</summary>
    public const int FishWidth = 12;

    /// <summary>Cells down the fish.</summary>
    public const int FishHeight = 20;

    /// <summary>Cells across the reel.</summary>
    public const int ReelWidth = 16;

    /// <summary>Cells down the reel.</summary>
    public const int ReelHeight = 9;

    /// <summary>Cells across the sign of the goal.</summary>
    public const int SignWidth = 5;

    /// <summary>Cells down the sign of the goal.</summary>
    public const int SignHeight = 7;

    // The first row of the tail fin, which beats; and how flat the figure gets half way through a turn.
    private const int TailFrom = 16;
    private const float LeastTurn = 0.3f;

    // Head up, back to the left. o outline, b back, m flank, l belly, f fin, w and e the eye.
    private static readonly string[] s_fish =
    [
        ".....oo.....",
        "....ommo....",
        "...obmmlo...",
        "..obbmmmlo..",
        "..obwemmlo..",
        "..obeemmlo..",
        ".obbmmmmmlo.",
        "obbblllmmlo.",
        "ofbbmmmlmlfo",
        "offbmfmmllfo",
        "offbmffmllo.",
        ".ofbbmfmllo.",
        "..obbmmmlo..",
        "...obmmlo...",
        "....obmo....",
        "....offfo...",
        "...offfffo..",
        "..offfoffo..",
        ".offfo.offo.",
        ".ooo....ooo.",
    ];

    private static readonly string[] s_reel =
    [
        "....ooooo.......",
        "..oohhhhcoo.....",
        ".ohhcoooocco....",
        ".ohcohcccocdoooo",
        "ohcoocodococdhho",
        ".ohcoccddocdoooo",
        ".occcoooocddo...",
        "..ooccddddoo....",
        "....ooooo.......",
    ];

    private static readonly string[] s_sign =
    [
        "..h..",
        ".hhc.",
        "hohhc",
        ".hcc.",
        "..c..",
        ".cdc.",
        "c...d",
    ];

    private static readonly ColorRgba s_outline = new(28, 18, 20, 255);
    private static readonly ColorRgba s_back = new(186, 92, 46, 255);
    private static readonly ColorRgba s_flank = new(238, 154, 62, 255);
    private static readonly ColorRgba s_belly = new(255, 226, 158, 255);
    private static readonly ColorRgba s_fin = new(214, 112, 58, 255);
    private static readonly ColorRgba s_eyeLight = new(255, 250, 236, 255);

    private static readonly ColorRgba s_brassLight = new(246, 222, 150, 255);
    private static readonly ColorRgba s_brass = new(190, 156, 98, 255);
    private static readonly ColorRgba s_brassDark = new(124, 92, 66, 255);

    /// <summary>
    /// Draws the fish upright with its middle on cell (<paramref name="x"/>, <paramref name="y"/>): head up for a
    /// <paramref name="facing"/> of 1, down for -1, and foreshortened between the two while it turns about.
    /// <paramref name="beat"/> is how many cells the tail stands to the side.
    /// </summary>
    public static void Fish(in FightPen pen, int x, int y, float facing, int beat)
    {
        int left = x - (FishWidth / 2);
        int tall = (int)MathF.Round(FishHeight * Math.Clamp(MathF.Abs(facing), LeastTurn, 1f));
        int top = y - (tall / 2);
        for (int row = 0; row < tall; row++)
        {
            int source = (int)((row + 0.5f) * FishHeight / tall);
            source = facing < 0f ? FishHeight - 1 - source : source;
            string line = s_fish[source];
            int sideways = source >= TailFrom ? beat : source >= TailFrom - 2 ? beat / 2 : 0;
            for (int column = 0; column < FishWidth; column++)
            {
                if (line[column] != '.')
                {
                    pen.Fill(left + column + sideways, top + row, 1, 1, Colour(line[column]));
                }
            }
        }
    }

    /// <summary>Draws the reel with its top left corner on a cell.</summary>
    public static void Reel(in FightPen pen, int x, int y) => Picture(in pen, s_reel, x, y, lit: false);

    /// <summary>Draws the sign at the goal of the gauge; <paramref name="lit"/> as the gauge comes near.</summary>
    public static void Sign(in FightPen pen, int x, int y, bool lit) => Picture(in pen, s_sign, x, y, lit);

    private static void Picture(in FightPen pen, string[] picture, int x, int y, bool lit)
    {
        for (int row = 0; row < picture.Length; row++)
        {
            string line = picture[row];
            for (int column = 0; column < line.Length; column++)
            {
                if (line[column] != '.')
                {
                    ColorRgba colour = Colour(line[column]);
                    pen.Fill(x + column, y + row, 1, 1, lit && line[column] == 'c' ? s_brassLight : colour);
                }
            }
        }
    }

    private static ColorRgba Colour(char cell) => cell switch
    {
        'b' => s_back,
        'm' => s_flank,
        'l' => s_belly,
        'f' => s_fin,
        'w' => s_eyeLight,
        'h' => s_brassLight,
        'c' => s_brass,
        'd' => s_brassDark,
        _ => s_outline,
    };
}
