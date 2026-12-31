// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Sky.Islands;

/// <summary>What a cell under the rim is made of; the number is its place in the painter's colours, from 1.</summary>
internal static class RockTone
{
    public const byte Outline = 1;
    public const byte Light = 2;
    public const byte Mid = 3;
    public const byte Shade = 4;
    public const byte DeepLight = 5;
    public const byte DeepMid = 6;
    public const byte DeepShade = 7;

    // Each lip has three values, lit to shaded.
    public const byte Grass = 8;
    public const byte Snow = 11;
    public const byte Stone = 14;
    public const byte CrystalLight = 17;
    public const byte CrystalShade = 18;
    public const int Count = 18;
}
