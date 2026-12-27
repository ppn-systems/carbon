// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Contracts.Maps.Environment.S2C;
using Carbon.Maps.Weather;
using Carbon.Primitives.Random;
using Carbon.Primitives.Time;

namespace Carbon.Application.World.Weather;

/// <summary>
/// The strikes of a storm (ADR-091 D4): when the next one comes near each player, and which warned one is due. Call under
/// the world lock.
/// </summary>
internal sealed class Storm(
    WeatherRules? rules,
    Rain rain,
    PlayerRegistry players,
    GameplayEntropy entropy,
    IWorldClock clock,
    ushort tickRate,
    StrikeWarning warning)
{
    private readonly List<PendingStrike> _pending = new(16);
    private bool _running;

    /// <summary>Takes one warned strike whose tick has come, the latest warned first.</summary>
    public bool TryTakeDueLocked(out Vector2 position)
    {
        for (int i = _pending.Count - 1; i >= 0; i--)
        {
            if (clock.CurrentTick >= _pending[i].StrikeTick)
            {
                position = _pending[i].Position;
                _pending.RemoveAt(i);
                return true;
            }
        }

        position = default;
        return false;
    }

    /// <summary>In a storm, warns of the next strikes and draws when the ones after them come.</summary>
    public void GatherLocked()
    {
        if (!rain.IsStorm)
        {
            if (_running)
            {
                _running = false;
                foreach (KeyValuePair<ulong, PlayerState> pair in players)
                {
                    pair.Value.NextStrikeTick = 0UL;
                }
            }

            return;
        }

        _running = true;
        foreach (KeyValuePair<ulong, PlayerState> pair in players)
        {
            PlayerState state = pair.Value;
            if (clock.CurrentTick < state.NextStrikeTick)
            {
                continue;
            }

            DeterministicRandom random = entropy.KeyAt(clock.CurrentTick).CreateRandom(GameplayDomain.Weather, clock.CurrentTick, state.Session.PlayerNetworkId, 3UL);
            bool due = state.NextStrikeTick != 0UL;
            float seconds = rules!.StrikeIntervalSeconds(random.NextFloat());
            state.NextStrikeTick = clock.CurrentTick + (ulong)SimulationTicks.RoundedUp(seconds, tickRate);
            ulong strikeTick = clock.CurrentTick + (ulong)SimulationTicks.RoundedUp(LightningWarningEvent.WarningSeconds, tickRate);
            if (due && warning.TryWarnNearLocked(state, strikeTick, ref random, out Vector2 position))
            {
                _pending.Add(new PendingStrike(position, strikeTick));
            }
        }
    }
}
