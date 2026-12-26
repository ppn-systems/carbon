// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Social;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;
using Carbon.Application.World.Replication;
using Carbon.Economy.Currency;
using Carbon.Progression.Rewards;
using Carbon.Simulation.World;
using System;
using System.Numerics;
using System.Threading;

namespace Carbon.Application.World.Parties;

/// <summary>What a party changes in this world (ADR-101 D3 to D7): who shares a kill, its SM/TN and its gold.</summary>
internal sealed class PartyRewards
{
    private readonly Lock _gate;
    private readonly PartyNearby _nearby;
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly BagReplicator _replicator;
    private readonly CharacterProgressionService _progression;
    private readonly string _worldId;
    private readonly IWorldClock _clock;
    private readonly ICharacterChanges _characters;
    private readonly PowerAwardService _power;

    public PartyRewards(
        Lock gate,
        PlayerRegistry players,
        WorldSimulation simulation,
        BagReplicator replicator,
        PartyNearby nearby,
        CharacterProgressionService progression,
        string worldId,
        IWorldClock clock,
        ICharacterChanges characters,
        PowerAwardService power)
    {
        _gate = gate;
        _nearby = nearby;
        _players = players;
        _simulation = simulation;
        _replicator = replicator;
        _progression = progression;
        _worldId = worldId;
        _clock = clock;
        _characters = characters;
        _power = power;
    }

    /// <summary>Splits <paramref name="basePoints"/> of a monster's pool between the members (ADR-101 D4).</summary>
    public void GrantPartyRewardLocked(PartyShare share, ulong basePoints, ushort monsterLevel)
    {
        if (basePoints == 0UL)
        {
            return;
        }

        ulong units = PartyRewardSplit.ShareUnits(basePoints, share.Count);
        for (int i = 0; i < share.Count; i++)
        {
            PlayerState member = share[i];
            double carry = member.PartyRewardCarry;
            ulong reward = PartyRewardSplit.Pay(
                _progression.Config.KillReward,
                units,
                monsterLevel,
                _progression.Config.StagePower.GetEquivalentStage(member.Power),
                ref carry);
            member.PartyRewardCarry = carry;
            _power.Grant(member, reward);
        }
    }

    /// <summary>
    /// Splits a picked-up monster gold pile with the members near it (ADR-101 D5): equal parts, the remainder to the
    /// picker. Returns what the picker is to be credited; a member whose wallet cannot take a part leaves it to the picker.
    /// </summary>
    public long ShareGoldLocked(PlayerState picker, Vector2 position, long amount)
    {
        PartyShare share = _nearby.Collect(picker, position);
        if (share.Count < 2)
        {
            return amount;
        }

        long part = amount / share.Count;
        long kept = amount;
        if (part <= 0L || !picker.Wallet.CanReceive(CurrencyKind.Gold, amount))
        {
            return amount;
        }

        for (int i = 0; i < share.Count; i++)
        {
            PlayerState member = share[i];
            if (member == picker || !member.Wallet.TryCredit(CurrencyKind.Gold, part, CurrencyReason.PartyShare, _clock.CurrentTick).IsOk)
            {
                continue;
            }

            kept -= part;
            _characters.MarkDirty(member, inventoryChanged: true);
            _replicator.StageWallet(member);
        }

        return kept;
    }

    /// <summary>Reads one player's condition for the party frame (ADR-101 D7).</summary>
    internal bool TryReadPartyVitals(ulong connectionId, out PartyVitalsSnapshot vitals)
    {
        lock (_gate)
        {
            if (!_players.TryGetByConnection(connectionId, out PlayerState? state) ||
                !_simulation.Entities.IsAlive(state.Entity) ||
                !_simulation.Entities.HasTransform(state.Entity) ||
                !_simulation.Entities.HasHealth(state.Entity))
            {
                vitals = default;
                return false;
            }

            Vector2 position = _simulation.Entities.GetTransform(state.Entity).Position;
            Carbon.Simulation.ECS.Components.HealthComponent health = _simulation.Entities.GetHealth(state.Entity);
            vitals = new PartyVitalsSnapshot(
                (int)MathF.Ceiling(health.Current),
                (int)MathF.Ceiling(health.Max),
                (int)state.CurrentMana,
                (int)state.Stats.MaxMana,
                state.Power,
                (int)position.X,
                (int)position.Y,
                _worldId,
                state.IsDead);
            return true;
        }
    }
}
