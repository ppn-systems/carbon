// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Noise;
using Carbon.Maps.Props;
using Carbon.Primitives.Hashing;
using Carbon.Primitives.Math;
using Carbon.Primitives.Random;

namespace Carbon.Maps.Caverns;

/// <summary>
/// Precomputed, 100%-connected multi-chamber subterranean cavern layout around a single <see cref="CaveEntranceSite"/>
/// (ADR-076). Read queries (<see cref="TrySampleTile"/> and <see cref="CopyPropsForChunk"/>) perform zero heap allocations.
/// </summary>
internal sealed class CavernPocketPlan
{
    public const int HalfExtent = 80;
    public const int GridSize = HalfExtent * 2;

    private readonly CaveEntranceSite _site;
    private readonly MapTile[] _tiles;
    private readonly CavernPropEntry[] _props;

    private CavernPocketPlan(CaveEntranceSite site, MapTile[] tiles, CavernPropEntry[] props)
    {
        _site = site;
        _tiles = tiles;
        _props = props;
    }

    public bool TrySampleTile(int worldTileX, int worldTileY, out MapTile tile)
    {
        int lx = worldTileX - _site.TileX + HalfExtent;
        int ly = worldTileY - _site.TileY + HalfExtent;
        if ((uint)lx >= GridSize || (uint)ly >= GridSize)
        {
            tile = default;
            return false;
        }

        tile = _tiles[(ly * GridSize) + lx];
        return true;
    }

    public void CopyPropsForChunk(Chunk2D chunk, int chunkX, int chunkY)
    {
        for (int i = 0; i < _props.Length; i++)
        {
            ref readonly CavernPropEntry entry = ref _props[i];
            if (entry.ChunkX == chunkX && entry.ChunkY == chunkY)
            {
                chunk.AddProp(entry.Prop);
            }
        }
    }

    public static CavernPocketPlan Build(ulong seed, in CaveEntranceSite site, float tileSize)
    {
        ulong pocketSeed = SpatialHash.Hash(seed ^ 0xC47E9A1D5F0B3E21UL, site.CellX, site.CellY);
        DeterministicRandom rng = new(pocketSeed);
        FractalNoise2D wallNoise = new(pocketSeed ^ 0x9E3779B97F4A7C15UL);
        FractalNoise2D floorNoise = new(pocketSeed ^ 0xBF58476D1CE4E5B9UL);

        List<CavernChamber> chambers = BuildChambers(ref rng);
        List<CavernTunnel> tunnels = BuildTunnels(chambers, ref rng);

        bool[] walkable = new bool[GridSize * GridSize];
        byte[] chamberKindAt = new byte[GridSize * GridSize];

        CarveChambersAndTunnels(chambers, tunnels, wallNoise, walkable, chamberKindAt);
        SmoothWalls(walkable);
        EnsureConnectedFromCenter(walkable);

        byte[] heightLevels = BuildHeightLevels(walkable, chamberKindAt, floorNoise);
        MapTile[] tiles = BuildTiles(seed, site, walkable, heightLevels, floorNoise);
        CavernPropEntry[] props = BuildProps(seed, pocketSeed, in site, walkable, heightLevels, chamberKindAt, floorNoise, tileSize);

        return new CavernPocketPlan(site, tiles, props);
    }

    private static List<CavernChamber> BuildChambers(ref DeterministicRandom rng)
    {
        List<CavernChamber> chambers = new(10)
        {
            new(0f, 0f, 8.5f, 8.5f, 1f, 0f, CavernChamberKind.EntranceVestibule),
        };

        int ring1Count = rng.NextInt(3, 5);
        float ring1Offset = rng.NextFloat(0f, MathF.Tau);
        for (int i = 0; i < ring1Count; i++)
        {
            float angle = ring1Offset + (i * (MathF.Tau / ring1Count)) + rng.NextFloat(-0.32f, 0.32f);
            float dist = rng.NextFloat(22f, 34f);
            float rx = rng.NextFloat(8.0f, 12.0f);
            float ry = rng.NextFloat(7.5f, 11.5f);
            float rot = rng.NextFloat(0f, MathF.PI);
            chambers.Add(new CavernChamber(
                DeterministicMath.Cos(angle) * dist,
                DeterministicMath.Sin(angle) * dist,
                rx,
                ry,
                DeterministicMath.Cos(rot),
                DeterministicMath.Sin(rot),
                CavernChamberKind.MidGrotto));
        }

        int ring2Count = rng.NextInt(4, 6);
        float ring2Offset = ring1Offset + (MathF.PI / Math.Max(1, ring2Count));
        for (int i = 0; i < ring2Count; i++)
        {
            float angle = ring2Offset + (i * (MathF.Tau / ring2Count)) + rng.NextFloat(-0.26f, 0.26f);
            float dist = rng.NextFloat(43f, 57f);
            bool isGrand = i == 0 || (ring2Count >= 5 && i == 2);
            float rx = isGrand ? rng.NextFloat(11.5f, 14.5f) : rng.NextFloat(7.5f, 10.5f);
            float ry = isGrand ? rng.NextFloat(10.5f, 13.5f) : rng.NextFloat(7.0f, 10.0f);
            float rot = rng.NextFloat(0f, MathF.PI);
            float cx = Math.Clamp(DeterministicMath.Cos(angle) * dist, -HalfExtent + rx + 6f, HalfExtent - rx - 6f);
            float cy = Math.Clamp(DeterministicMath.Sin(angle) * dist, -HalfExtent + ry + 6f, HalfExtent - ry - 6f);
            CavernChamberKind kind = isGrand ? CavernChamberKind.GrandHall : CavernChamberKind.OreAlcove;
            chambers.Add(new CavernChamber(cx, cy, rx, ry, DeterministicMath.Cos(rot), DeterministicMath.Sin(rot), kind));
        }

        return chambers;
    }

