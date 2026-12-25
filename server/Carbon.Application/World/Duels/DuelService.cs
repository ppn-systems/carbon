// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;
using Carbon.Contracts.Social;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Application.World.StatusEffects;
using Carbon.Combat.Statuses;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Duels;

/// <summary>
/// Consensual duels (ADR-084): invitation, countdown and fight as one state machine per pair, and a player is in at most
/// one. Commands arrive through a queue drained on the world tick. From acceptance each side holds the values it had
/// (<see cref="DuelFighter"/>), and every end puts them back. Damage between fighters is resolved by the world.
/// </summary>
internal sealed class DuelService : IWorldDuelService
{
    /// <summary>Share of the damage a strike would do that a duel strike does (ADR-090). The only place to tune it.</summary>
    public const float DamageFactor = 0.17f;

    /// <summary>Farthest apart, in tiles, to invite and accept.</summary>
    public const float ReachTiles = 4f;

    /// <summary>Radius of the ring in tiles.</summary>
    public const float RingTiles = 12f;

    /// <summary>Gets or sets who hears a duel's winner (ADR-108).</summary>
    public Action<PlayerState>? Won { get; set; }

    /// <summary>Gets the doors a stopping server closes; while closed, no duel is offered or accepted.</summary>
    public ShutdownDoors Doors { get; init; } = new();

    /// <summary>Seconds an invitation waits.</summary>
    public const int InviteSeconds = OfferLifetimes.DuelSeconds;

    /// <summary>Seconds of countdown.</summary>
    public const int CountdownSeconds = 3;

    /// <summary>Longest fight in seconds; then it is a draw.</summary>
    public const int FightSeconds = 180;

    /// <summary>Seconds outside the ring that lose the duel.</summary>
    public const int ReturnSeconds = 5;

    /// <summary>A player who dealt or took a hit within this many seconds is in combat.</summary>
    public const float CombatWindowSeconds = 5f;

    private readonly WorldCommandQueue _commands = new();
    private readonly Func<WorldCommand, WorldMutationOutcome> _execute;
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly StatusEffectService _statusEffects;
    private readonly float _tileSize;
    private readonly ushort _tickRate;
    private readonly bool _allowed;
    private readonly IWorldClock _clock;
    private readonly Func<ulong, bool> _isTrading;
    private readonly Func<IChatBlockList?> _blocks;
    private readonly Action<PlayerState> _onStarted;
    private readonly OutboundTickBuffer _outbound;
    private readonly Dictionary<ulong, ActiveDuel> _byConnection = new(8);
    private readonly List<ActiveDuel> _duels = new(8);
    private readonly Dictionary<Guid, (ulong First, ulong Second, ulong Third)> _sent = new(8);
    private readonly Queue<ChatOffer> _chatOffers = new();
    private uint _nextId;

    public DuelService(
        PlayerRegistry players,
        WorldSimulation simulation,
        StatusEffectService statusEffects,
        float tileSize,
        ushort tickRate,
        bool allowed,
        IWorldClock clock,
        Func<ulong, bool> isTrading,
        Func<IChatBlockList?> blocks,
        Action<PlayerState> onStarted,
        OutboundTickBuffer outbound)
    {
        _players = players ?? throw new ArgumentNullException(nameof(players));
        _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
        _statusEffects = statusEffects ?? throw new ArgumentNullException(nameof(statusEffects));
        _tileSize = tileSize;
        _tickRate = tickRate == 0 ? (ushort)30 : tickRate;
        _allowed = allowed;
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _isTrading = isTrading ?? throw new ArgumentNullException(nameof(isTrading));
        _blocks = blocks ?? throw new ArgumentNullException(nameof(blocks));
        _onStarted = onStarted ?? throw new ArgumentNullException(nameof(onStarted));
        _outbound = outbound ?? throw new ArgumentNullException(nameof(outbound));
        _execute = this.Execute;
    }

    /// <summary>Gets the number of invitations and running duels.</summary>
    internal int Count => _duels.Count;

    /// <summary>Gets the number of characters whose challenges are still counted against the limit.</summary>
    internal int ChallengerCount => _sent.Count;

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitDuelCommandAsync(ulong connectionId, DuelAction action, ulong targetNetworkId) =>
        _commands.SubmitTargetedAsync(WorldCommandKind.DuelCommand, connectionId, targetNetworkId, (ushort)action, 0, 0);

