// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.Social.Guilds;
using Carbon.Application.Data.Stores.Social;
using Carbon.Application.World.Arenas;
using Carbon.Application.World.Core.Spatial;
using Carbon.Application.World.Quests;
using Carbon.Application.World.Rift;
using Carbon.Application.World.Rift.Offers;
using Carbon.Application.World.Tower;
using Carbon.Application.World.War;
using Carbon.Application.World.War.Arena;
using Carbon.Application.World.War.Diplomacy;
using Carbon.Maps.Worlds;
using Carbon.Progression.Quests;

namespace Carbon.Application.World;

/// <summary>Ties the tower, the rift and the guild war to the worlds: who leads there, who comes back, whose bests they are.</summary>
internal sealed class WorldArenas : IStoredBests
{
    private readonly WorldSet _worlds;
    private readonly WorldSessions _sessions;
    private readonly WorldTransfers _transfers;
    private readonly AuthoritativeWorld? _tower;
    private readonly AuthoritativeWorld? _rift;
    private readonly RiftOfferService? _riftOffers;
    private readonly RiftOfferSteps? _riftOfferSteps;
    private readonly TowerEntryService? _towerEntry;
    private AuthoritativeWorld? _war;

    /// <param name="worlds">The worlds to tie.</param>
    /// <param name="sessions">Who plays where.</param>
    /// <param name="transfers">The moves between worlds.</param>
    /// <param name="ways">Gets the ways back from the arena worlds; the sessions ask them who still has a place.</param>
    public WorldArenas(WorldSet worlds, WorldSessions sessions, WorldTransfers transfers, List<ArenaReturn> ways)
    {
        _worlds = worlds;
        _sessions = sessions;
        _transfers = transfers;
        for (int i = 0; i < worlds.All.Count; i++)
        {
            AuthoritativeWorld world = worlds.All[i];
            if (world.IsTowerWorld)
            {
                _tower = world;
                this.AttachWayBack(world, WorldTransferPurpose.Tower, world.Features.TowerAdmission!.HasTowerRun, ways);
            }
            else if (world.IsRiftWorld)
            {
                _rift = world;
                this.AttachWayBack(world, WorldTransferPurpose.Rift, world.Features.RiftAdmission!.HasRiftMember, ways);
            }
        }

        if (_rift is not null)
        {
            (_riftOffers, _riftOfferSteps) = _rift.Features.RiftOffers!.Make(
                transfers, worlds.Default.Features.RiftDesk, worlds.DefaultWorldId, worlds.Doors);
        }

        if (_tower is not null)
        {
            _towerEntry = new TowerEntryService(
                transfers,
                new ArenaEntry(transfers, _tower.WorldId, WorldTransferPurpose.Tower, worlds.Logger),
                worlds.ByWorldId(static world => true, static world => world.Features.TowerKeeper),
                _tower.WorldId,
                _tower.Features.TowerAdmission!,
                worlds.Doors);
        }
    }

    /// <summary>Gets what players ask of the party rift.</summary>
    public RiftRequests Rift => new(_riftOffers);

    /// <summary>Gets what players ask of the challenge tower.</summary>
    public TowerRequests Tower => new(_towerEntry);

    /// <summary>Gets what guilds ask of the war.</summary>
    public GuildWarDesk GuildWar => new(() => _war?.Features.Warfield.War);

    /// <summary>Gets or sets the rift rooms a developer starts cleared.</summary>
    public byte DebugRiftClearRooms
    {
        set => _rift?.Features.RiftWaves!.DebugClearRooms = value;
    }

    /// <summary>Takes the step the party rift waits for on the tick.</summary>
    public void Step() => _riftOfferSteps?.Step();

    /// <summary>Starts guild wars (boot, after the guilds are loaded). Without a battlefield world there are none.</summary>
    public async Task OpenGuildWarsAsync(IGuildWarRoster roster, GuildWarStore store)
    {
        for (int i = 0; i < _worlds.All.Count; i++)
        {
            if (_worlds.All[i].IsWarWorld)
            {
                _war = _worlds.All[i];
                WarRecruits recruits = new(
                    _transfers,
                    _worlds.ByWorldId(IsLasting, static world => world.Features.WarReadiness),
                    connectionId => _sessions.WorldOf(connectionId).Features.CreativeModes.IsCreativeOrGodMode(connectionId),
                    _worlds.Doors);
                GuildWarMover mover = new(_transfers, recruits, _war.Features.Warfield, _war.WorldId, _war.TileSize);
                await _war.Features.Warfield.OpenGuildWarsAsync(roster, store, recruits, mover).ConfigureAwait(false);
            }
        }
    }

    /// <summary>Quests of every world read the bests from the tower and rift worlds, which own them (ADR-121 D2).</summary>
    public Task<int> ReadBestAsync(QuestGoalKind kind, Guid characterId)
    {
        StoredBests? owner = (kind == QuestGoalKind.TowerFloor ? _tower : _rift)?.Features.StoredBests;
        return owner?.ReadBestAsync(kind, characterId) ?? Task.FromResult(0);
    }

    private static bool IsLasting(AuthoritativeWorld world) =>
        string.Equals(world.GeneratorKind, WorldGeneratorKinds.Skyhaven, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(world.GeneratorKind, WorldGeneratorKinds.Procedural, StringComparison.OrdinalIgnoreCase) ||
        world.IsUnderground;

    private void AttachWayBack(AuthoritativeWorld arena, WorldTransferPurpose purpose, Func<Guid, bool> hasPlace, List<ArenaReturn> ways)
    {
        ArenaReturn back = new(
            _transfers, arena.WorldId, _worlds.DefaultWorldId, _worlds.Default.DefaultSpawnWorldPosition, purpose, hasPlace);
        // A move home that failed is tried again a second later.
        arena.Features.WayHome.SetReturnCallback(back.ReturnAsync, arena.Features.TickRate, _worlds.Logger);
        ways.Add(back);
    }
}
