// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Social;
using Carbon.Economy.Trading;
using Carbon.Maps.Data;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Settlements.Buildings;
using Carbon.Primitives.Random;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Commerce;

/// <summary>
/// The wandering trader of the Overworld (ADR-089): once a second it looks at the villages within notice range of each
/// player, tells each player once that the trader is there and once that the trader is about to leave, and adds or removes
/// the trader at the village. Village sites are cached and resolved a few at a time, so a tick between visits allocates
/// nothing and nothing walks the whole map. Call under the world lock.
/// </summary>
internal sealed class WanderingTraderService
{
    /// <summary>Tiles from the village centre within which players are told (ADR-089 D3).</summary>
    public const int NoticeRadiusTiles = 400;

    /// <summary>Most village sites resolved for the first time in one update.</summary>
    private const int SiteBudget = 4;

    private readonly GameplayKey _key;
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly SettlementNpcSpawner _spawner;
    private readonly Dictionary<ulong, NpcActorProfile> _actors;
    private readonly PointOfInterestResolver? _landmarks;
    private readonly WorldTables _tables;
    private readonly OutboundTickBuffer _outbound;
    private readonly TimeProvider _time;
    private readonly float _tileSize;

    private readonly Dictionary<long, Village?> _sites = new();
    private readonly List<Village> _present = new(4);

    public WanderingTraderService(
        GameplayKey key,
        PlayerRegistry players,
        WorldSimulation simulation,
        SettlementNpcSpawner spawner,
        Dictionary<ulong, NpcActorProfile> actors,
        PointOfInterestResolver? landmarks,
        WorldTables tables,
        OutboundTickBuffer outbound,
        TimeProvider time,
        float tileSize)
    {
        _key = key;
        _players = players;
        _simulation = simulation;
        _spawner = spawner;
        _actors = actors;
        _landmarks = landmarks;
        _tables = tables;
        _outbound = outbound;
        _time = time;
        _tileSize = tileSize;
    }

    /// <summary>Gets the stable trader key of a village's wandering trader (its schedule, stock and sales).</summary>
    public static ulong KeyOf(in PointOfInterest poi) => SettlementNpcSpawner.TraderKeyOf(in poi, (VillageBuildingRole)32);

    /// <summary>Removes departed traders, then notifies and spawns around every player. Run about once a second.</summary>
    public void UpdateLocked(ulong tick)
    {
        if (_landmarks is null || _tables.Economy?.Traders is not { } traders ||
            !traders.TryGet(WanderingSchedule.ProfileId, out TraderProfile profile) ||
            profile.RestockSeconds < WanderingSchedule.VisitSeconds)
        {
            return;
        }

        long now = _time.GetUtcNow().ToUnixTimeSeconds();
        this.RemoveDeparted(now);

        long window = now / profile.RestockSeconds;
        int budget = SiteBudget;
        foreach (KeyValuePair<ulong, PlayerState> kvp in _players)
        {
            PlayerState state = kvp.Value;
            if (!_simulation.Entities.IsAlive(state.Entity) || !_simulation.Entities.HasTransform(state.Entity))
            {
                continue;
            }

            Vector2 tile = _simulation.Entities.GetTransform(state.Entity).Position / _tileSize;
            int minX = SiteOf(tile.X - NoticeRadiusTiles);
            int maxX = SiteOf(tile.X + NoticeRadiusTiles);
            int minY = SiteOf(tile.Y - NoticeRadiusTiles);
            int maxY = SiteOf(tile.Y + NoticeRadiusTiles);
            for (int sy = minY; sy <= maxY; sy++)
            {
                for (int sx = minX; sx <= maxX; sx++)
                {
                    if (this.VillageAt(sx, sy, ref budget) is not { } village ||
                        Vector2.DistanceSquared(tile, village.Center) > NoticeRadiusTiles * (float)NoticeRadiusTiles)
                    {
                        continue;
                    }

                    this.VisitFor(village, window, profile.RestockSeconds);
                    if (!village.IsPresent(now))
                    {
                        continue;
                    }

                    this.Notify(village, state, now, tick);
                    if (village.NetworkId == 0UL)
                    {
                        village.NetworkId = _spawner.TrySpawnWanderer(village.Poi, village.Key, village.DepartsAt);
                        if (village.NetworkId != 0UL)
                        {
                            _present.Add(village);
                        }
                    }
                }
            }
        }
    }

