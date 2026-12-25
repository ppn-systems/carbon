// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.PlayerTrade;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Social;

namespace Carbon.Application.World.Duels;

/// <summary>
/// Consensual duels (ADR-084): the queue and the order of steps. Invitation, countdown and fight are one state machine per
/// pair, and a player is in at most one. From acceptance each side holds the values it had (<see cref="DuelFighter"/>),
/// and every end puts them back. Damage between fighters is resolved by the world.
/// </summary>
internal sealed class DuelService : IWorldDuelService
{
    private readonly WorldCommandQueue _commands = new();
    private readonly Func<WorldCommand, WorldMutationOutcome> _execute;
    private readonly Action<ulong, ulong, bool> _answer;
    private readonly PlayerRegistry _players;
    private readonly IWorldClock _clock;
    private readonly ushort _tickRate;
    private readonly ChatInvitations _invitations;
    private readonly DuelAnnouncer _announcer;
    private readonly DuelRing _ring;
    private readonly DuelTable _duels;
    private readonly DuelEnding _ending;
    private readonly DuelRequests _requests;

    public DuelService(
        PlayerRegistry players, IWorldClock clock, ushort tickRate, DuelPairCheck pair,
        ChatInvitations invitations, DuelAnnouncer announcer, DuelHold hold, DuelRing ring)
    {
        _players = players;
        _clock = clock;
        _tickRate = tickRate;
        _invitations = invitations;
        _announcer = announcer;
        _ring = ring;
        _duels = new DuelTable(tickRate);
        _ending = new DuelEnding(_duels, hold, announcer, winner => this.Won?.Invoke(winner));
        _requests = new DuelRequests(_duels, pair, ring, hold, _ending, announcer, tickRate);
        _execute = this.Execute;
        _answer = (connectionId, challenger, accept) =>
            _ = this.SubmitDuelCommandAsync(connectionId, accept ? DuelAction.Accept : DuelAction.Decline, challenger).AsTask();
    }

    /// <summary>Gets or sets who hears a duel's winner (ADR-108).</summary>
    public Action<PlayerState>? Won { get; set; }

    /// <summary>Gets the doors a stopping server closes; while closed, no duel is offered or accepted.</summary>
    public ShutdownDoors Doors { get; init; } = new();

    /// <summary>Gets the number of invitations and running duels.</summary>
    internal int Count => _duels.Count;

    /// <summary>Gets the number of characters whose challenges are still counted against the limit.</summary>
    internal int ChallengerCount => _requests.ChallengerCount;

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitDuelCommandAsync(ulong connectionId, DuelAction action, ulong targetNetworkId) =>
        _commands.SubmitTargetedAsync(WorldCommandKind.DuelCommand, connectionId, targetNetworkId, (ushort)action, 0, 0);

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
            if (!_duels.TryGet(connectionId, out ActiveDuel? mine))
            {
                return _announcer.Refusal(connectionId, DuelResult.NotFound, null);
            }

            _ending.Leave(mine, connectionId);
            return DuelResult.None;
        }

        _ = _players.TryGetByNetworkId(targetNetworkId, out PlayerState? other);
        if (this.Doors.IsClosed && action is DuelAction.Invite or DuelAction.Accept)
        {
            return _announcer.Refusal(connectionId, DuelResult.Cancelled, other);
        }

        return action == DuelAction.Invite ? this.Invite(self, other) : _requests.Answer(self, other, action != DuelAction.Decline, _clock.CurrentTick);
    }

    /// <summary>Runs the clocks and the ring. Call on the tick, under the world lock. Allocation-free.</summary>
    public void TickLocked()
    {
        ulong now = _clock.CurrentTick;
        if (_requests.ChallengerCount > 0 && now % _tickRate == 0UL)
        {
            _requests.Forget(now);
        }

        for (int i = _duels.Count - 1; i >= 0; i--)
        {
            this.Advance(_duels[i], now);
        }
    }

    /// <summary>A player leaves the world: a fight is lost by them, an invitation is withdrawn. Call under the world lock.</summary>
    public void RemovePlayerLocked(ulong connectionId)
    {
        if (_duels.TryGet(connectionId, out ActiveDuel? duel))
        {
            _ending.Leave(duel, connectionId);
        }
    }

    /// <summary>Calls off the duel of <paramref name="state"/>, if it is in countdown or fight, restoring both first.</summary>
    public void CancelLocked(PlayerState state)
    {
        if (state.Bout is DuelFighter fighter)
        {
            _ending.Finish(fighter.Duel, -1, DuelResult.Cancelled);
        }
    }

    /// <summary>Calls off everything (server shutting down). Call under the world lock.</summary>
    public void CancelAllLocked()
    {
        while (_duels.Count > 0)
        {
            _ending.Finish(_duels[^1], -1, DuelResult.Cancelled);
        }
    }

    /// <summary><paramref name="state"/> was brought to 0 HP or finished off: a fight is lost, a countdown is called off.</summary>
    public void DefeatLocked(PlayerState state)
    {
        if (state.Bout is DuelFighter fighter)
        {
            ActiveDuel duel = fighter.Duel;
            bool fighting = duel.Phase == DuelPhase.Fighting;
            _ending.Finish(
                duel,
                fighting ? 1 - duel.SideOf(state.Session.ConnectionId) : -1,
                fighting ? DuelResult.None : DuelResult.Cancelled);
        }
    }

    private DuelResult Invite(PlayerState self, PlayerState? other)
    {
        DuelResult result = _requests.Invite(self, other, _clock.CurrentTick);
        if (result == DuelResult.None)
        {
            _invitations.Add(new ChatInvitation(
                other!.Session.ConnectionId,
                self.Session.PlayerNetworkId,
                self.Session.CharacterName,
                SystemNoticeKind.DuelInvite,
                ActiveDuel.InviteSeconds,
                _answer));
        }

        return result;
    }

    private void Advance(ActiveDuel duel, ulong now)
    {
        if (duel.Phase == DuelPhase.Invited)
        {
            if (now >= duel.PhaseEndTick)
            {
                _ending.Finish(duel, -1, DuelResult.Expired);
            }

            return;
        }

        int loser = _ring.Track(duel, now, out bool crossed);
        if (loser >= 0)
        {
            _ending.Finish(duel, 1 - loser, DuelResult.None);
            return;
        }

        if (crossed)
        {
            _announcer.Both(duel);
        }

        if (now >= duel.PhaseEndTick)
        {
            if (duel.Phase == DuelPhase.Fighting)
            {
                _ending.Finish(duel, -1, DuelResult.Draw);
                return;
            }

            duel.StartFight(now);
            _announcer.Both(duel);
        }
        else if (now % _tickRate == 0UL)
        {
            _announcer.Both(duel);
        }
    }

    private WorldMutationOutcome Execute(WorldCommand command)
    {
        ulong target = ((ulong)(uint)command.TileY << 32) | (uint)command.TileX;
        DuelResult result = this.ApplyLocked(command.ConnectionId, (DuelAction)command.Arg0, target);
        return new WorldMutationOutcome(OpStatus.Ok, (uint)result);
    }
}
