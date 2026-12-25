// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Economy;
using Carbon.Economy.Trading;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Commerce;

/// <summary>
/// Who may deal with which trader (ADR-025): a living player within <see cref="EconomyService.VendorRangeSq"/> of a
/// trader NPC that has not departed. Call under the world lock.
/// </summary>
internal sealed class TraderReach
{
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly Dictionary<ulong, NpcActorProfile> _actors;
    private readonly WorldTables _tables;
    private readonly TimeProvider _time;
    private readonly Func<ulong, int> _stageOf;

    public TraderReach(
        PlayerRegistry players,
        WorldSimulation simulation,
        Dictionary<ulong, NpcActorProfile> actors,
        WorldTables tables,
        TimeProvider time,
        Func<ulong, int> stageOf)
    {
        _players = players ?? throw new ArgumentNullException(nameof(players));
        _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
        _actors = actors ?? throw new ArgumentNullException(nameof(actors));
        _tables = tables ?? throw new ArgumentNullException(nameof(tables));
        _time = time ?? throw new ArgumentNullException(nameof(time));
        _stageOf = stageOf ?? throw new ArgumentNullException(nameof(stageOf));
    }

    public OpStatus TryResolve(ulong connectionId, ulong traderNetworkId, out TraderAtCounter counter)
    {
        counter = default;
        GameEconomy? economy = _tables.Economy;
        if (!_players.TryGetByConnection(connectionId, out PlayerState? state) || state.IsDead || !_simulation.Entities.HasTransform(state.Entity))
        {
            return OpStatus.Forbidden;
        }

        if (economy?.Traders is null)
        {
            return OpStatus.Forbidden;
        }

        if (!_actors.TryGetValue(traderNetworkId, out NpcActorProfile meta) || meta.TraderProfileId is null ||
            !_simulation.TryGetEntityByNetworkId(traderNetworkId, out Entity npc) || !_simulation.Entities.HasTransform(npc))
        {
            return OpStatus.NotFound;
        }

        // The wandering trader is gone from the second the visit ends, even before the NPC is removed (ADR-089 D7).
        if (meta.DepartsAtUnixSeconds != 0L && _time.GetUtcNow().ToUnixTimeSeconds() >= meta.DepartsAtUnixSeconds)
        {
            return OpStatus.NotFound;
        }

        Vector2 playerPos = _simulation.Entities.GetTransform(state.Entity).Position;
        Vector2 npcPos = _simulation.Entities.GetTransform(npc).Position;
        if (Vector2.DistanceSquared(playerPos, npcPos) > EconomyService.VendorRangeSq)
        {
            return OpStatus.OutOfRange;
        }

        counter = new TraderAtCounter(
            state,
            economy,
            new TraderIdentity(meta.TraderKey, meta.TraderProfileId, meta.TraderStyle),
            traderNetworkId,
            meta.DepartsAtUnixSeconds,
            (ushort)Math.Clamp(_stageOf(state.Power), 1, economy.Config.MaxLevel));
        return OpStatus.Ok;
    }
}
