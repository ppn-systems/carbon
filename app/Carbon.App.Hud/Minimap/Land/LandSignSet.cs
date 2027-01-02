// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Biomes;

namespace Carbon.App.Hud.Minimap.Land;

/// <summary>Which sign says each kind of land.</summary>
internal static class LandSignSet
{
    public static readonly LandSign Crown = new([".++..", "+++%.", "+%%%=", ".%==.", "..=.."], 1.34f, 0.80f, 0.56f);

    public static readonly LandSign Pine = new(["..+..", ".+%=.", "..%..", ".+%=.", "+%%=="], 0.88f, 0.76f, 0.62f);

    public static readonly LandSign Peak = new(["...*...", "..**=..", "..+%=..", ".++%==.", "++%%==="], 1.20f, 0.92f, 0.64f);

    public static readonly LandSign Dune = new([".+++..", "+...=="], 1.14f, 1f, 0.82f);

    public static readonly LandSign Tuft = new(["+.+.=", ".+%=."], 1.17f, 1.07f, 0.86f);

    public static readonly LandSign Reed = new(["+.+..", "%.%.+", "=.=.%", "..==="], 1.22f, 0.78f, 0.62f);

    public static readonly LandSign Crag = new([".++..", "++%=.", "+%%==", "%%==="], 1.30f, 0.94f, 0.66f);

    public static readonly LandSign Wave = new([".++..", "%..%%"], 1.24f, 1.12f, 1f);

    /// <summary>Gets the sign of <paramref name="biome"/>; <see langword="null"/> for land that shows bare.</summary>
    public static LandSign? Of(BiomeKind biome) => biome switch
    {
        BiomeKind.AncientForest or BiomeKind.TropicalJungle or BiomeKind.BlossomWoods or BiomeKind.GlowcapForest => Crown,
        BiomeKind.FrozenTundra => Pine,
        BiomeKind.AlpinePeaks or BiomeKind.CrystalForest => Peak,
        BiomeKind.DuneDesert => Dune,
        BiomeKind.LushPlains or BiomeKind.Savanna => Tuft,
        BiomeKind.MistySwamp => Reed,
        BiomeKind.RedMesa or BiomeKind.VolcanicAshland or BiomeKind.SeaOfFire => Crag,
        BiomeKind.DeepOcean or BiomeKind.ShallowWater => Wave,
        BiomeKind.BeachSand or BiomeKind.SkyAbyss or BiomeKind.Cavern or BiomeKind.SunlessShore or _ => null,
    };
}