    private static List<CavernTunnel> BuildTunnels(List<CavernChamber> chambers, ref DeterministicRandom rng)
    {
        int n = chambers.Count;
        bool[] connected = new bool[n];
        connected[0] = true;

        List<CavernTunnel> tunnels = new(n + 2);
        HashSet<int> edgeSet = new(n + 2);

        for (int step = 1; step < n; step++)
        {
            int bestFrom = 0;
            int bestTo = 1;
            float bestDistSq = float.MaxValue;
            for (int u = 0; u < n; u++)
            {
                if (!connected[u])
                {
                    continue;
                }

                for (int v = 0; v < n; v++)
                {
                    if (connected[v])
                    {
                        continue;
                    }

                    float dx = chambers[v].LocalX - chambers[u].LocalX;
                    float dy = chambers[v].LocalY - chambers[u].LocalY;
                    float dSq = (dx * dx) + (dy * dy);
                    if (dSq < bestDistSq)
                    {
                        bestDistSq = dSq;
                        bestFrom = u;
                        bestTo = v;
                    }
                }
            }

            connected[bestTo] = true;
            _ = edgeSet.Add(PackEdge(bestFrom, bestTo));
            tunnels.Add(CreateCurvedTunnel(chambers[bestFrom], chambers[bestTo], ref rng));
        }

        // Add up to 2 loop tunnels between nearby chambers so players can loop rather than backtrack.
        int extraLoops = 0;
        for (int u = 1; u < n && extraLoops < 2; u++)
        {
            for (int v = u + 1; v < n && extraLoops < 2; v++)
            {
                int key = PackEdge(u, v);
                if (edgeSet.Contains(key))
                {
                    continue;
                }

                float dx = chambers[v].LocalX - chambers[u].LocalX;
                float dy = chambers[v].LocalY - chambers[u].LocalY;
                if ((dx * dx) + (dy * dy) <= 40f * 40f && rng.NextFloat(0f, 1f) < 0.6f)
                {
                    _ = edgeSet.Add(key);
                    tunnels.Add(CreateCurvedTunnel(chambers[u], chambers[v], ref rng));
                    extraLoops++;
                }
            }
        }

        return tunnels;
    }

    private static CavernTunnel CreateCurvedTunnel(in CavernChamber a, in CavernChamber b, ref DeterministicRandom rng)
    {
        Vector2 start = new(a.LocalX, a.LocalY);
        Vector2 end = new(b.LocalX, b.LocalY);
        Vector2 delta = end - start;
        float len = MathF.Max(1f, delta.Length());
        Vector2 normal = new(-delta.Y / len, delta.X / len);
        float bend = rng.NextFloat(4.5f, 10.5f) * (rng.NextFloat(0f, 1f) < 0.5f ? -1f : 1f);
        Vector2 control = ((start + end) * 0.5f) + (normal * bend);
        float halfWidth = rng.NextFloat(2.9f, 3.8f);
        return new CavernTunnel(start, control, end, halfWidth);
    }

