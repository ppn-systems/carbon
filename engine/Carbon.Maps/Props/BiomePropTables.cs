// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;

namespace Carbon.Maps.Props;

/// <summary>
/// The prop tables of every biome. To add a tree, ore or plant, add a <see cref="PropRule"/> to the
/// biome's list; to add a biome, add a table and register it in <see cref="Get"/>.
/// </summary>
public static class BiomePropTables
{
    private static readonly PropRule s_boulderBase = new(MapPropKind.Boulder, 0f, 20f, true, 0, 0);

    private static readonly BiomePropTable[] s_tables = Build();

    /// <summary>Gets the prop table of a biome.</summary>
    /// <param name="biome">The biome.</param>
    /// <returns>The table (empty for water and unknown biomes).</returns>
    public static BiomePropTable Get(BiomeKind biome)
    {
        int i = (int)biome;
        return (uint)i < (uint)s_tables.Length ? s_tables[i] : BiomePropTable.Empty;
    }

    /// <summary>
    /// Gets the tree a sapling planted in <paramref name="biome"/> grows into (ADR-040 D1): the first tree the biome
    /// grows naturally.
    /// </summary>
    /// <param name="biome">The biome of the tile.</param>
    /// <param name="rule">The tree's rule (type, radius, colors).</param>
    /// <returns><see langword="false"/> when no tree grows in the biome (water, desert dunes, ...).</returns>
    public static bool TryGetPlantedTree(BiomeKind biome, out PropRule rule)
    {
        PropLayer[] layers = Get(biome).Layers;
        for (int i = 0; i < layers.Length; i++)
        {
            PropRule[] rules = layers[i].Rules;
            for (int r = 0; r < rules.Length; r++)
            {
                if (MapProp.IsTree(rules[r].Type))
                {
                    rule = rules[r];
                    return true;
                }
            }
        }

        rule = default;
        return false;
    }

    /// <summary>Gets the rule a tree of <paramref name="type"/> is generated with in the first biome that grows it.</summary>
    /// <param name="type">The tree type.</param>
    /// <param name="rule">Its rule (radius, colors).</param>
    /// <returns><see langword="false"/> when no biome grows it.</returns>
    public static bool TryGetTreeRule(MapPropKind type, out PropRule rule)
    {
        for (int b = 0; b < s_tables.Length; b++)
        {
            PropLayer[] layers = s_tables[b].Layers;
            for (int i = 0; i < layers.Length; i++)
            {
                PropRule[] rules = layers[i].Rules;
                for (int r = 0; r < rules.Length; r++)
                {
                    if (rules[r].Type == type)
                    {
                        rule = rules[r];
                        return true;
                    }
                }
            }
        }

        rule = default;
        return false;
    }

    /// <summary>Creates the prop of a planted tree of <paramref name="type"/> centred on a tile (ADR-040 D1).</summary>
    /// <param name="type">The tree type.</param>
    /// <param name="localX">Local tile X.</param>
    /// <param name="localY">Local tile Y.</param>
    /// <param name="worldTileX">World tile X.</param>
    /// <param name="worldTileY">World tile Y.</param>
    /// <param name="tileSize">Tile size in world units.</param>
    /// <returns>The mature prop; its growth stage is set by the caller.</returns>
    public static MapProp CreatePlantedTree(MapPropKind type, int localX, int localY, int worldTileX, int worldTileY, float tileSize)
    {
        PropRule rule = TryGetTreeRule(type, out PropRule found) ? found : new PropRule(type, 1f, 24f, true, 0x2D6A4FFF, 0x7C4A26FF);
        Vector2 middle = TileSpace.Middle(worldTileX, worldTileY, tileSize);
        PropColors colors = new(Primary: rule.Primary, Secondary: rule.Secondary);
        return MapProp.Create(type, new PropSite((localX, localY), middle), rule.Radius, rule.IsSolid, colors);
    }

    private static PropRule Ore(MapPropKind type, float roll, float radius, uint a, uint b) => new(type, roll, radius, true, a, b);

    private static PropRule Boulder(float roll, float radius, uint a, uint b) => s_boulderBase with { MaxRoll = roll, Radius = radius, Primary = a, Secondary = b };