    private static int SiteOf(float tile) => (int)MathF.Floor(tile / PointOfInterestResolver.SiteSize);

    private Village? VillageAt(int siteX, int siteY, ref int budget)
    {
        long site = Chunk2D.PackKey(siteX, siteY);
        if (_sites.TryGetValue(site, out Village? village) || budget == 0)
        {
            return village;
        }

        budget--;
        PointOfInterest poi = _landmarks!.GetSite(siteX, siteY);
        village = poi.Type is PointOfInterestKind.RiverVillage or PointOfInterestKind.DesertVillage or
            PointOfInterestKind.SnowVillage or PointOfInterestKind.SwampVillage
            ? new Village(poi, KeyOf(in poi))
            : null;
        _sites[site] = village;
        return village;
    }

    private void VisitFor(Village village, long window, int windowSeconds)
    {
        if (village.Window == window)
        {
            return;
        }

        village.Window = window;
        village.Told.Clear();
        village.Warned.Clear();
        village.HasVisit = WanderingSchedule.TryGetVisit(_key, village.Key, window, windowSeconds, out long arrivesAt);
        village.ArrivesAt = arrivesAt;
    }

    // One notice at a time (ADR-089 D3): whoever first comes in the last minutes hears only that the trader is leaving.
    private void Notify(Village village, PlayerState state, long now, ulong tick)
    {
        Guid character = state.SourceCharacter.Id;
        long left = village.DepartsAt - now;
        if (left > WanderingSchedule.WarningSeconds)
        {
            if (village.Told.Add(character))
            {
                this.Queue(state.Session.ConnectionId, SystemNoticeKind.WanderingTraderArrived, village.Args, tick);
            }
        }
        else if (village.Warned.Add(character))
        {
            this.Queue(state.Session.ConnectionId, SystemNoticeKind.WanderingTraderLeaving, [.. village.Args, MinutesLeft(left)], tick);
        }
    }

    // Whole minutes, rounded up as the world boss counts them; "0" stands for less than one.
    private static string MinutesLeft(long seconds) => (seconds < 60L ? 0L : (seconds + 59L) / 60L).ToString(CultureInfo.InvariantCulture);

    private void Queue(ulong connectionId, SystemNoticeKind kind, string[] args, ulong tick)
    {
        int offset = _outbound.Pending.Recipients.Count;
        _outbound.Pending.Recipients.Add(connectionId);
        _outbound.Pending.SystemNotices.Add(new OutboundSystemNotice(offset, 1, kind, args, tick));
    }

    private void RemoveDeparted(long now)
    {
        for (int i = _present.Count - 1; i >= 0; i--)
        {
            Village village = _present[i];
            if (village.IsPresent(now))
            {
                continue;
            }

            if (_simulation.TryGetEntityByNetworkId(village.NetworkId, out Entity npc))
            {
                _simulation.DespawnEntity(npc);
            }

            _ = _actors.Remove(village.NetworkId);
            village.NetworkId = 0UL;
            _present.RemoveAt(i);
        }
    }

    private sealed class Village(PointOfInterest poi, ulong key)
    {
        public PointOfInterest Poi { get; } = poi;

        public ulong Key { get; } = key;

        public Vector2 Center { get; } = new(poi.TileX, poi.TileY);

        public string[] Args { get; } =
            [poi.TileX.ToString(CultureInfo.InvariantCulture), poi.TileY.ToString(CultureInfo.InvariantCulture)];

        public HashSet<Guid> Told { get; } = [];

        public HashSet<Guid> Warned { get; } = [];

        public long Window { get; set; } = long.MinValue;

        public bool HasVisit { get; set; }

        public long ArrivesAt { get; set; }

        public long DepartsAt => this.ArrivesAt + WanderingSchedule.VisitSeconds;

        public ulong NetworkId { get; set; }

        public bool IsPresent(long now) => this.HasVisit && now >= this.ArrivesAt && now < this.DepartsAt;
    }
}
