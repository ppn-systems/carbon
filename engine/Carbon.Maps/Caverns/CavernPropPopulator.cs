// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Noise;
using Carbon.Maps.Props;
using Carbon.Primitives.Hashing;
using Carbon.Primitives.Random;

namespace Carbon.Maps.Caverns;

/// <summary>
/// Populates tier-scaled mineral veins, eerie soul braziers, stalagmites, bone piles, cobwebs, and
/// bioluminescent mushrooms inside a carved <see cref="CavernPocketPlan"/> (ADR-076).
/// </summary>
internal static class CavernPropPopulator
{
    public static CavernPropEntry[] Populate(
        ulong seed,
        ulong pocketSeed,
        in CaveEntranceSite site,
        bool[] walkable,
        byte[] heightLevels,
        byte[] chamberKindAt,
        FractalNoise2D floorNoise,
        float tileSize,
        bool hasGrandHall = false,
        (int TileX, int TileY) grandHallBossTile = default,
        (int TileX, int TileY) grandHallChestTile = default)
    {
        const int HalfExtent = CavernPocketPlan.HalfExtent;
        const int GridSize = CavernPocketPlan.GridSize;
        List<CavernPropEntry> props = new(192);
        for (int ly = 2; ly < GridSize - 2; ly++)
        {
            int wy = site.TileY + (ly - HalfExtent);
            for (int lx = 2; lx < GridSize - 2; lx++)
            {
                int idx = (ly * GridSize) + lx;
                if (!walkable[idx])
                {
                    continue;
                }

                // Keep exit ladder landing pad clear.
                int dxCenter = lx - HalfExtent;
                int dyCenter = ly - HalfExtent;
                if ((dxCenter * dxCenter) + (dyCenter * dyCenter) <= 20)
                {
                    continue;
                }

                if (HasAdjacentHeightTransition(heightLevels, lx, ly))
                {
                    continue;
                }

                int wx = site.TileX + (lx - HalfExtent);
                if (hasGrandHall &&
                    (DistSq(wx, wy, grandHallBossTile.TileX, grandHallBossTile.TileY) <= 9 ||
                     DistSq(wx, wy, grandHallChestTile.TileX, grandHallChestTile.TileY) <= 9))
                {
                    continue;
                }

                ulong tileHash = SpatialHash.Hash(pocketSeed, wx, wy);
                DeterministicRandom rng = new(tileHash);
                float roll = rng.NextFloat(0f, 1f);
                float ox = rng.NextFloat(tileSize * 0.28f, tileSize * 0.72f);
                float oy = rng.NextFloat(tileSize * 0.28f, tileSize * 0.72f);
                float px = (wx * tileSize) + ox;
                float py = (wy * tileSize) + oy;
                float scale = rng.NextFloat(0.92f, 1.15f);

                bool isOreSlot = ((wx & 1) == 0) && ((wy & 1) == 0);
                bool nearWall = !CavernTopologyCarver.HasFloorMargin(walkable, lx, ly, margin: 2);
                bool isAlcove = chamberKindAt[idx] == (byte)CavernChamberKind.OreAlcove;
                bool isHallOrGrotto = chamberKindAt[idx] is (byte)CavernChamberKind.GrandHall or (byte)CavernChamberKind.MidGrotto;

                // Eerie soul-fire braziers framing GrandHall & MidGrotto inner perimeters.
                if (isHallOrGrotto &&
                    ((wx & 3) == 0) && ((wy & 3) == 0) &&
                    CavernTopologyCarver.HasFloorMargin(walkable, lx, ly, margin: 1) &&
                    !CavernTopologyCarver.HasFloorMargin(walkable, lx, ly, margin: 3) &&
                    roll < 0.24f)
                {
                    int cx = Chunk2D.ToChunkCoord(wx);
                    int cy = Chunk2D.ToChunkCoord(wy);
                    props.Add(new CavernPropEntry(
                        cx,
                        cy,
                        MapProp.Create(MapPropKind.SoulBrazier, Chunk2D.ToLocalCoord(wx), Chunk2D.ToLocalCoord(wy), px, py, 15f * scale, isSolid: true, 0x2DD4BFFF, 0x1E293BFF, scale)));
                    continue;
                }

                if (isOreSlot)
                {
                    float oreChance = isAlcove ? 0.23f : (nearWall ? 0.17f : 0.075f);
                    if (roll < oreChance)
                    {
                        float mineralRoll = rng.NextFloat(0f, 1f);
                        MapPropKind oreKind = (nearWall && !isAlcove && mineralRoll < 0.22f)
                            ? MapPropKind.StalagmiteSpire
                            : PickCavernMineral(seed, in site, wx, wy, mineralRoll);
                        (uint c1, uint c2, float radius) = GetMineralStyle(oreKind);
                        int cx = Chunk2D.ToChunkCoord(wx);
                        int cy = Chunk2D.ToChunkCoord(wy);
                        props.Add(new CavernPropEntry(
                            cx,
                            cy,
                            MapProp.Create(oreKind, Chunk2D.ToLocalCoord(wx), Chunk2D.ToLocalCoord(wy), px, py, radius * scale, isSolid: true, c1, c2, scale)));
                        continue;
                    }
                }

                // Floor & wall-edge scatter: cobwebs near walls, creepy bone piles, glowing mushrooms, loose stones.
                float floorRoll = rng.NextFloat(0f, 1f);
                float moisture = floorNoise.Evaluate(wx * 0.06f, wy * 0.06f, octaves: 2);
                int scatterCx = Chunk2D.ToChunkCoord(wx);
                int scatterCy = Chunk2D.ToChunkCoord(wy);
                int scatterLx = Chunk2D.ToLocalCoord(wx);
                int scatterLy = Chunk2D.ToLocalCoord(wy);
                if (nearWall && floorRoll < 0.044f)
                {
                    props.Add(new CavernPropEntry(
                        scatterCx,
                        scatterCy,
                        MapProp.Create(MapPropKind.CobwebCluster, scatterLx, scatterLy, px, py, 14f * scale, isSolid: false, 0xCBD5E1FF, 0x64748BFF, scale)));
                }
                else if (floorRoll < (isHallOrGrotto ? 0.068f : 0.056f))
                {
                    props.Add(new CavernPropEntry(
                        scatterCx,
                        scatterCy,
                        MapProp.Create(MapPropKind.BonePile, scatterLx, scatterLy, px, py, 13f * scale, isSolid: false, 0xE2E8F0FF, 0x34D399FF, scale)));
                }
                else if (floorRoll < (moisture > 0.52f ? 0.095f : 0.078f))
                {
                    props.Add(new CavernPropEntry(
                        scatterCx,
                        scatterCy,
                        MapProp.Create(MapPropKind.MushroomCluster, scatterLx, scatterLy, px, py, 13f * scale, isSolid: false, 0x0EA5E9FF, 0xE0F2FEFF, scale)));
                }
                else if (floorRoll < 0.112f)
                {
                    props.Add(new CavernPropEntry(
                        scatterCx,
                        scatterCy,
                        MapProp.Create(MapPropKind.LooseStones, scatterLx, scatterLy, px, py, 12f * scale, isSolid: false, 0x64748BFF, 0x334155FF, scale)));
                }
                else if ((dxCenter * dxCenter) + (dyCenter * dyCenter) > 25)
                {
                    float trapRoll = rng.NextFloat(0f, 1f);
                    if (trapRoll < 0.008f)
                    {
                        props.Add(new CavernPropEntry(
                            scatterCx,
                            scatterCy,
                            MapProp.Create(MapPropKind.FloorSpikeTrap, scatterLx, scatterLy, px, py, 11f, isSolid: false, 0x94A3B8FF, 0x334155FF, 1f)));
                    }
                    else if (trapRoll < 0.015f)
                    {
                        props.Add(new CavernPropEntry(
                            scatterCx,
                            scatterCy,
                            MapProp.Create(MapPropKind.ToxicSporeVent, scatterLx, scatterLy, px, py, 11f, isSolid: false, 0x84CC16FF, 0x365314FF, 1f)));
                    }
                }
            }
        }

        return [.. props];
    }