    private static PropRule Solid(MapPropKind type, float roll, float radius, uint a, uint b) => new(type, roll, radius, true, a, b);

    private static PropRule Soft(MapPropKind type, float roll, float radius, uint a, uint b, float minFoliage = 0f) => new(type, roll, radius, false, a, b, minFoliage);

    // Three-band forest: dense grove, light woodland, then an exclusive empty glade.
    private static PropLayer[] Forest(float dense, PropRule[] denseRules, float light, PropRule[] lightRules, PropLayer undergrowth) =>
    [
        new(TreeSlot: true, AwayFromWater: false, dense, Exclusive: true, denseRules),
        new(TreeSlot: true, AwayFromWater: false, light, Exclusive: true, lightRules),
        new(TreeSlot: true, AwayFromWater: false, 0f, Exclusive: true, []),
        undergrowth,
    ];

    private static PropLayer Trees(float minFoliage, params PropRule[] rules) => new(true, false, minFoliage, true, rules);

    private static PropLayer Scrub(float minFoliage, params PropRule[] rules) => new(false, false, minFoliage, true, rules);

    private static PropLayer Undergrowth(float minFoliage, params PropRule[] rules) => new(false, true, minFoliage, true, rules);

    private static BiomePropTable[] Build()
    {
        BiomePropTable[] t = new BiomePropTable[(int)BiomeKind.Cavern + 1];
        Array.Fill(t, BiomePropTable.Empty); // water, caverns, and any biome without surface prop tables

        t[(int)BiomeKind.BeachSand] = new(0.95f, VeinExclusive: false,
            [Boulder(0.35f, 18f, 0xCBD5E1FF, 0x64748BFF)],
            // Every beach tile counts as near water (it lies below the coast level), so beach flora uses a scrub
            // layer: tree-slot and away-from-water layers would never fire here.
            // Driftwood and pebbles wash up along the whole shore.
            [
                Scrub(
                    0f,
                    Solid(MapPropKind.PalmTree, 0.012f, 34f, 0x10B981FF, 0x92400EFF),
                    Soft(MapPropKind.DuneGrass, 0.06f, 12f, 0x8A9A52FF, 0xE8D8A4FF),
                    Soft(MapPropKind.FallenBranch, 0.075f, 14f, 0x8B6B4AFF, 0xD6C3A0FF),
                    Soft(MapPropKind.LooseStones, 0.082f, 12f, 0xCBD5E1FF, 0x94A3B8FF)),
            ]);

        t[(int)BiomeKind.LushPlains] = new(0.94f, true,
            [Ore(MapPropKind.CopperVein, 0.42f, 21f, 0x78350FFF, 0x2DD4BFFF), Boulder(0.82f, 21f, 0x64748BFF, 0x334155FF)],
            Forest(
                0.72f, [Solid(MapPropKind.OakTree, 0.34f, 32f, 0x166534FF, 0x78350FFF), Solid(MapPropKind.BirchTree, 0.62f, 28f, 0x84CC16FF, 0xF8FAFCFF)],
                0.48f, [Solid(MapPropKind.OakTree, 0.13f, 32f, 0x166534FF, 0x78350FFF), Solid(MapPropKind.BirchTree, 0.24f, 28f, 0x84CC16FF, 0xF8FAFCFF)],
                Undergrowth(
                    0.38f,
                    Soft(MapPropKind.Bush, 0.028f, 15f, 0x15803DFF, 0x22C55EFF),
                    Soft(MapPropKind.MushroomCluster, 0.042f, 13f, 0x78350FFF, 0xFEF3C7FF, minFoliage: 0.52f),
                    Soft(MapPropKind.DryBush, 0.062f, 14f, 0x9C9A52FF, 0x5E4428FF))));

        t[(int)BiomeKind.AncientForest] = new(0.95f, true,
            [Ore(MapPropKind.CoalDeposit, 0.35f, 21f, 0x18181BFF, 0x3F3F46FF), Ore(MapPropKind.IronVein, 0.65f, 21f, 0x334155FF, 0xEA580CFF), Boulder(0.80f, 20f, 0x475569FF, 0x15803DFF)],
            Forest(
                0.65f,
                [
                    Solid(MapPropKind.OakTree, 0.28f, 34f, 0x14532DFF, 0x451A03FF),
                    Solid(MapPropKind.PineTree, 0.50f, 28f, 0x064E3BFF, 0x713F12FF),
                    Solid(MapPropKind.BirchTree, 0.66f, 30f, 0x65A30DFF, 0xF8FAFCFF),
                ],
                0.36f,
                [
                    Solid(MapPropKind.OakTree, 0.14f, 34f, 0x14532DFF, 0x451A03FF),
                    Solid(MapPropKind.PineTree, 0.25f, 28f, 0x064E3BFF, 0x713F12FF),
                    Solid(MapPropKind.BirchTree, 0.34f, 30f, 0x65A30DFF, 0xF8FAFCFF),
                ],
                Undergrowth(
                    0f,
                    Soft(MapPropKind.Bush, 0.025f, 17f, 0x166534FF, 0x15803DFF),
                    Soft(MapPropKind.MushroomCluster, 0.045f, 13f, 0x78350FFF, 0xFEF3C7FF, minFoliage: 0.50f),
                    Soft(MapPropKind.DryBush, 0.065f, 14f, 0x9C9A52FF, 0x5E4428FF))));

        t[(int)BiomeKind.MistySwamp] = new(0.95f, true,
            [Ore(MapPropKind.IronVein, 0.45f, 21f, 0x334155FF, 0xEA580CFF), Boulder(0.70f, 19f, 0x334155FF, 0x1E293BFF)],
            [
                Trees(0.42f, Solid(MapPropKind.WillowTree, 0.28f, 40f, 0x4D7C0FFF, 0x3F6212FF), Solid(MapPropKind.DeadTree, 0.44f, 24f, 0x1E293BFF, 0x334155FF)),
                Undergrowth(0f, Soft(MapPropKind.MushroomCluster, 0.035f, 13f, 0x854D0EFF, 0xFEF3C7FF)),
            ]);

        t[(int)BiomeKind.DuneDesert] = new(0.93f, true,
            [Ore(MapPropKind.GoldVein, 0.35f, 21f, 0x1E293BFF, 0xFACC15FF), Boulder(0.65f, 20f, 0xB45309FF, 0x78350FFF)],
            [
                Scrub(0.68f, Solid(MapPropKind.Cactus, 0.035f, 21f, 0x15803DFF, 0x166534FF), Solid(MapPropKind.DeadTree, 0.055f, 24f, 0x71717AFF, 0x52525BFF)),

                // Rocky outcrops where the foliage noise clusters, between the cactus groves and the open sand.
                Scrub(
                    0.52f,
                    Solid(MapPropKind.Boulder, 0.014f, 20f, 0xB45309FF, 0x78350FFF),
                    Solid(MapPropKind.Cactus, 0.026f, 21f, 0x15803DFF, 0x166534FF),
                    Soft(MapPropKind.LooseStones, 0.044f, 12f, 0xD6A15EFF, 0x92400EFF),
                    Soft(MapPropKind.DryBush, 0.069f, 14f, 0x8A6A44FF, 0x9C9A52FF)),

                // Open desert: a sparse scatter of cacti, dead trees and dry bushes so the sand is never empty.
                Scrub(
                    0f,
                    Solid(MapPropKind.Cactus, 0.010f, 21f, 0x15803DFF, 0x166534FF),
                    Solid(MapPropKind.DeadTree, 0.016f, 24f, 0x71717AFF, 0x52525BFF),
                    Soft(MapPropKind.DryBush, 0.046f, 14f, 0x8A6A44FF, 0x9C9A52FF),
                    Soft(MapPropKind.DuneGrass, 0.066f, 12f, 0xA8A060FF, 0xE8D8A4FF)),
            ]);

        t[(int)BiomeKind.RedMesa] = new(0.85f, true,
            [
                Ore(MapPropKind.CopperVein, 0.30f, 21f, 0x78350FFF, 0x2DD4BFFF),
                Ore(MapPropKind.IronVein, 0.55f, 21f, 0x334155FF, 0xEA580CFF),
                Ore(MapPropKind.EmberiteVein, 0.70f, 21f, 0x1C1917FF, 0xF97316FF),
                Ore(MapPropKind.GoldVein, 0.85f, 21f, 0x1E293BFF, 0xFACC15FF),
                Boulder(0.95f, 20f, 0x7F1D1DFF, 0x991B1BFF),
            ],
            [
                Scrub(0.70f, Solid(MapPropKind.Cactus, 0.025f, 21f, 0x166534FF, 0x15803DFF), Solid(MapPropKind.DeadTree, 0.045f, 22f, 0x52525BFF, 0x3F3F46FF)),
                Scrub(
                    0.45f,
                    Solid(MapPropKind.Boulder, 0.015f, 20f, 0x7F1D1DFF, 0x991B1BFF),
                    Solid(MapPropKind.DeadTree, 0.030f, 22f, 0x52525BFF, 0x3F3F46FF),
                    Soft(MapPropKind.LooseStones, 0.052f, 12f, 0xB45309FF, 0x7F1D1DFF),
                    Soft(MapPropKind.DryBush, 0.082f, 14f, 0x9A7650FF, 0xB49A5AFF)),
                Scrub(
                    0f,
                    Solid(MapPropKind.Cactus, 0.008f, 21f, 0x166534FF, 0x15803DFF),
                    Solid(MapPropKind.DeadTree, 0.014f, 22f, 0x52525BFF, 0x3F3F46FF),
                    Soft(MapPropKind.DryBush, 0.040f, 14f, 0x9A7650FF, 0xB49A5AFF),
                    Soft(MapPropKind.LooseStones, 0.049f, 12f, 0xB45309FF, 0x7F1D1DFF)),
            ]);

        t[(int)BiomeKind.TropicalJungle] = new(0.95f, true,
            [Ore(MapPropKind.CopperVein, 0.45f, 21f, 0x78350FFF, 0x2DD4BFFF), Ore(MapPropKind.CrystalCluster, 0.70f, 23f, 0x0D9488FF, 0x2DD4BFFF), Boulder(0.85f, 20f, 0x475569FF, 0x047857FF)],
            Forest(
                0.65f, [Solid(MapPropKind.PalmTree, 0.40f, 36f, 0x059669FF, 0x78350FFF), Solid(MapPropKind.OakTree, 0.68f, 44f, 0x047857FF, 0x451A03FF)],
                0.40f, [Solid(MapPropKind.PalmTree, 0.22f, 36f, 0x059669FF, 0x78350FFF), Solid(MapPropKind.OakTree, 0.38f, 44f, 0x047857FF, 0x451A03FF)],
                Undergrowth(0f, Soft(MapPropKind.Bush, 0.025f, 18f, 0x059669FF, 0x10B981FF))));

        t[(int)BiomeKind.FrozenTundra] = new(0.92f, true,
            [Ore(MapPropKind.SilverVein, 0.35f, 21f, 0x475569FF, 0xF1F5F9FF), Ore(MapPropKind.CrystalCluster, 0.65f, 22f, 0x0284C7FF, 0x38BDF8FF), Boulder(0.80f, 20f, 0x94A3B8FF, 0x38BDF8FF)],
            [
                Trees(0.65f, Solid(MapPropKind.SnowPine, 0.32f, 32f, 0xF1F5F9FF, 0x0F766EFF)),

                // Scattered pines and frost-cracked stones, thicker where the foliage noise clusters.
                Scrub(
                    0.40f,
                    Solid(MapPropKind.SnowPine, 0.030f, 30f, 0xF1F5F9FF, 0x0F766EFF),
                    Solid(MapPropKind.Boulder, 0.039f, 20f, 0x94A3B8FF, 0x38BDF8FF),
                    Soft(MapPropKind.LooseStones, 0.061f, 12f, 0xCBD5E1FF, 0x64748BFF)),
                Scrub(
                    0f,
                    Solid(MapPropKind.DeadTree, 0.008f, 22f, 0x64748BFF, 0x475569FF),
                    Soft(MapPropKind.LooseStones, 0.022f, 12f, 0xCBD5E1FF, 0x64748BFF)),
            ]);

        t[(int)BiomeKind.VolcanicAshland] = new(0.84f, true,
            [
                Ore(MapPropKind.BasaltPillar, 0.25f, 23f, 0x09090BFF, 0x27272AFF),
                Ore(MapPropKind.EmberiteVein, 0.45f, 21f, 0x1C1917FF, 0xF97316FF),
                Ore(MapPropKind.GoldVein, 0.62f, 21f, 0x18181BFF, 0xFACC15FF),
                Ore(MapPropKind.CrystalCluster, 0.80f, 23f, 0x7E22CEFF, 0xC084FCFF),
                Boulder(0.90f, 20f, 0x27272AFF, 0x09090BFF),
            ],
            [
                Scrub(0.70f, Solid(MapPropKind.DeadTree, 0.030f, 24f, 0x18181BFF, 0x3F3F46FF), Solid(MapPropKind.BasaltPillar, 0.039f, 23f, 0x09090BFF, 0x27272AFF)),
                Scrub(0f, Solid(MapPropKind.BasaltPillar, 0.005f, 23f, 0x09090BFF, 0x27272AFF), Soft(MapPropKind.LooseStones, 0.022f, 12f, 0x3F3F46FF, 0x18181BFF)),
            ]);

        t[(int)BiomeKind.AlpinePeaks] = new(0.87f, true,
            [Ore(MapPropKind.SilverVein, 0.35f, 21f, 0x475569FF, 0xF1F5F9FF), Ore(MapPropKind.GlacialCrystal, 0.70f, 22f, 0x0EA5E9FF, 0xE0F2FEFF), Boulder(0.85f, 20f, 0x94A3B8FF, 0xE2E8F0FF)],
            [
                Trees(0.65f, Solid(MapPropKind.SnowPine, 0.25f, 32f, 0xF8FAFCFF, 0x0284C7FF)),
                Scrub(
                    0f,
                    Solid(MapPropKind.Boulder, 0.013f, 20f, 0x94A3B8FF, 0xE2E8F0FF),
                    Soft(MapPropKind.LooseStones, 0.035f, 12f, 0xE2E8F0FF, 0x64748BFF)),
            ]);

        t[(int)BiomeKind.Savanna] = new(0.94f, true,
            [Ore(MapPropKind.CopperVein, 0.35f, 21f, 0x78350FFF, 0x2DD4BFFF), Ore(MapPropKind.IronVein, 0.65f, 21f, 0x334155FF, 0xEA580CFF), Boulder(0.80f, 20f, 0xB45309FF, 0x78350FFF)],
            [
                Trees(0.48f, Solid(MapPropKind.AcaciaTree, 0.25f, 38f, 0x65A30DFF, 0x78350FFF)),
                Undergrowth(0f, Soft(MapPropKind.Bush, 0.014f, 15f, 0xA16207FF, 0xCA8A04FF), Soft(MapPropKind.DryBush, 0.030f, 14f, 0x8A6A44FF, 0x9C9A52FF)),
            ]);

        t[(int)BiomeKind.BlossomWoods] = new(0.96f, true,
            [Ore(MapPropKind.CrystalCluster, 0.35f, 23f, 0xC084FCFF, 0xF472B6FF), Ore(MapPropKind.CopperVein, 0.65f, 21f, 0x78350FFF, 0x2DD4BFFF), Boulder(0.80f, 20f, 0x475569FF, 0xEC4899FF)],
            Forest(
                0.65f, [Solid(MapPropKind.CherryBlossomTree, 0.45f, 36f, 0xF472B6FF, 0x3F2213FF), Solid(MapPropKind.OakTree, 0.68f, 34f, 0x059669FF, 0x451A03FF)],
                0.40f, [Solid(MapPropKind.CherryBlossomTree, 0.25f, 36f, 0xF472B6FF, 0x3F2213FF), Solid(MapPropKind.BirchTree, 0.40f, 30f, 0x84CC16FF, 0xF8FAFCFF)],
                Undergrowth(
                    0f,
                    Soft(MapPropKind.Bush, 0.035f, 16f, 0x10B981FF, 0xF472B6FF),
                    Soft(MapPropKind.MushroomCluster, 0.055f, 14f, 0xA855F7FF, 0xFAF5FFFF))));
        return t;
    }
}
