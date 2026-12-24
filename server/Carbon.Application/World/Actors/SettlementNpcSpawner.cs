// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.AI.Threat;
using Carbon.Application.World.Commerce;
using Carbon.Contracts.Entities;
using Carbon.Economy.Auction;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Settlements;
using Carbon.Maps.Streaming;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;
using Carbon.Maps.Settlements.Buildings;
using Carbon.Progression.Actors;

namespace Carbon.Application.World.Actors;

/// <summary>
/// Builds villages and spawns the world's friendly NPCs as chunks come into play (audit SOLID-1, extracted from
/// <see cref="AuthoritativeWorld"/>): per site, the village's real buildings (<see cref="VillageMaterializer"/>,
/// ADR-025) and a guard at the well plus the blacksmith at the smithy's forge; a harbour master, shrine keeper or guard
/// at other settlements. Each site is populated once.
/// <see cref="SpawnActor"/> creates the replicated entity (collider, AI brain, health, threat table for monsters) and
/// registers its <see cref="NpcActorProfile"/>. Called only under the world lock.
/// </summary>
internal sealed partial class SettlementNpcSpawner
{
    private static readonly (int X, int Y) s_towerKeeperTile = (-8, -6);
    private static readonly (int X, int Y) s_riftKeeperTile = (8, -6);

    private readonly WorldSimulation _simulation;
    private readonly ChunkWorld2D _chunkWorld;
    private readonly Dictionary<ulong, NpcActorProfile> _actors;
    private readonly Func<ulong> _allocateNetworkId;
    private readonly float _tileSize;
    private readonly int _tickRate;
    private readonly float _defaultRadius;
    private readonly uint _playerLayer;
    private readonly uint _monsterLayer;
    private readonly uint _npcLayer;
    private readonly HashSet<long> _populatedChunks = new();
    private readonly HashSet<long> _populatedSites = new();
    private readonly HashSet<long> _builtSites = new();
    private readonly VillageMaterializer? _villages;
    private readonly ISet<long>? _dirtyChunks;
    private readonly NpcCatalog _npcs;
    private readonly Func<int, int, VillageBuildingRole, int, int, int, bool>? _onVillageChestPlaced;
    private bool _skyhavenHubSpawned;
    private readonly List<Entity> _villagers = new();

    /// <summary>Initializes a new instance of the <see cref="SettlementNpcSpawner"/> class.</summary>
    public SettlementNpcSpawner(
        WorldSimulation simulation,
        ChunkWorld2D chunkWorld,
        Dictionary<ulong, NpcActorProfile> actors,
        Func<ulong> allocateNetworkId,
        float tileSize,
        int tickRate,
        float defaultRadius,
        uint playerLayer,
        uint monsterLayer,
        uint npcLayer,
        VillageMaterializer? villages = null,
        ISet<long>? dirtyChunks = null,
        NpcCatalog? npcs = null,
        Func<int, int, VillageBuildingRole, int, int, int, bool>? onVillageChestPlaced = null)
    {
        _villages = villages;
        _dirtyChunks = dirtyChunks;
        _npcs = npcs ?? NpcCatalog.Embedded;
        _onVillageChestPlaced = onVillageChestPlaced;
        _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
        _chunkWorld = chunkWorld ?? throw new ArgumentNullException(nameof(chunkWorld));
        _actors = actors ?? throw new ArgumentNullException(nameof(actors));
        _allocateNetworkId = allocateNetworkId ?? throw new ArgumentNullException(nameof(allocateNetworkId));
        _tileSize = tileSize;
        _tickRate = tickRate;
        _defaultRadius = defaultRadius;
        _playerLayer = playerLayer;
        _monsterLayer = monsterLayer;
        _npcLayer = npcLayer;

        // ALLOC-7: a chunk's entry ends with the chunk. When it streams in again, PopulateAround revisits it; the site sets
        // below still hold every site populated or built, so nothing is spawned or built twice.
        _chunkWorld.ChunkEvicted += this.OnChunkEvicted;
    }

    /// <summary>Gets the number of resident chunks already populated.</summary>
    public int PopulatedChunkCount => _populatedChunks.Count;