    private static void CarveChambersAndTunnels(
        List<CavernChamber> chambers,
        List<CavernTunnel> tunnels,
        FractalNoise2D wallNoise,
        bool[] walkable,
        byte[] chamberKindAt)
    {
        for (int ly = 2; ly < GridSize - 2; ly++)
        {
            float py = ly - HalfExtent;
            for (int lx = 2; lx < GridSize - 2; lx++)
            {
                float px = lx - HalfExtent;
                float n = (wallNoise.Evaluate(px * 0.08f, py * 0.08f, octaves: 2) - 0.5f) * 2f;

                bool open = false;
                byte kind = (byte)CavernChamberKind.MidGrotto;

                for (int c = 0; c < chambers.Count; c++)
                {
                    CavernChamber ch = chambers[c];
                    float dx = px - ch.LocalX;
                    float dy = py - ch.LocalY;
                    float rx = (dx * ch.CosRot) + (dy * ch.SinRot);
                    float ry = (-dx * ch.SinRot) + (dy * ch.CosRot);
                    float normSq = (rx * rx / (ch.RadiusX * ch.RadiusX)) + (ry * ry / (ch.RadiusY * ch.RadiusY));
                    float rimNoise = ch.Kind == CavernChamberKind.EntranceVestibule ? n * 0.08f : n * 0.22f;
                    float threshold = Math.Max(0.1f, 1.0f + rimNoise);
                    if (normSq <= threshold * threshold)
                    {
                        open = true;
                        kind = (byte)ch.Kind;
                        break;
                    }
                }

                if (!open)
                {
                    for (int t = 0; t < tunnels.Count; t++)
                    {
                        CavernTunnel tun = tunnels[t];
                        float distSq = DistanceSqToQuadraticBezier(new Vector2(px, py), tun.Start, tun.Control, tun.End);
                        float effectiveRadius = tun.HalfWidth + (n * 0.75f);
                        if (distSq <= effectiveRadius * effectiveRadius)
                        {
                            open = true;
                            break;
                        }
                    }
                }

                if (open)
                {
                    int idx = (ly * GridSize) + lx;
                    walkable[idx] = true;
                    chamberKindAt[idx] = kind;
                }
            }
        }
    }

    private static void SmoothWalls(bool[] walkable)
    {
        bool[] scratch = new bool[walkable.Length];
        for (int pass = 0; pass < 2; pass++)
        {
            Array.Copy(walkable, scratch, walkable.Length);
            for (int y = 2; y < GridSize - 2; y++)
            {
                for (int x = 2; x < GridSize - 2; x++)
                {
                    int idx = (y * GridSize) + x;
                    int solidNeighbors =
                        (scratch[idx - 1] ? 0 : 1) +
                        (scratch[idx + 1] ? 0 : 1) +
                        (scratch[idx - GridSize] ? 0 : 1) +
                        (scratch[idx + GridSize] ? 0 : 1);

                    if (!scratch[idx] && solidNeighbors <= 1)
                    {
                        walkable[idx] = true;
                    }
                    else if (scratch[idx] && solidNeighbors >= 3)
                    {
                        walkable[idx] = false;
                    }
                }
            }
        }
    }

    private static void EnsureConnectedFromCenter(bool[] walkable)
    {
        bool[] visited = new bool[walkable.Length];
        int[] queue = new int[walkable.Length];
        int head = 0;
        int tail = 0;

        int startIdx = (HalfExtent * GridSize) + HalfExtent;
        walkable[startIdx] = true;
        visited[startIdx] = true;
        queue[tail++] = startIdx;

        while (head < tail)
        {
            int cur = queue[head++];
            int x = cur % GridSize;
            int y = cur / GridSize;
            TryVisit(x - 1, y);
            TryVisit(x + 1, y);
            TryVisit(x, y - 1);
            TryVisit(x, y + 1);
        }

        for (int i = 0; i < walkable.Length; i++)
        {
            if (walkable[i] && !visited[i])
            {
                walkable[i] = false;
            }
        }

        void TryVisit(int nx, int ny)
        {
            if ((uint)nx >= GridSize || (uint)ny >= GridSize)
            {
                return;
            }

            int nIdx = (ny * GridSize) + nx;
            if (walkable[nIdx] && !visited[nIdx])
            {
                visited[nIdx] = true;
                queue[tail++] = nIdx;
            }
        }
    }

    private static byte[] BuildHeightLevels(bool[] walkable, byte[] chamberKindAt, FractalNoise2D floorNoise)
    {
        byte[] levels = new byte[GridSize * GridSize];
        for (int y = 0; y < GridSize; y++)
        {
            for (int x = 0; x < GridSize; x++)
            {
                int idx = (y * GridSize) + x;
                if (!walkable[idx])
                {
                    levels[idx] = 2;
                    continue;
                }

                if (chamberKindAt[idx] == (byte)CavernChamberKind.GrandHall)
                {
                    int dx = x - HalfExtent;
                    int dy = y - HalfExtent;
                    if ((dx * dx) + (dy * dy) >= 18 * 18 && HasFloorMargin(walkable, x, y, margin: 3))
                    {
                        float terrace = floorNoise.Evaluate(x * 0.11f, y * 0.11f, octaves: 2);
                        if (terrace >= 0.57f)
                        {
                            levels[idx] = 1;
                            continue;
                        }
                    }
                }

                levels[idx] = 0;
            }
        }

        return levels;
    }

