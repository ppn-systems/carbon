// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Atmospherics;

namespace Carbon.Desktop.Rendering.World.Props;

/// <summary>
/// How a prop gives to a blow, in whole art cells away from it: a trunk is thrown two cells and swings one back, its
/// crown follows a moment later and one cell further, a rock jolts one cell and a bush is squeezed. Pure: no state.
/// </summary>
internal static class PropStrikeMotion
{
    /// <summary>Seconds the crown follows the trunk by.</summary>
    public const float CrownDelaySeconds = 0.03f;

    private const float CellUnits = 1.5f;
    private const float OutSeconds = 0.03f;
    private const float BackSeconds = 0.09f;
    private const float RestSeconds = 0.15f;
    private const float RockSeconds = 0.06f;
    private const float BushSeconds = 0.12f;
    private const float BushScale = 0.9f;

    /// <summary>
    /// Gets how wide one of those cells is: the cell a death is drawn in, never finer than a pixel of the art.
    /// </summary>
    /// <param name="artPixel">The world size of one art pixel.</param>
    public static float CellWidth(float artPixel) => WildPixels.Length(CellUnits, artPixel);

    /// <summary>Gets the trunk's offset <paramref name="age"/> seconds after the blow; positive is away from it.</summary>
    public static int TrunkCells(float age)
    {
        if (age < 0f || age >= RestSeconds)
        {
            return 0;
        }

        float cells = age < OutSeconds
            ? 2f * (age / OutSeconds)
            : age < BackSeconds
                ? 2f - (3f * (1f - MathF.Pow(1f - ((age - OutSeconds) / (BackSeconds - OutSeconds)), 2f)))
                : -1f + ((age - BackSeconds) / (RestSeconds - BackSeconds));
        return (int)MathF.Round(cells);
    }

    /// <summary>Gets the crown's offset: the trunk's of a moment ago and one cell more.</summary>
    public static int CrownCells(float age)
    {
        int trunk = TrunkCells(age - CrownDelaySeconds);
        return trunk + Math.Sign(trunk);
    }

    /// <summary>Gets a rock's offset.</summary>
    public static int RockCells(float age) => age >= 0f && age < RockSeconds ? 1 : 0;

    /// <summary>Gets a bush's height multiplier.</summary>
    public static float BushScaleY(float age) => age >= 0f && age < BushSeconds ? BushScale : 1f;
}