    /// <summary>
    /// Builds the village of the site owning a chunk, once per site. Called before a chunk's delta is served and when
    /// chunks come into play, so no client ever sees a village chunk before its buildings exist.
    /// </summary>
    /// <param name="chunkX">Chunk X.</param>
    /// <param name="chunkY">Chunk Y.</param>
    public void EnsureVillageBuilt(int chunkX, int chunkY)
    {
        if (_villages is null)
        {
            return;
        }

        (int sx, int sy) = VillageMaterializer.SiteOfChunk(chunkX, chunkY);
        if (_builtSites.Add(Chunk2D.PackKey(sx, sy)))
        {
            int seededInSite = 0;
            _ = _villages.Materialize(
                sx,
                sy,
                _dirtyChunks,
                _onVillageChestPlaced is null
                    ? null
                    : (tx, ty, role) =>
                    {
                        if (_onVillageChestPlaced(tx, ty, role, sx, sy, seededInSite))
                        {
                            seededInSite++;
                        }
                    });
        }
    }

    /// <summary>Spawns Skyhaven's permanent hub NPCs from <c>skyhaven.json</c> (ADR-050).</summary>
    public void SpawnSkyhavenHub()
    {
        if (_skyhavenHubSpawned)
        {
            return;
        }

        _skyhavenHubSpawned = true;
        PointOfInterest anchor = new(PointOfInterestKind.RiverVillage, 0, 0, 0, 0, 0);
        IReadOnlyList<Carbon.Maps.Worlds.HandCraftedNpcPlacement> npcs = Carbon.Maps.Worlds.HandCraftedMapCatalog.Skyhaven.Npcs;

        for (int i = 0; i < npcs.Count; i++)
        {
            Carbon.Maps.Worlds.HandCraftedNpcPlacement npc = npcs[i];
            if (!string.IsNullOrEmpty(npc.TraderProfileId))
            {
                this.SpawnSkyhavenTrader(npc.ArchetypeId, npc.TraderProfileId, npc.TileX, npc.TileY, anchor, (VillageBuildingRole)npc.RoleIndex);
            }
            else
            {
                NpcArchetypeSpec spec = _npcs.GetSpec(npc.ArchetypeId);
                _ = this.SpawnActor(new NpcActorProfile(
                    EntityKind.Npc,
                    spec.ArchetypeId,
                    spec.Name,
                    spec.Level,
                    this.TileCenter(npc.TileX, npc.TileY),
                    200f,
                    70f,
                    spec.Radius,
                    0f,
                    0U,
                    0U,
                    PatrolRadius: 8f));
            }
        }

        this.SpawnAuctioneer();
        this.SpawnTowerKeeper();
        this.SpawnRiftKeeper();
    }

    /// <summary>
    /// Spawns the Tower Keeper beside the plaza (ADR-095 D1): the first standable tile around <see cref="s_towerKeeperTile"/>.
    /// </summary>
    private void SpawnTowerKeeper()
    {
        if (!this.TryFindAdjacentStandableTile(s_towerKeeperTile.X, s_towerKeeperTile.Y, out int tx, out int ty))
        {
            return;
        }

        NpcArchetypeSpec spec = _npcs.GetSpec(WorldActorCatalog.TowerKeeper);
        _ = this.SpawnActor(new NpcActorProfile(
            EntityKind.Npc,
            spec.ArchetypeId,
            spec.Name,
            spec.Level,
            this.TileCenter(tx, ty),
            200f,
            40f,
            spec.Radius,
            0f,
            0U,
            0U,
            PatrolRadius: 0f));
    }

    /// <summary>
    /// Spawns the Rift Keeper beside the plaza (ADR-106 D1): the first standable tile around <see cref="s_riftKeeperTile"/>.
    /// </summary>
    private void SpawnRiftKeeper()
    {
        if (!this.TryFindAdjacentStandableTile(s_riftKeeperTile.X, s_riftKeeperTile.Y, out int tx, out int ty))
        {
            return;
        }

        NpcArchetypeSpec spec = _npcs.GetSpec(WorldActorCatalog.RiftKeeper);
        _ = this.SpawnActor(new NpcActorProfile(
            EntityKind.Npc,
            spec.ArchetypeId,
            spec.Name,
            spec.Level,
            this.TileCenter(tx, ty),
            200f,
            40f,
            spec.Radius,
            0f,
            0U,
            0U,
            PatrolRadius: 0f));
    }

