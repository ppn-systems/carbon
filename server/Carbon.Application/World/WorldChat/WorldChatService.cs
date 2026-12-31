// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Economy;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages.Scene;
using Carbon.Contracts.Social.Notices;
using Carbon.Economy.Currency;
using Carbon.Simulation.World;

namespace Carbon.Application.World.WorldChat;

/// <summary>
/// Chat (ADR-058): answers Nearby lookups, charges World-line diamond fees (and the guild founding gold, ADR-060) on the
/// tick and stages the system lines the tick itself produces. Chat routing lives in ChatRouter, outside the world lock.
/// </summary>
internal sealed class WorldChatService : IPlayerNotices, IClosesWithWorld
{
    /// <summary>Radius (world units) around a spawned boss whose players get a <see cref="SystemNoticeKind.BossSpawned"/> line.</summary>
    public const float BossNoticeRadius = 1600f;

    private readonly AnsweredQueue<NearbyLookup, bool> _nearbyLookups = new();
    private readonly AnsweredQueue<FeeCharge, bool> _feeCharges = new();
    private readonly Func<NearbyLookup, bool> _find;
    private readonly Func<FeeCharge, bool> _charge;
    private readonly Dictionary<string, string[]> _bossNoticeArgs = new(StringComparer.Ordinal);
    private readonly List<ulong> _nearBoss = new(64);

    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly OutboundTickBuffer _outbound;
    private readonly BagReplicator _replicator;
    private readonly DerivedStats _derived;
    private readonly IWorldClock _clock;
    private readonly BagLocks _bags;

    public WorldChatService(
        PlayerRegistry players,
        WorldSimulation simulation,
        OutboundTickBuffer outbound,
        BagReplicator replicator,
        DerivedStats derived,
        IWorldClock clock,
        BagLocks bags)
    {
        _players = players;
        _simulation = simulation;
        _outbound = outbound;
        _replicator = replicator;
        _derived = derived;
        _clock = clock;
        _bags = bags;
        _find = this.FindNearbyLocked;
        _charge = this.ChargeLocked;
    }

    /// <summary>Asks the tick for the connections near a player.</summary>
    public ValueTask<bool> CollectNearbyPlayersAsync(ulong connectionId, float radius, List<ulong> output)
    {
        ArgumentNullException.ThrowIfNull(output);
        return _nearbyLookups.SubmitAsync(new NearbyLookup(connectionId, radius * radius, output));
    }

    /// <summary>Asks the tick to take diamonds for a chat line.</summary>
    public ValueTask<bool> TryChargeDiamondsAsync(ulong connectionId, long diamonds)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(diamonds);
        return _feeCharges.SubmitAsync(new FeeCharge(connectionId, CurrencyKind.Diamond, diamonds, CurrencyReason.ChatFee));
    }

    /// <summary>Asks the tick to take the gold that founds a guild.</summary>
    public ValueTask<bool> TryChargeGoldAsync(ulong connectionId, long gold)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(gold);
        return _feeCharges.SubmitAsync(new FeeCharge(connectionId, CurrencyKind.Gold, gold, CurrencyReason.GuildCreate));
    }

    /// <summary>Applies the queued diamond and gold fees, all or nothing each. Call on the tick, under the world lock.</summary>
    public void DrainFeeChargesLocked() => _feeCharges.Drain(_charge);

    /// <summary>Answers the queued Nearby lookups. Call on the tick, under the world lock.</summary>
    public void DrainNearbyLookupsLocked() => _nearbyLookups.Drain(_find);

    /// <summary>Refuses every Nearby lookup and fee, waiting or later (world shutting down).</summary>
    public void FailPending()
    {
        _nearbyLookups.Close(false);
        _feeCharges.Close(false);
    }

    /// <inheritdoc/>
    public void CloseLocked()
    {
    }

    private bool ChargeLocked(FeeCharge charge)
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

        return paid;
    }

    private bool FindNearbyLocked(NearbyLookup lookup)
    {
        bool found = _players.TryGetByConnection(lookup.ConnectionId, out PlayerState? sender) &&
            _simulation.Entities.HasTransform(sender.Entity);
        if (found)
        {
            Vector2 center = _simulation.Entities.GetTransform(sender!.Entity).Position;
            this.CollectPlayersWithinLocked(center, lookup.RadiusSquared, lookup.Output);
        }

        return found;
    }

    /// <summary>Adds the connections of the players within <paramref name="radiusSquared"/> of <paramref name="center"/>. Under the world lock.</summary>
    private void CollectPlayersWithinLocked(Vector2 center, float radiusSquared, List<ulong> output)
    {
        foreach (KeyValuePair<ulong, PlayerState> kvp in _players.Everyone)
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
        string[] args = _derived.Config.PowerRealms.Resolve(state.Power).NoticeArgs;
        _outbound.Pending.SystemNotices.Add(new OutboundSystemNotice(offset, count, SystemNoticeKind.LevelUp, args));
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

            _outbound.Pending.SystemNotices.Add(new OutboundSystemNotice(offset, count, SystemNoticeKind.BossSpawned, args));
        }
    }

    public void QueueSystemNoticeLocked(ulong connectionId, SystemNoticeKind kind, string[] args)
    {
        (int offset, int count) = _outbound.Pending.AddRecipient(connectionId);
        _outbound.Pending.SystemNotices.Add(new OutboundSystemNotice(offset, count, kind, args));
    }

    private readonly record struct FeeCharge(ulong ConnectionId, CurrencyKind Kind, long Amount, CurrencyReason Reason);

    private readonly record struct NearbyLookup(ulong ConnectionId, float RadiusSquared, List<ulong> Output);
}
