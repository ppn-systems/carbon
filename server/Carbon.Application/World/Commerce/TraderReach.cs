// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Economy;
using Carbon.Economy.Trading;
using Carbon.Simulation.ECS;

namespace Carbon.Application.World.Commerce;

/// <summary>
/// Who may deal with which trader (ADR-025): a living player who stands beside a
/// trader NPC that has not departed. Call under the world lock.
/// </summary>
internal sealed class TraderReach
{
    private readonly LivingPlayers _living;
    private readonly Dictionary<ulong, NpcActorProfile> _actors;
    private readonly NpcReach _people;
    private readonly WorldTables _tables;
    private readonly TimeProvider _time;
    private readonly Func<ulong, int> _stageOf;

    public TraderReach(
        LivingPlayers living,
        Dictionary<ulong, NpcActorProfile> actors,
        NpcReach people,
        WorldTables tables,
        TimeProvider time,
        Func<ulong, int> stageOf)
    {
        _living = living ?? throw new ArgumentNullException(nameof(living));
        _actors = actors ?? throw new ArgumentNullException(nameof(actors));
        _people = people ?? throw new ArgumentNullException(nameof(people));
        _tables = tables ?? throw new ArgumentNullException(nameof(tables));
        _time = time ?? throw new ArgumentNullException(nameof(time));
        _stageOf = stageOf ?? throw new ArgumentNullException(nameof(stageOf));
    }

    public OpStatus TryResolve(ulong connectionId, ulong traderNetworkId, out TraderAtCounter counter)
    {
        counter = default;
        GameEconomy? economy = _tables.Economy;
        if (!_living.TryGet(connectionId, out PlayerState? state, out _))
        {
            return OpStatus.Forbidden;
        }

        if (economy?.Traders is null)
        {
            return OpStatus.Forbidden;
        }

        if (!_actors.TryGetValue(traderNetworkId, out NpcActorProfile meta) || meta.TraderProfileId is null ||
            !_people.TryGetBody(traderNetworkId, out Entity npc))
        {
            return OpStatus.NotFound;
        }

        // The wandering trader is gone from the second the visit ends, even before the NPC is removed (ADR-089 D7).
        if (meta.DepartsAtUnixSeconds != 0L && _time.GetUtcNow().ToUnixTimeSeconds() >= meta.DepartsAtUnixSeconds)
        {
            return OpStatus.NotFound;
        }

        if (!_people.IsBeside(state.Entity, npc))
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
