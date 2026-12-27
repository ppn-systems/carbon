// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Runtime.InteropServices;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Social.Notices;
using Carbon.Economy.Currency;
using Carbon.Simulation.World;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;

namespace Carbon.Application.World.WorldChat;

/// <summary>
/// Chat (ADR-058): answers Nearby lookups, charges World-line diamond fees (and the guild founding gold, ADR-060) on the
/// tick and stages the system lines the tick itself produces. Chat routing lives in ChatRouter, outside the world lock.
/// </summary>
internal sealed class WorldChatService
{
    /// <summary>Radius (world units) around a spawned boss whose players get a <see cref="SystemNoticeKind.BossSpawned"/> line.</summary>
    public const float BossNoticeRadius = 1600f;

    private readonly ConcurrentQueue<NearbyLookup> _nearbyLookups = new();
    private readonly ConcurrentQueue<FeeCharge> _feeCharges = new();
    private readonly Dictionary<string, string[]> _bossNoticeArgs = new(System.StringComparer.Ordinal);
    private readonly List<ulong> _nearBoss = new(64);

    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly OutboundTickBuffer _outbound;
    private readonly BagReplicator _replicator;
    private readonly CharacterProgressionService _progression;
    private readonly IWorldClock _clock;
    private readonly BagLocks _bags;

    public WorldChatService(
        PlayerRegistry players,
        WorldSimulation simulation,
        OutboundTickBuffer outbound,
        BagReplicator replicator,
        CharacterProgressionService progression,
        IWorldClock clock,
        BagLocks bags)
    {
        _players = players;
        _simulation = simulation;
        _outbound = outbound;
        _replicator = replicator;
        _progression = progression;
        _clock = clock;
        _bags = bags;
    }

    /// <summary>Asks the tick for the connections near a player.</summary>
    public ValueTask<bool> CollectNearbyPlayersAsync(ulong connectionId, float radius, List<ulong> output)
    {
        System.ArgumentNullException.ThrowIfNull(output);
        NearbyLookup lookup = new(connectionId, radius * radius, output);
        _nearbyLookups.Enqueue(lookup);
        return new ValueTask<bool>(lookup.Completion.Task);
    }

    /// <summary>Asks the tick to take diamonds for a chat line.</summary>
    public ValueTask<bool> TryChargeDiamondsAsync(ulong connectionId, long diamonds)
    {
        System.ArgumentOutOfRangeException.ThrowIfNegativeOrZero(diamonds);
        FeeCharge charge = new(connectionId, CurrencyKind.Diamond, diamonds, CurrencyReason.ChatFee);
        _feeCharges.Enqueue(charge);
        return new ValueTask<bool>(charge.Completion.Task);
    }

    /// <summary>Asks the tick to take the gold that founds a guild.</summary>
    public ValueTask<bool> TryChargeGoldAsync(ulong connectionId, long gold)
    {
        System.ArgumentOutOfRangeException.ThrowIfNegativeOrZero(gold);
        FeeCharge charge = new(connectionId, CurrencyKind.Gold, gold, CurrencyReason.GuildCreate);
        _feeCharges.Enqueue(charge);
        return new ValueTask<bool>(charge.Completion.Task);
    }

    /// <summary>Applies the queued diamond and gold fees, all or nothing each. Call on the tick, under the world lock.</summary>
    public void DrainFeeChargesLocked()
    {
        while (_feeCharges.TryDequeue(out FeeCharge? charge))
        {
            // A guild is saved apart from the founder's gold; a diamond fee buys nothing that is saved.
            bool paid = _players.TryGetByConnection(charge.ConnectionId, out PlayerState? state) &&
                (charge.Reason != CurrencyReason.GuildCreate || !_bags.IsBagLocked(charge.ConnectionId)) &&
                state.Wallet.TrySpend(charge.Kind, charge.Amount, charge.Reason, _clock.CurrentTick).IsOk;
            if (paid)
            {
                state!.IsPersistenceDirty = true;
                _replicator.StageWallet(state);
            }

            _ = charge.Completion.TrySetResult(paid);
        }
    }