    // Placed from code, not skyhaven.json (ADR-086 D2): the tile is AuctionSite's. It does not patrol, so reach is stable.
    private void SpawnAuctioneer()
    {
        NpcArchetypeSpec spec = _npcs.GetSpec(WorldActorCatalog.Auctioneer);
        _ = this.SpawnActor(new NpcActorProfile(
            EntityKind.Npc,
            spec.ArchetypeId,
            spec.Name,
            spec.Level,
            this.TileCenter(AuctionSite.TileX, AuctionSite.TileY),
            200f,
            0f,
            spec.Radius,
            0f,
            0U,
            0U,
            PatrolRadius: 0f));
    }

    private void SpawnSkyhavenTrader(
        ushort archetype,
        string profile,
        int tileX,
        int tileY,
        in PointOfInterest anchor,
        VillageBuildingRole role)
    {
        NpcArchetypeSpec spec = _npcs.GetSpec(archetype);
        _ = this.SpawnActor(new NpcActorProfile(
            EntityKind.Npc,
            spec.ArchetypeId,
            spec.Name,
            spec.Level,
            this.TileCenter(tileX, tileY),
            200f,
            40f,
            spec.Radius,
            0f,
            0U,
            0U,
            PatrolRadius: 6f,
            TraderProfileId: profile,
            TraderKey: TraderKeyOf(in anchor, role),
            TraderStyle: (byte)VillageStyle.Temperate));
    }

    public void PopulateAround(Vector2 worldCenter, int radius)
    {
        int centerCx = Chunk2D.ToChunkCoord((int)MathF.Floor(worldCenter.X / _tileSize));
        int centerCy = Chunk2D.ToChunkCoord((int)MathF.Floor(worldCenter.Y / _tileSize));

        for (int dy = -radius; dy <= radius; dy++)
        {
            for (int dx = -radius; dx <= radius; dx++)
            {
                int cx = centerCx + dx;
                int cy = centerCy + dy;
                long key = Chunk2D.PackKey(cx, cy);
                // Only a resident chunk is recorded: its eviction removes it again (ALLOC-7).
                if (!_chunkWorld.TryGetChunk(cx, cy, out Chunk2D? chunk) || chunk is null || !_populatedChunks.Add(key))
                {
                    continue;
                }

                this.EnsureVillageBuilt(cx, cy);

                // Spawn friendly settlement NPCs once per point of interest (a POI is listed by every chunk it reaches).
                for (int i = 0; i < chunk.PointsOfInterest.Count; i++)
                {
                    PointOfInterest poi = chunk.PointsOfInterest[i];
                    if (_populatedSites.Add(Chunk2D.PackKey(poi.TileX, poi.TileY)))
                    {
                        this.SpawnSettlementNpcs(in poi);
                    }
                }
            }
        }
    }

    /// <summary>
    /// Puts to rest the villagers whose chunk is not loaded, and wakes the others. A village is populated once and its
    /// people stay, so without this each one ever visited would walk ground that is generated anew for every step.
    /// </summary>
    public void RestUnloadedVillagers()
    {
        EntityRegistry entities = _simulation.Entities;
        for (int i = _villagers.Count - 1; i >= 0; i--)
        {
            Entity villager = _villagers[i];
            if (!entities.IsAlive(villager) || !entities.HasTransform(villager))
            {
                _villagers.RemoveAt(i);
                continue;
            }

            Vector2 position = entities.GetTransform(villager).Position;
            bool loaded = _chunkWorld.TryGetChunk(
                Chunk2D.ToChunkCoord((int)MathF.Floor(position.X / _tileSize)),
                Chunk2D.ToChunkCoord((int)MathF.Floor(position.Y / _tileSize)),
                out _);
            if (loaded == !entities.HasComponent<Dormant>(villager))
            {
                continue;
            }

            if (loaded)
            {
                _ = entities.RemoveComponent<Dormant>(villager);
                continue;
            }

            entities.SetComponent(villager, default(Dormant));
            if (entities.HasVelocity(villager) && entities.GetVelocity(villager).Linear != Vector2.Zero)
            {
                entities.GetVelocity(villager).Linear = Vector2.Zero;
                _simulation.MarkDirty(villager, EntityDirtyMask.Velocity);
            }
        }
    }

