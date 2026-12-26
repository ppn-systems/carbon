// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Social;
using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;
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
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly CharacterProgressionService _progression;
    private readonly string _worldId;
    private readonly PowerAwardService _power;

    public PartyRewards(
        Lock gate,
        PlayerRegistry players,
        WorldSimulation simulation,
        CharacterProgressionService progression,
        string worldId,
        PowerAwardService power)
    {
        _gate = gate;
        _players = players;
        _simulation = simulation;
        _progression = progression;
        _worldId = worldId;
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
