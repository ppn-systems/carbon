// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Carbon.Creatures.Spawning.Config;
using Carbon.Creatures.Systems;
using Carbon.Simulation.ECS;

namespace Carbon.Creatures.Spawning;

/// <summary>
/// The only writer of the players' budgets and of the debts of players who left (ADR-118 D1-D3, D9): what an area may
/// hold, what a kill owes, and how fast it is paid back.
/// </summary>
internal sealed class SpawnBudgets
{
    private readonly SpawningConfig _config;
    private readonly AnchorIndex _index;
    private readonly Dictionary<Entity, PlayerSpawnState> _players = new(64);
    private readonly List<DepartedDebt> _departed = new(64);

    /// <summary>Initializes a new instance of the <see cref="SpawnBudgets"/> class.</summary>
    public SpawnBudgets(SpawningConfig config, AnchorIndex index)
    {
        _config = config;
        _index = index;
    }

    /// <summary>Gets the number of players state is held for.</summary>
    public int PlayerCount => _players.Count;

    /// <summary>Gets the number of places whose unreplaced kills are still remembered.</summary>
    public int DepartedDebtCount => _departed.Count;

    /// <summary>Takes a player of this scan into account and tells the anchor what is known about them.</summary>
    public void Attend(ref ScanAnchor anchor, ulong scan)
    {
        ref PlayerSpawnState state = ref CollectionsMarshal.GetValueRefOrAddDefault(_players, anchor.Player, out bool known);
        state.SeenScan = scan;
        if (!known)
        {
            state.Tokens = _config.RefillBurst;
        }

        anchor.IsFirstFill = !known;
        anchor.IsOver = state.IsOver;
    }

    /// <summary>
    /// Forgets the debts the refill rate has repaid, and the players who did not attend <paramref name="scan"/>, keeping
    /// what they are still owed for their ground.
    /// </summary>
    public void ForgetAbsent(ulong scan, int attending, int tickRate, ulong now)
    {
        this.ForgetRepaidDebts(tickRate, now);
        if (_players.Count == attending)
        {
            return;
        }

        foreach (KeyValuePair<Entity, PlayerSpawnState> pair in _players)
        {
            if (pair.Value.SeenScan != scan)
            {
                this.Remember(pair.Value, now);
                _ = _players.Remove(pair.Key);
            }
        }
    }

    /// <summary>
    /// Gives every player of the scan a budget, more where they stand together, and scales all of them by one factor when
    /// the world total does not cover what they ask for, so nobody is served before anybody else (ADR-118 D9).
    /// </summary>
    public void Share(Span<ScanAnchor> anchors, int baseBudget)
    {
        float radiusSq = _config.SpawnRadius * _config.SpawnRadius;
        float share = _config.GroupBudgetShare;
        float asked = 0f; // monsters all areas want together: a shared area is counted once, not once per player in it

        for (int a = 0; a < anchors.Length; a++)
        {
            ref ScanAnchor anchor = ref anchors[a];
            int others = 0;
            foreach (ref readonly AnchorIndex.Entry entry in _index.Around(anchor.Position))
            {
                if (entry.Anchor != a && Vector2.DistanceSquared(entry.Position, anchor.Position) <= radiusSq)
                {
                    others++;
                }
            }

            anchor.GroupMultiplier = MathF.Min(1f + (share * others), _config.GroupBudgetMaxMultiplier);
            asked += baseBudget * anchor.GroupMultiplier / (1 + others);
        }

        float factor = _config.WorldBudget > 0 && asked > _config.WorldBudget ? _config.WorldBudget / asked : 1f;
        for (int a = 0; a < anchors.Length; a++)
        {
            ref ScanAnchor anchor = ref anchors[a];
            anchor.Budget = (int)MathF.Round(baseBudget * anchor.GroupMultiplier * factor);
            ref PlayerSpawnState state = ref CollectionsMarshal.GetValueRefOrNullRef(_players, anchor.Player);
            state.Budget = anchor.Budget;
            state.IsOver = factor < 1f && anchor.Count > anchor.Budget;
        }
    }