    /// <summary>Answers the queued Nearby lookups. Call on the tick, under the world lock.</summary>
    public void DrainNearbyLookupsLocked()
    {
        while (_nearbyLookups.TryDequeue(out NearbyLookup? lookup))
        {
            bool found = _players.TryGetByConnection(lookup.ConnectionId, out PlayerState? sender) &&
                _simulation.Entities.HasTransform(sender.Entity);
            if (found)
            {
                Vector2 center = _simulation.Entities.GetTransform(sender!.Entity).Position;
                this.CollectPlayersWithinLocked(center, lookup.RadiusSquared, lookup.Output);
            }

            _ = lookup.Completion.TrySetResult(found);
        }
    }

    /// <summary>Fails every queued Nearby lookup (world shutting down).</summary>
    public void FailNearbyLookups()
    {
        while (_nearbyLookups.TryDequeue(out NearbyLookup? lookup))
        {
            _ = lookup.Completion.TrySetResult(false);
        }

        while (_feeCharges.TryDequeue(out FeeCharge? charge))
        {
            _ = charge.Completion.TrySetResult(false);
        }
    }

    /// <summary>Adds the connections of the players within <paramref name="radiusSquared"/> of <paramref name="center"/>. Under the world lock.</summary>
    private void CollectPlayersWithinLocked(Vector2 center, float radiusSquared, List<ulong> output)
    {
        foreach (KeyValuePair<ulong, PlayerState> kvp in _players)
        {
            PlayerState state = kvp.Value;
            if (_simulation.Entities.IsAlive(state.Entity) && _simulation.Entities.HasTransform(state.Entity) &&
                Vector2.DistanceSquared(_simulation.Entities.GetTransform(state.Entity).Position, center) <= radiusSquared)
            {
                output.Add(kvp.Key);
            }
        }
    }

    /// <summary>Stages a Dark Fantasy realm breakthrough notice for a player. Under the world lock.</summary>
    public void QueueLevelUpNoticeLocked(PlayerState state)
    {
        (int offset, int count) = _outbound.Pending.AddRecipient(state.Session.ConnectionId);
        string[] args = _progression.Config.PowerRealms.Resolve(state.Power).NoticeArgs;
        _outbound.Pending.SystemNotices.Add(new OutboundSystemNotice(offset, count, SystemNoticeKind.LevelUp, args, _clock.CurrentTick));
    }

    /// <summary>Stages a <see cref="SystemNoticeKind.BossSpawned"/> line for the players near a boss. Under the world lock.</summary>
    public void QueueBossSpawnNoticeLocked(Vector2 position, string monsterId)
    {
        _nearBoss.Clear();
        this.CollectPlayersWithinLocked(position, BossNoticeRadius * BossNoticeRadius, _nearBoss);
        if (_nearBoss.Count > 0)
        {
            (int offset, int count) = _outbound.Pending.AddRecipients(CollectionsMarshal.AsSpan(_nearBoss));
            if (!_bossNoticeArgs.TryGetValue(monsterId, out string[]? args))
            {
                args = [monsterId];
                _bossNoticeArgs[monsterId] = args;
            }

            _outbound.Pending.SystemNotices.Add(new OutboundSystemNotice(offset, count, SystemNoticeKind.BossSpawned, args, _clock.CurrentTick));
        }
    }

    private sealed class FeeCharge(ulong connectionId, CurrencyKind kind, long amount, CurrencyReason reason)
    {
        public ulong ConnectionId { get; } = connectionId;

        public CurrencyKind Kind { get; } = kind;

        public long Amount { get; } = amount;

        public CurrencyReason Reason { get; } = reason;

        public TaskCompletionSource<bool> Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    private sealed class NearbyLookup(ulong connectionId, float radiusSquared, List<ulong> output)
    {
        public ulong ConnectionId { get; } = connectionId;

        public float RadiusSquared { get; } = radiusSquared;

        public List<ulong> Output { get; } = output;

        public TaskCompletionSource<bool> Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    public void QueueSystemNoticeLocked(ulong connectionId, SystemNoticeKind kind, string[] args)
    {
        (int offset, int count) = _outbound.Pending.AddRecipient(connectionId);
        _outbound.Pending.SystemNotices.Add(new OutboundSystemNotice(offset, count, kind, args, _clock.CurrentTick));
    }
}