    /// <summary>Takes the next invitation to mirror in chat (call outside the world lock).</summary>
    public bool TakeChatOffer(out ChatOffer offer) => _chatOffers.TryDequeue(out offer);

    /// <summary>Fails every queued command (world shutting down).</summary>
    public void FailPendingCommands() => _commands.FailAll(OpStatus.Conflict);

    /// <summary>Runs the queued commands. Call on the tick, under the world lock.</summary>
    public void DrainLocked() => _commands.Drain(_execute);

    /// <summary>Applies one command. Call under the world lock.</summary>
    /// <returns><see cref="DuelResult.None"/> when it was taken, else why not (also sent to the player).</returns>
    public DuelResult ApplyLocked(ulong connectionId, DuelAction action, ulong targetNetworkId)
    {
        if (!_players.TryGetByConnection(connectionId, out PlayerState? self))
        {
            return DuelResult.NotFound;
        }

        if (action == DuelAction.Forfeit)
        {
            if (!_byConnection.TryGetValue(connectionId, out ActiveDuel? mine))
            {
                return this.Refuse(connectionId, DuelResult.NotFound, null);
            }

            if (mine.Phase == DuelPhase.Invited)
            {
                this.FinishLocked(mine, -1, DuelResult.Declined);
            }
            else
            {
                this.FinishLocked(mine, 1 - mine.SideOf(connectionId), DuelResult.None);
            }

            return DuelResult.None;
        }

        _ = _players.TryGetByNetworkId(targetNetworkId, out PlayerState? other);
        if (this.Doors.IsClosed && action is DuelAction.Invite or DuelAction.Accept)
        {
            return this.Refuse(connectionId, DuelResult.Cancelled, other);
        }

        if (action == DuelAction.Invite)
        {
            return this.Invite(self, other);
        }

        // Accept or decline: only the invited side, naming the challenger.
        if (other is null ||
            !_byConnection.TryGetValue(connectionId, out ActiveDuel? duel) ||
            duel.Phase != DuelPhase.Invited ||
            duel.ConnectionOf(1) != connectionId ||
            duel.ConnectionOf(0) != other.Session.ConnectionId)
        {
            return this.Refuse(connectionId, DuelResult.NotFound, other);
        }

        if (action == DuelAction.Decline)
        {
            this.FinishLocked(duel, -1, DuelResult.Declined);
            return DuelResult.None;
        }

        DuelResult refusal = this.CheckPair(other, self);
        if (refusal != DuelResult.None)
        {
            this.FinishLocked(duel, -1, refusal);
            return refusal;
        }

        duel.Center = (this.PositionOf(other) + this.PositionOf(self)) * 0.5f;
        duel.Phase = DuelPhase.Countdown;
        duel.PhaseEndTick = _clock.CurrentTick + ((ulong)CountdownSeconds * _tickRate);
        this.Hold(duel, 0, other, self);
        this.Hold(duel, 1, self, other);
        this.QueueStatus(duel);
        return DuelResult.None;
    }

    /// <summary>Runs the clocks and the ring. Call on the tick, under the world lock. Allocation-free.</summary>
    public void TickLocked()
    {
        if (_sent.Count > 0 && _clock.CurrentTick % _tickRate == 0UL)
        {
            this.ForgetOldChallenges();
        }

        if (_duels.Count == 0)
        {
            return;
        }

        ulong now = _clock.CurrentTick;
        for (int i = _duels.Count - 1; i >= 0; i--)
        {
            ActiveDuel duel = _duels[i];
            if (duel.Phase == DuelPhase.Invited)
            {
                if (now >= duel.PhaseEndTick)
                {
                    this.FinishLocked(duel, -1, DuelResult.Expired);
                }

                continue;
            }

            if (this.CheckRing(duel, now, out int loser))
            {
                this.FinishLocked(duel, 1 - loser, DuelResult.None);
                continue;
            }

            if (now >= duel.PhaseEndTick)
            {
                if (duel.Phase == DuelPhase.Fighting)
                {
                    this.FinishLocked(duel, -1, DuelResult.Draw);
                    continue;
                }

                duel.Phase = DuelPhase.Fighting;
                duel.PhaseEndTick = now + ((ulong)FightSeconds * _tickRate);
                this.QueueStatus(duel);
            }
            else if (now % _tickRate == 0UL)
            {
                this.QueueStatus(duel);
            }
        }
    }