    private static MapPropKind PickCavernMineral(ulong seed, in CaveEntranceSite site, int wx, int wy, float r)
    {
        if (BiomePropResolver.IsStarfallBand(wx, wy) &&
            (SpatialHash.Hash32(seed, wx, wy, 0x57A2UL) % 10) == 0)
        {
            return MapPropKind.StarfallVein;
        }

        if (site.ZoneTier >= 3)
        {
            return r switch
            {
                < 0.22f => MapPropKind.GoldVein,
                < 0.42f => MapPropKind.SilverVein,
                < 0.60f => MapPropKind.EmberiteVein,
                < 0.76f => MapPropKind.CrystalCluster,
                < 0.88f => MapPropKind.BasaltPillar,
                _ => MapPropKind.Boulder,
            };
        }

        if (site.ZoneTier >= 1)
        {
            bool coldSurface = site.SurfaceBiome is BiomeKind.FrozenTundra or BiomeKind.AlpinePeaks;
            return r switch
            {
                < 0.26f => MapPropKind.IronVein,
                < 0.46f => MapPropKind.CoalDeposit,
                < 0.62f => MapPropKind.SilverVein,
                < 0.74f => MapPropKind.GoldVein,
                < 0.86f => coldSurface ? MapPropKind.GlacialCrystal : MapPropKind.CrystalCluster,
                _ => MapPropKind.Boulder,
            };
        }

        return r switch
        {
            < 0.30f => MapPropKind.CoalDeposit,
            < 0.58f => MapPropKind.CopperVein,
            < 0.78f => MapPropKind.IronVein,
            < 0.86f => MapPropKind.CrystalCluster,
            _ => MapPropKind.Boulder,
        };
    }