    private void OnChunkEvicted(long chunkKey) => _ = _populatedChunks.Remove(chunkKey);

    private void SpawnSettlementNpcs(in PointOfInterest poi)
    {
        if (poi.Type is not (PointOfInterestKind.RiverVillage or
            PointOfInterestKind.MountainShrine or
            PointOfInterestKind.DesertVillage or
            PointOfInterestKind.SnowVillage or
            PointOfInterestKind.SwampVillage))
        {
            return;
        }

        VillageBuildingRole anchorRole = poi.Type == PointOfInterestKind.MountainShrine
            ? VillageBuildingRole.Shrine
            : VillageBuildingRole.Plaza;
        (int npcTx, int npcTy) = poi.Type == PointOfInterestKind.MountainShrine
            ? (poi.TileX + 1, poi.TileY + 1)
            : (poi.TileX, poi.TileY);
        if (this.TryFindNpcTile(in poi, anchorRole, out int resolvedX, out int resolvedY))
        {
            npcTx = resolvedX;
            npcTy = resolvedY;
        }

        if (this.IsStandable(npcTx, npcTy))
        {
            ushort npcArchetype = poi.Type == PointOfInterestKind.MountainShrine
                ? WorldActorCatalog.ShrineKeeper
                : WorldActorCatalog.VillageGuard;
            NpcArchetypeSpec npcSpec = _npcs.GetSpec(npcArchetype);
            _ = this.SpawnActor(new NpcActorProfile(
                EntityKind.Npc,
                npcSpec.ArchetypeId,
                npcSpec.Name,
                npcSpec.Level,
                this.TileCenter(npcTx, npcTy),
                200f,
                70f,
                npcSpec.Radius,
                0f,
                0U,
                0U));
        }

        if (!IsVillage(poi.Type))
        {
            return;
        }

        // The blacksmith works at the smithy's forge; without a smithy (cramped site) he stands at the plaza edge.
        (int smithTx, int smithTy) = (poi.TileX - 1, poi.TileY + 1);
        float patrol = 64f;
        if (this.TryFindNpcTile(in poi, VillageBuildingRole.Smithy, out int sTx, out int sTy))
        {
            (smithTx, smithTy) = (sTx, sTy);
            patrol = 12f;
        }

        this.SpawnTrader(in poi, VillageBuildingRole.Stall, WorldActorCatalog.VillageMerchant, "merchant");
        this.SpawnTrader(in poi, VillageBuildingRole.Store, WorldActorCatalog.GeneralTrader, "general");
        this.SpawnTrader(in poi, VillageBuildingRole.OreExchange, WorldActorCatalog.OreBroker, TradeService.OreBrokerProfile);
        this.SpawnTrader(in poi, VillageBuildingRole.FoodMarket, WorldActorCatalog.Provisioner, TradeService.ProvisionerProfile);
        this.SpawnPlazaScrollMerchant(in poi, npcTx, npcTy);
        this.SpawnPlazaFortuneTeller(in poi, npcTx, npcTy);

        if (this.IsStandable(smithTx, smithTy))
        {
            NpcArchetypeSpec vSmith = _npcs.GetSpec(WorldActorCatalog.MasterBlacksmith);
            _ = this.SpawnActor(new NpcActorProfile(
                EntityKind.Npc,
                vSmith.ArchetypeId,
                vSmith.Name,
                vSmith.Level,
                this.TileCenter(smithTx, smithTy),
                250f,
                45f,
                vSmith.Radius,
                0f,
                0U,
                0U,
                PatrolRadius: patrol,
                TraderProfileId: TradeService.BlacksmithProfile,
                TraderKey: TraderKeyOf(in poi, VillageBuildingRole.Smithy),
                TraderStyle: StyleOf(poi.Type)));
        }
    }

    /// <summary>
    /// Gets the stable key of a village trader (ADR-025): a mix of the village centre and the building role. It seeds
    /// the trader's stock and restock jitter, and keys its persisted sales, so it never changes for a given world.
    /// </summary>
    public static ulong TraderKeyOf(in PointOfInterest poi, VillageBuildingRole role) => TraderKeyOf(poi.TileX, poi.TileY, role);