    /// <summary>A player leaves the world: a fight is lost by them, an invitation is withdrawn. Call under the world lock.</summary>
    public void RemovePlayerLocked(ulong connectionId)
    {
        if (_byConnection.TryGetValue(connectionId, out ActiveDuel? duel))
        {
            if (duel.Phase == DuelPhase.Invited)
            {
                this.FinishLocked(duel, -1, DuelResult.Declined);
            }
            else
            {
                this.FinishLocked(duel, 1 - duel.SideOf(connectionId), DuelResult.None);
            }
        }
    }

    /// <summary>Calls off the duel of <paramref name="state"/>, if it is in countdown or fight, restoring both first.</summary>
    public void CancelLocked(PlayerState state)
    {
        if (state.Bout is DuelFighter fighter)
        {
            this.FinishLocked(fighter.Duel, -1, DuelResult.Cancelled);
        }
    }

    /// <summary>Calls off everything (server shutting down). Call under the world lock.</summary>
    public void CancelAllLocked()
    {
        while (_duels.Count > 0)
        {
            this.FinishLocked(_duels[^1], -1, DuelResult.Cancelled);
        }
    }

    /// <summary><paramref name="state"/> was brought to 0 HP or finished off: a fight is lost, a countdown is called off.</summary>
    public void DefeatLocked(PlayerState state)
    {
        if (state.Bout is DuelFighter fighter)
        {
            ActiveDuel duel = fighter.Duel;
            bool fighting = duel.Phase == DuelPhase.Fighting;
            this.FinishLocked(
                duel,
                fighting ? 1 - duel.SideOf(state.Session.ConnectionId) : -1,
                fighting ? DuelResult.None : DuelResult.Cancelled);
        }
    }

    /// <summary>
    /// Ends <paramref name="duel"/>: restores both fighters and tells both. <paramref name="winner"/> is the winning side,
    /// or -1 when there is none and <paramref name="result"/> says why.
    /// </summary>
    public void FinishLocked(ActiveDuel duel, int winner, DuelResult result)
    {
        ArgumentNullException.ThrowIfNull(duel);
        if (duel.Phase == DuelPhase.Ended)
        {
            return;
        }

        duel.Phase = DuelPhase.Ended;
        for (int side = 0; side < 2; side++)
        {
            if (duel.Fighters[side] is { } fighter)
            {
                this.Restore(fighter);
            }
        }

        for (int side = 0; side < 2; side++)
        {
            DuelResult mine = winner < 0 ? result : winner == side ? DuelResult.Victory : DuelResult.Defeat;
            this.Send(duel, side, mine);
            if (mine == DuelResult.Victory && duel.Fighters[side] is { } victor)
            {
                this.Won?.Invoke(victor.State);
            }

            _ = _byConnection.Remove(duel.ConnectionOf(side));
        }

        _ = _duels.Remove(duel);
    }

    private WorldMutationOutcome Execute(WorldCommand command)
    {
        ulong target = ((ulong)(uint)command.TileY << 32) | (uint)command.TileX;
        DuelResult result = this.ApplyLocked(command.ConnectionId, (DuelAction)command.Arg0, target);
        return new WorldMutationOutcome(OpStatus.Ok, (uint)result);
    }

    // A challenger may send three challenges within this many ticks.
    private ulong ChallengeWindowTicks => 60UL * _tickRate;

    // The sent table only limits challenges within a minute: a challenger whose newest one is older leaves it.
    private void ForgetOldChallenges()
    {
        ulong now = _clock.CurrentTick;
        foreach (KeyValuePair<Guid, (ulong First, ulong Second, ulong Third)> entry in _sent)
        {
            if (now - entry.Value.First >= this.ChallengeWindowTicks)
            {
                _ = _sent.Remove(entry.Key);
            }
        }
    }