    private static (uint Primary, uint Secondary, float Radius) GetMineralStyle(MapPropKind kind) => kind switch
    {
        MapPropKind.CopperVein => (0x78350FFF, 0x2DD4BFFF, 21f),
        MapPropKind.IronVein => (0x334155FF, 0xEA580CFF, 21f),
        MapPropKind.CoalDeposit => (0x18181BFF, 0x3F3F46FF, 21f),
        MapPropKind.SilverVein => (0x475569FF, 0xF1F5F9FF, 21f),
        MapPropKind.GoldVein => (0x1E293BFF, 0xFACC15FF, 21f),
        MapPropKind.CrystalCluster => (0x7E22CEFF, 0xC084FCFF, 23f),
        MapPropKind.GlacialCrystal => (0x0EA5E9FF, 0xE0F2FEFF, 22f),
        MapPropKind.BasaltPillar => (0x09090BFF, 0x27272AFF, 23f),
        MapPropKind.EmberiteVein => (0x1C1917FF, 0xF97316FF, 21f),
        MapPropKind.StarfallVein => (0x2E1065FF, 0xC4B5FDFF, 21f),
        MapPropKind.StalagmiteSpire => (0x475569FF, 0xF43F5EFF, 18f),
        MapPropKind.BonePile => (0xE2E8F0FF, 0x34D399FF, 13f),
        MapPropKind.CobwebCluster => (0xCBD5E1FF, 0x64748BFF, 14f),
        MapPropKind.SoulBrazier => (0x2DD4BFFF, 0x1E293BFF, 15f),
        MapPropKind.None or MapPropKind.OakTree or MapPropKind.PineTree or MapPropKind.SnowPine or MapPropKind.PalmTree
            or MapPropKind.BirchTree or MapPropKind.WillowTree or MapPropKind.DeadTree or MapPropKind.Bush
            or MapPropKind.MushroomCluster or MapPropKind.Cactus or MapPropKind.Boulder or MapPropKind.AncientShrine
            or MapPropKind.AcaciaTree or MapPropKind.CherryBlossomTree or MapPropKind.DryBush or MapPropKind.DuneGrass
            or MapPropKind.LooseStones or MapPropKind.FallenBranch or MapPropKind.FloorSpikeTrap
            or MapPropKind.ToxicSporeVent or _ => (0x64748BFF, 0x334155FF, 20f),
    };

    private static int DistSq(int ax, int ay, int bx, int by)
    {
        int dx = ax - bx;
        int dy = ay - by;
        return (dx * dx) + (dy * dy);
    }

    private static bool HasAdjacentHeightTransition(byte[] heightLevels, int x, int y)
    {
        const int GridSize = CavernPocketPlan.GridSize;
        byte center = heightLevels[(y * GridSize) + x];
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if (dx == 0 && dy == 0)
                {
                    continue;
                }

                if (heightLevels[((y + dy) * GridSize) + x + dx] != center)
                {
                    return true;
                }
            }
        }

        return false;
    }
}