    /// <summary>Refills each player's tokens and moves debts between players and the ground they stand on.</summary>
    public void Settle(ReadOnlySpan<ScanAnchor> anchors, int tickRate, ulong now, uint elapsed)
    {
        float refill = _config.RefillPerMinute * elapsed / (60f * tickRate);
        float radiusSq = _config.SpawnRadius * _config.SpawnRadius;
        for (int a = 0; a < anchors.Length; a++)
        {
            ref readonly ScanAnchor anchor = ref anchors[a];
            ref PlayerSpawnState state = ref CollectionsMarshal.GetValueRefOrNullRef(_players, anchor.Player);
            if (state.Debt > 0 && Vector2.DistanceSquared(state.Ground, anchor.Position) > radiusSq)
            {
                this.Remember(in state, now);
                state.Debt = 0;
            }

            if (state.Debt == 0 && _departed.Count > 0)
            {
                this.TakeOverDebt(ref state, anchor.Position, tickRate, now);
            }

            state.Debt = Math.Min(state.Debt, anchor.Budget);
            state.Tokens = MathF.Min(_config.RefillBurst * anchor.GroupMultiplier, state.Tokens + (refill * anchor.GroupMultiplier));
        }
    }

    /// <summary>Gets how many of the <paramref name="missing"/> monsters a player may be given now.</summary>
    public int Allowed(Entity player, int missing)
    {
        // What was never killed comes at the fill pace; a replacement needs a token as well.
        ref readonly PlayerSpawnState state = ref CollectionsMarshal.GetValueRefOrNullRef(_players, player);
        return Math.Max(0, missing - state.Debt) + Math.Max(0, Math.Min(Math.Min(state.Debt, (int)state.Tokens), missing));
    }

    /// <summary>
    /// Owes a kill to every player around it, so that standing on one spot is refilled at a capped pace (ADR-118 D3).
    /// </summary>
    public void ChargeKill(ReadOnlySpan<ScanAnchor> anchors, Vector2 position)
    {
        float radiusSq = _config.SpawnRadius * _config.SpawnRadius;
        foreach (ref readonly AnchorIndex.Entry entry in _index.Around(position))
        {
            int a = entry.Anchor;
            if (Vector2.DistanceSquared(entry.Position, position) > radiusSq)
            {
                continue;
            }

            ref PlayerSpawnState state = ref CollectionsMarshal.GetValueRefOrNullRef(_players, anchors[a].Player);
            if (state.Debt <= 0)
            {
                state.Ground = anchors[a].Position;
            }

            // A player not yet shared a budget (the first scan) owes nothing to cap against.
            state.Debt = state.Budget > 0 ? Math.Min(state.Budget, state.Debt + 1) : state.Debt;
        }
    }

    /// <summary>
    /// Counts a new monster as a replacement for every player around it who is missing no more than they are owed.
    /// </summary>
    public void Pay(ReadOnlySpan<ScanAnchor> anchors, Vector2 position)
    {
        float radiusSq = _config.SpawnRadius * _config.SpawnRadius;
        foreach (ref readonly AnchorIndex.Entry entry in _index.Around(position))
        {
            ref readonly ScanAnchor anchor = ref anchors[entry.Anchor];
            if (Vector2.DistanceSquared(anchor.Position, position) > radiusSq)
            {
                continue;
            }

            ref PlayerSpawnState state = ref CollectionsMarshal.GetValueRefOrNullRef(_players, anchor.Player);
            if (state.Debt > 0 && anchor.Budget - anchor.Count <= state.Debt)
            {
                state.Debt--;
                state.Tokens -= 1f; // a pack may overdraw: the next refills pay for it
            }
        }
    }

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
}