    private static MapTile[] BuildTiles(
        ulong seed,
        in CaveEntranceSite site,
        bool[] walkable,
        byte[] heightLevels,
        FractalNoise2D floorNoise)
    {
        MapTile[] tiles = new MapTile[GridSize * GridSize];
        for (int y = 0; y < GridSize; y++)
        {
            int wy = site.TileY + (y - HalfExtent);
            for (int x = 0; x < GridSize; x++)
            {
                int wx = site.TileX + (x - HalfExtent);
                int idx = (y * GridSize) + x;
                bool isSolid = !walkable[idx];
                byte height = heightLevels[idx];
                float detail = floorNoise.Evaluate(wx * 0.15f, wy * 0.15f, octaves: 2);
                byte variant = (byte)(SpatialHash.Hash32(seed, wx, wy, 0xCA7E41UL) & 0xFFU);
                tiles[idx] = new MapTile(
                    BiomeKind.Cavern,
                    Elevation: isSolid ? 0.85f : 0.45f + (height * 0.12f),
                    Temperature: 0.42f,
                    Moisture: Math.Clamp(detail, 0.25f, 0.75f),
                    IsSolid: isSolid,
                    Variant: variant,
                    HeightLevel: height);
            }
        }

        return tiles;
    }

    private static CavernPropEntry[] BuildProps(
        ulong seed,
        ulong pocketSeed,
        in CaveEntranceSite site,
        bool[] walkable,
        byte[] heightLevels,
        byte[] chamberKindAt,
        FractalNoise2D floorNoise,
        float tileSize)
    {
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
                ulong tileHash = SpatialHash.Hash(pocketSeed, wx, wy);
                DeterministicRandom rng = new(tileHash);
                float roll = rng.NextFloat(0f, 1f);
                float ox = rng.NextFloat(tileSize * 0.28f, tileSize * 0.72f);
                float oy = rng.NextFloat(tileSize * 0.28f, tileSize * 0.72f);
                float px = (wx * tileSize) + ox;
                float py = (wy * tileSize) + oy;
                float scale = rng.NextFloat(0.92f, 1.15f);

                bool isOreSlot = ((wx & 1) == 0) && ((wy & 1) == 0);
                bool nearWall = !HasFloorMargin(walkable, lx, ly, margin: 2);
                bool isAlcove = chamberKindAt[idx] == (byte)CavernChamberKind.OreAlcove;
                bool isHallOrGrotto = chamberKindAt[idx] is (byte)CavernChamberKind.GrandHall or (byte)CavernChamberKind.MidGrotto;

                // Eerie soul-fire braziers framing GrandHall & MidGrotto inner perimeters.
                if (isHallOrGrotto &&
                    ((wx & 3) == 0) && ((wy & 3) == 0) &&
                    HasFloorMargin(walkable, lx, ly, margin: 1) &&
                    !HasFloorMargin(walkable, lx, ly, margin: 3) &&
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
            or MapPropKind.LooseStones or MapPropKind.FallenBranch or _ => (0x64748BFF, 0x334155FF, 20f),
    };

    private static bool HasFloorMargin(bool[] walkable, int x, int y, int margin)
    {
        for (int dy = -margin; dy <= margin; dy++)
        {
            int ny = y + dy;
            if ((uint)ny >= GridSize)
            {
                return false;
            }

            for (int dx = -margin; dx <= margin; dx++)
            {
                int nx = x + dx;
                if ((uint)nx >= GridSize || !walkable[(ny * GridSize) + nx])
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static bool HasAdjacentHeightTransition(byte[] heightLevels, int x, int y)
    {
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

    private static float DistanceSqToQuadraticBezier(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        const int Samples = 14;
        float minSq = float.MaxValue;
        for (int i = 0; i <= Samples; i++)
        {
            float t = i / (float)Samples;
            float inv = 1f - t;
            float w0 = inv * inv;
            float w1 = 2f * inv * t;
            float w2 = t * t;
            Vector2 q = (w0 * a) + (w1 * b) + (w2 * c);
            float dSq = Vector2.DistanceSquared(p, q);
            if (dSq < minSq)
            {
                minSq = dSq;
            }
        }

        return minSq;
    }

    private static int PackEdge(int u, int v) => u < v ? (u << 8) | v : (v << 8) | u;
}