    /// <summary>Gets the stable key of a trader whose post is anchored at a tile (a village centre, the sanctuary).</summary>
    public static ulong TraderKeyOf(int tileX, int tileY, VillageBuildingRole role)
    {
        ulong x = ((ulong)(uint)tileX << 32) | (uint)tileY;
        x ^= ((ulong)role + 1UL) * 0x9E3779B97F4A7C15UL;
        x = (x ^ (x >> 30)) * 0xBF58476D1CE4E5B9UL;
        x = (x ^ (x >> 27)) * 0x94D049BB133111EBUL;
        return x ^ (x >> 31);
    }

    /// <summary>Gets the village style index (<see cref="VillageStyle"/>) of a village type.</summary>
    public static byte StyleOf(PointOfInterestKind type) => type switch
    {
        PointOfInterestKind.DesertVillage => (byte)VillageStyle.Desert,
        PointOfInterestKind.SnowVillage => (byte)VillageStyle.Snow,
        PointOfInterestKind.SwampVillage => (byte)VillageStyle.Swamp,
        PointOfInterestKind.RiverVillage or PointOfInterestKind.MountainShrine or PointOfInterestKind.None or _ => (byte)VillageStyle.Temperate,
    };

    // A trader stands at its building's NPC spot (behind the market stall, at the store counter) and barely moves.
    private void SpawnTrader(in PointOfInterest poi, VillageBuildingRole role, ushort archetype, string profile)
    {
        if (!this.TryFindNpcTile(in poi, role, out int tx, out int ty) || !this.IsStandable(tx, ty))
        {
            return;
        }

        NpcArchetypeSpec spec = _npcs.GetSpec(archetype);
        _ = this.SpawnActor(new NpcActorProfile(
            EntityKind.Npc,
            spec.ArchetypeId,
            spec.Name,
            spec.Level,
            this.TileCenter(tx, ty),
            180f,
            40f,
            spec.Radius,
            0f,
            0U,
            0U,
            PatrolRadius: 6f,
            TraderProfileId: profile,
            TraderKey: TraderKeyOf(in poi, role),
            TraderStyle: StyleOf(poi.Type)));
    }

    private void SpawnPlazaScrollMerchant(in PointOfInterest poi, int guardTx, int guardTy)
    {
        if (!this.TryFindAdjacentStandableTile(guardTx, guardTy, out int sx, out int sy))
        {
            return;
        }

        NpcArchetypeSpec spec = _npcs.GetSpec(WorldActorCatalog.ScrollMerchant);
        _ = this.SpawnActor(new NpcActorProfile(
            EntityKind.Npc,
            spec.ArchetypeId,
            spec.Name,
            spec.Level,
            this.TileCenter(sx, sy),
            200f,
            40f,
            spec.Radius,
            0f,
            0U,
            0U,
            PatrolRadius: 6f,
            TraderProfileId: TradeService.ScrollMerchantProfile,
            TraderKey: TraderKeyOf(in poi, (VillageBuildingRole)8),
            TraderStyle: StyleOf(poi.Type)));
    }

    private void SpawnPlazaFortuneTeller(in PointOfInterest poi, int guardTx, int guardTy)
    {
        _ = poi;
        if (!this.TryFindAdjacentStandableTile(guardTx, guardTy, out int fx, out int fy))
        {
            return;
        }

        NpcArchetypeSpec spec = _npcs.GetSpec(WorldActorCatalog.FortuneTeller);
        _ = this.SpawnActor(new NpcActorProfile(
            EntityKind.Npc,
            spec.ArchetypeId,
            spec.Name,
            spec.Level,
            this.TileCenter(fx, fy),
            200f,
            40f,
            spec.Radius,
            0f,
            0U,
            0U,
            PatrolRadius: 6f));
    }