    private DuelResult Invite(PlayerState self, PlayerState? other)
    {
        ulong connectionId = self.Session.ConnectionId;
        if (other is null || ReferenceEquals(other, self))
        {
            return this.Refuse(connectionId, DuelResult.NotFound, null);
        }

        ulong now = _clock.CurrentTick;
        Guid key = self.Session.CharacterId;
        _ = _sent.TryGetValue(key, out (ulong First, ulong Second, ulong Third) sent);

        // The three ticks are the last invitations, newest first; the third one still inside the minute fills the limit.
        DuelResult refusal = sent.Third != 0UL && now - sent.Third < this.ChallengeWindowTicks ? DuelResult.RateLimited : this.CheckPair(self, other);
        if (refusal == DuelResult.None && (_byConnection.ContainsKey(connectionId) || _byConnection.ContainsKey(other.Session.ConnectionId)))
        {
            refusal = DuelResult.Busy;
        }

        if (refusal != DuelResult.None)
        {
            return this.Refuse(connectionId, refusal, other);
        }

        _sent[key] = (Math.Max(now, 1UL), sent.First, sent.Second);
        ActiveDuel duel = new(++_nextId == 0 ? ++_nextId : _nextId, connectionId, other.Session.ConnectionId, now + ((ulong)InviteSeconds * _tickRate));
        _duels.Add(duel);
        _byConnection[connectionId] = duel;
        _byConnection[other.Session.ConnectionId] = duel;
        _chatOffers.Enqueue(new ChatOffer(other.Session.ConnectionId, self.Session.PlayerNetworkId, self.Session.CharacterName));
        this.QueueStatus(duel);
        return DuelResult.None;
    }

    // Everything an invitation needs, except that neither is in another duel: accept runs it again.
    private DuelResult CheckPair(PlayerState a, PlayerState b)
    {
        if (!_allowed)
        {
            return DuelResult.NotHere;
        }

        if (a.IsDead || b.IsDead || !_simulation.Entities.HasTransform(a.Entity) || !_simulation.Entities.HasTransform(b.Entity))
        {
            return DuelResult.Dead;
        }

        // Nobody is there to answer (ADR-124 D7).
        if (a.IsLingering || b.IsLingering)
        {
            return DuelResult.Busy;
        }

        ulong now = _clock.CurrentTick;
        if (a.IsInCombat(now, _tickRate, CombatWindowSeconds) || b.IsInCombat(now, _tickRate, CombatWindowSeconds))
        {
            return DuelResult.InCombat;
        }

        // Creative and god mode fill health every tick, so such a fight could not be lost.
        if (a.IsCreative || a.IsGodMode || b.IsCreative || b.IsGodMode)
        {
            return DuelResult.Busy;
        }

        // ADR-097: a player in a guild war takes no duel.
        if (a.Bout is not null and not DuelFighter || b.Bout is not null and not DuelFighter ||
            _isTrading(a.Session.ConnectionId) || _isTrading(b.Session.ConnectionId))
        {
            return DuelResult.Busy;
        }

        if (_blocks() is { } blocks &&
            (blocks.IsBlocking(a.Session.ConnectionId, b.Session.CharacterName) || blocks.IsBlocking(b.Session.ConnectionId, a.Session.CharacterName)))
        {
            return DuelResult.Blocked;
        }

        float reach = ReachTiles * _tileSize;
        return Vector2.DistanceSquared(this.PositionOf(a), this.PositionOf(b)) > reach * reach ? DuelResult.TooFar : DuelResult.None;
    }

    private Vector2 PositionOf(PlayerState state) => _simulation.Entities.GetTransform(state.Entity).Position;

    private void Hold(ActiveDuel duel, int side, PlayerState state, PlayerState opponent)
    {
        DuelFighter fighter = new(duel, state, opponent);
        fighter.Hold(
            _simulation.Entities.GetHealth(state.Entity).Current,
            _statusEffects.TryGetBuffer(state.Entity, out StatusEffectBuffer buffer) ? buffer.ActiveEffects : default);
        duel.Fighters[side] = fighter;
        state.Bout = fighter;
        _onStarted(state);
    }

