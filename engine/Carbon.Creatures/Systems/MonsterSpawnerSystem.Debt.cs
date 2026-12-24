// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Runtime.InteropServices;

namespace Carbon.Creatures.Systems;

public sealed partial class MonsterSpawnerSystem
{
    // Leaving the world, or the ground, does not repay what was killed there (ADR-118 D3): it is kept for whoever
    // stands there next, until the refill rate would have repaid it anyway.
    private void Remember(in PlayerSpawnState state, ulong now)
    {
        if (state.Debt > 0)
        {
            _departed.Add(new DepartedDebt { Ground = state.Ground, Debt = state.Debt, Tokens = state.Tokens, Tick = now });
        }
    }

    // Hands a player without debt the one remembered for the ground they stand on.
    private void TakeOverDebt(ref PlayerSpawnState state, Vector2 position, int tickRate, ulong now)
    {
        float radiusSq = _config.SpawnRadius * _config.SpawnRadius;
        for (int i = _departed.Count - 1; i >= 0; i--)
        {
            DepartedDebt departed = _departed[i];
            if (Vector2.DistanceSquared(departed.Ground, position) > radiusSq)
            {
                continue;
            }

            state.Debt = this.Remaining(in departed, tickRate, now);
            state.Ground = departed.Ground;
            state.Tokens = MathF.Min(state.Tokens, departed.Tokens);
            _departed.RemoveAt(i);
            return;
        }
    }

    private void ForgetRepaidDebts(int tickRate, ulong now)
    {
        Span<DepartedDebt> departed = CollectionsMarshal.AsSpan(_departed);
        int kept = 0;
        for (int i = 0; i < departed.Length; i++)
        {
            if (this.Remaining(in departed[i], tickRate, now) > 0)
            {
                departed[kept++] = departed[i];
            }
        }

        CollectionsMarshal.SetCount(_departed, kept);
    }

    private int Remaining(in DepartedDebt departed, int tickRate, ulong now)
    {
        float repaid = _config.RefillPerMinute * (now - departed.Tick) / (60f * tickRate);
        return Math.Max(0, departed.Debt - (int)repaid);
    }

    private struct DepartedDebt
    {
        public Vector2 Ground;
        public int Debt;
        public float Tokens;
        public ulong Tick;
    }
}