    private bool TryFindAdjacentStandableTile(int centerTx, int centerTy, out int tx, out int ty)
    {
        for (int radius = 2; radius <= 5; radius++)
        {
            for (int dy = -radius; dy <= radius; dy++)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != radius)
                    {
                        continue;
                    }

                    int cx = centerTx + dx;
                    int cy = centerTy + dy;
                    if (!this.IsStandable(cx, cy))
                    {
                        continue;
                    }

                    Vector2 center = this.TileCenter(cx, cy);
                    bool occupied = false;
                    foreach (NpcActorProfile existing in _actors.Values)
                    {
                        if (Vector2.DistanceSquared(existing.HomePos, center) < (_tileSize * _tileSize * 0.8f))
                        {
                            occupied = true;
                            break;
                        }
                    }

                    if (!occupied)
                    {
                        tx = cx;
                        ty = cy;
                        return true;
                    }
                }
            }
        }

        tx = 0;
        ty = 0;
        return false;
    }

    /// <summary>Finds the NPC spot of the first plot with <paramref name="role"/> in the village of <paramref name="poi"/>.</summary>
    public bool TryFindNpcTile(in PointOfInterest poi, VillageBuildingRole role, out int tileX, out int tileY)
    {
        tileX = 0;
        tileY = 0;
        if (_villages is null)
        {
            return false;
        }

        (int sx, int sy) = VillageMaterializer.SiteOfChunk(Chunk2D.ToChunkCoord(poi.TileX), Chunk2D.ToChunkCoord(poi.TileY));
        ReadOnlySpan<VillagePlot> plots = _villages.PlotsOf(sx, sy);
        for (int i = 0; i < plots.Length; i++)
        {
            if (plots[i].Role == role && VillageBlueprint.TryGetNpcTile(plots[i], out tileX, out tileY))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsVillage(PointOfInterestKind type) =>
        type is PointOfInterestKind.RiverVillage or PointOfInterestKind.DesertVillage or PointOfInterestKind.SnowVillage or PointOfInterestKind.SwampVillage;

    private bool IsStandable(int tileX, int tileY)
    {
        MapTile tile = _chunkWorld.GetTileAtWorld(tileX, tileY);
        return !tile.IsSolid &&
            tile.Biome is not (BiomeKind.ShallowWater or BiomeKind.DeepOcean) &&
            !_chunkWorld.HasSolidPropAt(tileX, tileY) &&
            !_chunkWorld.Buildings.IsSolidAt(tileX, tileY);
    }

    private Vector2 TileCenter(int tileX, int tileY) => new((tileX + 0.5f) * _tileSize, (tileY + 0.5f) * _tileSize);

    public ulong SpawnActor(in NpcActorProfile meta)
    {
        ulong netId = _allocateNetworkId();
        float radius = meta.Radius > 0f ? meta.Radius : _defaultRadius;
        Entity entity = _simulation.SpawnNetworkEntity(netId, meta.HomePos, radius);
        uint layer = meta.Kind == EntityKind.Monster ? _monsterLayer : _npcLayer;
        _simulation.Entities.SetCollider(entity, new Collider2D(ColliderKind.Circle, radius, default, false, layer, uint.MaxValue));
        _simulation.Entities.SetVelocity(entity, new Velocity2D(0f, 0f, 5f));
        _simulation.Entities.SetHealth(entity, new HealthComponent(meta.MaxHealth, meta.MaxHealth));

        float aggro = meta.Kind == EntityKind.Monster ? MathF.Max(192f, meta.AttackRange + 48f) : 0f;
        float attackRange = meta.Kind == EntityKind.Monster ? MathF.Max(36f, meta.AttackRange) : 0f;
        uint targetMask = meta.Kind == EntityKind.Monster ? _playerLayer : 0U;
        AiBrainComponent brain = new(
            AiState.Patrol,
            meta.HomePos,
            aggro,
            attackRange,
            LeashRadius: 384f,
            meta.MoveSpeed,
            TargetLayerMask: targetMask,
            AttackCooldownTicks: (uint)Math.Max(15, _tickRate),
            PatrolRadius: meta.Kind == EntityKind.Monster ? 96f : meta.PatrolRadius,
            WindupTicks: meta.WindupTicks);
        _simulation.Entities.SetComponent(entity, in brain);

        if (meta.Kind == EntityKind.Monster)
        {
            _ = _simulation.Entities.GetAttachmentStore<ThreatTable>().GetOrAdd(entity, static () => new ThreatTable());
        }

        if (meta.Kind == EntityKind.Npc)
        {
            _villagers.Add(entity);
        }

        _actors[netId] = meta;
        return netId;
    }
}