    private void Restore(DuelFighter fighter)
    {
        PlayerState state = fighter.State;
        state.Bout = null;
        if (!_simulation.Entities.IsAlive(state.Entity))
        {
            return;
        }

        HealthComponent health = _simulation.Entities.GetHealth(state.Entity);
        _simulation.Entities.SetHealth(state.Entity, new HealthComponent(MathF.Min(fighter.Health, health.Max), health.Max));
        _simulation.MarkDirty(state.Entity, EntityDirtyMask.Health);
        state.CurrentMana = MathF.Min(fighter.Mana, state.Stats.MaxMana);
        state.Stamina.Sync(MathF.Min(fighter.Stamina, state.Stats.MaxStamina), fighter.Exhausted);
        state.LastCombatDamageTick = fighter.LastCombatDamageTick;
        if (_statusEffects.TryGetBuffer(state.Entity, out StatusEffectBuffer buffer))
        {
            buffer.Restore(fighter.Effects);
        }
        else if (!fighter.Effects.IsEmpty)
        {
            _statusEffects.Attach(state.Entity).Restore(fighter.Effects);
        }

        _simulation.MarkDirty(state.Entity, EntityDirtyMask.Custom);

        state.IsStatsDirty = true;
        state.IsPersistenceDirty = true;
    }

    // Whether a side has been outside the ring for too long; keeps the clocks and tells both when one leaves or returns.
    private bool CheckRing(ActiveDuel duel, ulong now, out int loser)
    {
        float radius = RingTiles * _tileSize;
        bool changed = false;
        loser = -1;
        for (int side = 0; side < 2; side++)
        {
            PlayerState state = duel.Fighters[side]!.State;
            bool outside = _simulation.Entities.HasTransform(state.Entity) &&
                Vector2.DistanceSquared(this.PositionOf(state), duel.Center) > radius * radius;
            if (outside == (duel.OutSinceTick[side] != 0UL))
            {
                if (outside && now - duel.OutSinceTick[side] >= (ulong)ReturnSeconds * _tickRate)
                {
                    loser = side;
                    return true;
                }

                continue;
            }

            duel.OutSinceTick[side] = outside ? now : 0UL;
            changed = true;
        }

        if (changed)
        {
            this.QueueStatus(duel);
        }

        return false;
    }

    private void QueueStatus(ActiveDuel duel)
    {
        this.Send(duel, 0, DuelResult.None);
        this.Send(duel, 1, DuelResult.None);
    }

    private void Send(ActiveDuel duel, int side, DuelResult result)
    {
        ulong connectionId = duel.ConnectionOf(side);
        if (!_players.TryGetByConnection(connectionId, out _))
        {
            return;
        }

        _ = _players.TryGetByConnection(duel.ConnectionOf(1 - side), out PlayerState? other);
        ulong now = _clock.CurrentTick;
        ulong out0 = duel.OutSinceTick[side];
        _outbound.Pending.DuelStatuses.Add(new OutboundDuelStatus(
            connectionId,
            new DuelStatusSnapshot(
                duel.Phase,
                result,
                side == 1,
                other?.Session.PlayerNetworkId ?? 0UL,
                duel.Center.X,
                duel.Center.Y,
                RingTiles * _tileSize,
                duel.Phase == DuelPhase.Ended || duel.PhaseEndTick <= now ? 0U : this.Milliseconds(duel.PhaseEndTick - now),
                out0 == 0UL || duel.Phase == DuelPhase.Ended
                    ? 0U
                    : this.Milliseconds(Math.Max(1UL, out0 + ((ulong)ReturnSeconds * _tickRate) - now)))));
    }

    private uint Milliseconds(ulong ticks) => (uint)(ticks * 1000UL / _tickRate);

    private DuelResult Refuse(ulong connectionId, DuelResult result, PlayerState? other)
    {
        _outbound.Pending.DuelStatuses.Add(new OutboundDuelStatus(
            connectionId,
            new DuelStatusSnapshot(
                DuelPhase.Ended,
                result,
                false,
                other?.Session.PlayerNetworkId ?? 0UL,
                0f,
                0f,
                0f,
                0U,
                0U)));
        return result;
    }

    /// <summary>An invitation to mirror in chat.</summary>
    internal readonly record struct ChatOffer(ulong TargetConnectionId, ulong RequesterNetworkId, string RequesterName);
}
