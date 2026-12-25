// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Social;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Application.World.StatusEffects;
using Carbon.Combat;
using Carbon.Combat.War;
using Carbon.Contracts.Common;
using Carbon.Contracts.Social;
using Carbon.Maps.War;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.War;

/// <summary>
/// Scheduled guild wars (ADR-097): challenge, answer, sign-up, fight and result, one state machine per war. It lives in
/// the battlefield world: commands are drained and clocks run on that world's tick, under its lock. Players of other
/// worlds are only named here; the moves in and out are queued and run after the tick by the world directory.
/// </summary>
internal sealed partial class GuildWarService
{
    /// <summary>Gets or sets who hears a fighter on the winning side (ADR-108).</summary>
    public Action<PlayerState>? Won { get; set; }

    /// <summary>
    /// Gets or sets whether a player is in creative or god mode and so may not sign up. Asked off this world's lock: the
    /// player stands in another world.
    /// </summary>
    public Func<ulong, bool>? Unfit { get; set; }

    /// <summary>
    /// Gets or sets whether a player can be taken to a war right now. Asked off this world's lock, as <see cref="Unfit"/> is.
    /// </summary>
    public Func<ulong, bool>? IsReady { get; set; }

    /// <summary>Seconds between two attempts to send a fighter home.</summary>
    private const int ReturnRetrySeconds = 5;

    private readonly WorldCommandQueue _commands = new();
    private readonly Func<WorldCommand, WorldMutationOutcome> _execute;
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly StatusEffectService _statusEffects;
    private readonly float _tileSize;
    private readonly ushort _tickRate;
    private readonly IWorldClock _clock;
    private readonly OutboundTickBuffer _outbound;
    private readonly PlayerProtection _protection;
    private readonly IGuildWarRoster _roster;
    private readonly IGuildWarStore? _store;
    private readonly TimeProvider _time;
    private readonly ILogger? _logger;
    private readonly List<GuildWarMatch> _matches = new(WarfieldLayout.ArenaCount);
    private readonly List<GuildWarResultRecord> _results = new(16);
    private readonly List<GuildWarMember> _online = new(64);
    private readonly List<GuildWarMove> _moves = new(32);
    private readonly Queue<Offer> _offers = new();
    private readonly Queue<RollCall> _rollCalls = new();

    // Pairs of guilds whose last challenge came to nothing, and when they may try again. Not saved.
    private readonly Dictionary<(Guid, Guid), DateTimeOffset> _cooldowns = [];
    private Task _saves = Task.CompletedTask;
    private uint _nextId;

    public GuildWarService(
        PlayerRegistry players,
        WorldSimulation simulation,
        StatusEffectService statusEffects,
        float tileSize,
        ushort tickRate,
        IWorldClock clock,
        OutboundTickBuffer outbound,
        IGuildWarRoster roster,
        IGuildWarStore? store,
        TimeProvider time,
        ILogger? logger,
        PlayerProtection protection)
    {
        _protection = protection ?? throw new ArgumentNullException(nameof(protection));
        _players = players ?? throw new ArgumentNullException(nameof(players));
        _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
        _statusEffects = statusEffects ?? throw new ArgumentNullException(nameof(statusEffects));
        _tileSize = tileSize;
        _tickRate = tickRate == 0 ? (ushort)30 : tickRate;
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _outbound = outbound ?? throw new ArgumentNullException(nameof(outbound));
        _roster = roster ?? throw new ArgumentNullException(nameof(roster));
        _store = store;
        _time = time ?? throw new ArgumentNullException(nameof(time));
        _logger = logger;
        _execute = this.Execute;
    }

    /// <summary>Gets the number of wars, ended ones with fighters still on the field included.</summary>
    internal int Count => _matches.Count;

    /// <summary>Gets the task of the result saves.</summary>
    public Task Saves => _saves;

    public ValueTask<WorldMutationOutcome> SubmitAsync(ulong connectionId, GuildWarAction action, string targetTag) =>
        _commands.SubmitTargetedAsync(WorldCommandKind.GuildWarCommand, connectionId, 0UL, new Request(action, targetTag ?? string.Empty, action == GuildWarAction.SignUp && this.Unfit?.Invoke(connectionId) == true));

    public void FailPendingCommands() => _commands.FailAll(OpStatus.Conflict);

    public void DrainLocked() => _commands.Drain(_execute);

    /// <summary>Gets the doors a stopping server closes; while closed, no war is declared or joined.</summary>
    public ShutdownDoors Doors { get; init; } = new();

    /// <summary>Takes in today's results (boot), for the daily limits.</summary>
    public void LoadResults(IReadOnlyList<GuildWarResultRecord> results)
    {
        _results.Clear();
        _results.AddRange(results);
    }

    /// <summary>Takes the next Accept/Decline line to raise (call outside the world lock).</summary>
    public bool TryTakeOffer(out Offer offer) => _offers.TryDequeue(out offer);

    /// <summary>Takes the queued moves (call under the world lock).</summary>
    public void TakeMovesLocked(List<GuildWarMove> output)
    {
        output.AddRange(_moves);
        _moves.Clear();
    }

    /// <summary>Applies one request.</summary>
    /// <returns><see cref="GuildWarResult.None"/> when taken, else why not (also sent to the player).</returns>
    public GuildWarResult ApplyLocked(ulong connectionId, GuildWarAction action, string targetTag, bool unfit = false)
    {
        // Leaving works for a fighter who is already out of the guild.
        if (action == GuildWarAction.Leave && _players.TryGetByConnection(connectionId, out PlayerState? here) && here.Bout is WarFighter mine)
        {
            this.LeaveLocked(mine);
            return GuildWarResult.None;
        }

        if (!_roster.TryGetMember(connectionId, out GuildWarMember member))
        {
            return this.Refuse(connectionId, GuildWarResult.NoGuild);
        }

        if (this.Doors.IsClosed && action is GuildWarAction.Challenge or GuildWarAction.Accept or GuildWarAction.SignUp)
        {
            return this.Refuse(connectionId, GuildWarResult.Busy);
        }

        GuildWarMatch? match = this.OpenMatchOf(member.GuildId);
        bool officer = member.Rank is GuildRank.Leader or GuildRank.Officer;
        return action switch
        {
            GuildWarAction.Challenge => !officer ? this.Refuse(connectionId, GuildWarResult.NotOfficer)
                : match is not null ? this.Refuse(connectionId, GuildWarResult.Busy)
                : this.Challenge(connectionId, member, targetTag),
            GuildWarAction.Accept or GuildWarAction.Decline => !officer ? this.Refuse(connectionId, GuildWarResult.NotOfficer)
                : match is not { Phase: GuildWarPhase.Challenged } ? this.Refuse(connectionId, GuildWarResult.NotFound)
                : match.SideOf(member.GuildId) == 1 ? this.Answer(connectionId, match, action == GuildWarAction.Accept)
                : action == GuildWarAction.Decline && targetTag.Length == 0 ? this.Withdraw(match)
                : this.Refuse(connectionId, GuildWarResult.NotFound),
            GuildWarAction.SignUp => match is not { Phase: GuildWarPhase.SignUp }
                ? this.Refuse(connectionId, GuildWarResult.NotFound)
                : unfit ? this.Refuse(connectionId, GuildWarResult.Busy)
                : this.SignUp(match, member),
            GuildWarAction.Leave => match is { Phase: GuildWarPhase.SignUp } && match.Sides[match.SideOf(member.GuildId)].SignedUp.Remove(member.CharacterId)
                ? this.Changed(match)
                : this.Refuse(connectionId, GuildWarResult.NotFound),
            GuildWarAction.None => this.Refuse(connectionId, GuildWarResult.NotFound),
            _ => this.Refuse(connectionId, GuildWarResult.NotFound),
        };
    }

    /// <summary>A fighter walks out: they are sent home and cannot come back.</summary>
    public void LeaveLocked(WarFighter fighter)
    {
        if (fighter.Leaving)
        {
            return;
        }

        fighter.Leaving = true;
        _ = fighter.Match.Sides[fighter.Side].SignedUp.Remove(fighter.State.SourceCharacter.Id);
        this.AskReturn(fighter, _clock.CurrentTick);
    }

    /// <summary>A player entered the battlefield world: attaches them to the war that moved them here.</summary>
    public void EnterLocked(PlayerState state, CharacterRecord? home, uint matchId)
    {
        if (home is null)
        {
            return;
        }

        for (int i = 0; i < _matches.Count; i++)
        {
            GuildWarMatch match = _matches[i];
            if (match.Id != matchId || !match.Arriving.Remove(home.Id, out int side))
            {
                continue;
            }

            WarFighter fighter = new(match, side, state, home);
            if (match.Sides[side].TryAdd(fighter))
            {
                state.Bout = fighter;
                state.PendingPickupLootId = 0UL;
                state.HasPendingAttack = false;
                if (match.Dropped.Remove(home.Id, out (int Side, ulong DownUntilTick, ulong DroppedTick) dropped) && match.Phase == GuildWarPhase.Fighting)
                {
                    this.Stand(fighter);

                    // Reconnecting does not shorten the wait.
                    fighter.DownUntilTick = dropped.DownUntilTick > _clock.CurrentTick ? dropped.DownUntilTick : 0UL;
                }
            }

            return;
        }
    }

    /// <summary>A move into the war did not happen.</summary>
    public void ArrivalFailedLocked(uint matchId, Guid characterId, ulong connectionId)
    {
        for (int i = 0; i < _matches.Count; i++)
        {
            if (_matches[i].Id == matchId && _matches[i].Arriving.Remove(characterId))
            {
                _ = this.Refuse(connectionId, GuildWarResult.Busy);
                return;
            }
        }
    }

    /// <summary>A fighter left the world, for any reason. Call after their record was taken.</summary>
    public void RemoveLocked(PlayerState state)
    {
        if (state.Bout is not WarFighter fighter)
        {
            return;
        }

        GuildWarMatch match = fighter.Match;
        match.Sides[fighter.Side].Remove(fighter);
        state.Bout = null;
        _protection.EndLocked(state);

        // Gone without asking to: the connection dropped.
        if (match.Phase == GuildWarPhase.Fighting && !fighter.Leaving)
        {
            match.Dropped[state.SourceCharacter.Id] = (fighter.Side, fighter.DownUntilTick, _clock.CurrentTick);
        }

        // What they cast goes with them: it is scaled to the war's share only while they are an opponent.
        GuildWarSide others = match.Sides[1 - fighter.Side];
        for (int i = 0; i < others.Count; i++)
        {
            PlayerState other = others.Fighters[i]!.State;
            if (_statusEffects.RemoveByCaster(other.Entity, state.Entity))
            {
                other.IsStatsDirty = true;
            }
        }
    }

    /// <summary>
    /// Brings a fighter down for <see cref="GuildWarRules.RespawnSeconds"/>: nobody dies (ADR-097 D5). Only a fall by the
    /// other side's hand scores.
    /// </summary>
    public void DownLocked(PlayerState state, bool byEnemy)
    {
        if (state.Bout is not WarFighter fighter)
        {
            return;
        }

        bool fighting = fighter.IsFighting;
        this.SetHealth(state, 1f);
        this.ClearEffects(state);
        if (!fighting)
        {
            return;
        }

        fighter.DownUntilTick = _clock.CurrentTick + ((ulong)GuildWarRules.RespawnSeconds * _tickRate);
        this.Stop(state);
        if (byEnemy)
        {
            fighter.Match.Board.AddDown(1 - fighter.Side);
        }

        this.Send(fighter.Match);
    }

    private WorldMutationOutcome Execute(WorldCommand command)
    {
        Request request = (Request)command.Payload!;
        return new WorldMutationOutcome(OpStatus.Ok, (uint)this.ApplyLocked(command.ConnectionId, request.Action, request.TargetTag, request.Unfit));
    }

    private GuildWarMatch? OpenMatchOf(Guid guildId)
    {
        for (int i = 0; i < _matches.Count; i++)
        {
            if (_matches[i].Phase != GuildWarPhase.Ended && _matches[i].SideOf(guildId) >= 0)
            {
                return _matches[i];
            }
        }

        return null;
    }

    private int FreeArena()
    {
        for (int arena = 0; arena < WarfieldLayout.ArenaCount; arena++)
        {
            bool taken = false;
            for (int i = 0; i < _matches.Count; i++)
            {
                taken |= _matches[i].Arena == arena;
            }

            if (!taken)
            {
                return arena;
            }
        }

        return -1;
    }

    private GuildWarResult Challenge(ulong connectionId, in GuildWarMember member, string targetTag)
    {
        if (!_roster.TryGetGuild(member.GuildId, out GuildWarGuild own) ||
            !_roster.TryGetGuildByTag(targetTag, out GuildWarGuild target) || target.GuildId == own.GuildId)
        {
            return this.Refuse(connectionId, GuildWarResult.NotFound);
        }

        if (this.OpenMatchOf(target.GuildId) is not null ||
            (_cooldowns.TryGetValue(Pair(own.GuildId, target.GuildId), out DateTimeOffset until) && _time.GetUtcNow() < until))
        {
            return this.Refuse(connectionId, GuildWarResult.Busy);
        }

        _online.Clear();
        _roster.CollectOnline(target.GuildId, _online);
        if (_online.Count == 0)
        {
            return this.Refuse(connectionId, GuildWarResult.OpponentOffline);
        }

        GuildWarMatch match = new(++_nextId, own, target) { PhaseEndTick = _clock.CurrentTick + ((ulong)GuildWarRules.ChallengeSeconds * _tickRate) };
        _matches.Add(match);
        for (int i = 0; i < _online.Count; i++)
        {
            if (_online[i].Rank is GuildRank.Leader or GuildRank.Officer)
            {
                _offers.Enqueue(new Offer(_online[i].ConnectionId, SystemNoticeKind.GuildWarChallenge, GuildWarAction.Accept, own.Name, own.Tag));
            }
        }

        this.Send(match);
        return GuildWarResult.None;
    }

    private GuildWarResult Answer(ulong connectionId, GuildWarMatch match, bool accept)
    {
        if (!accept)
        {
            this.End(match, GuildWarResult.Declined);
            this.CoolDown(match);
            return GuildWarResult.None;
        }

        // An open challenge holds no arena, or a few unanswered ones would block every war.
        int arena = this.FreeArena();
        if (arena < 0)
        {
            // The challenge stays open; the answer used up the chat line, so it is offered again.
            _offers.Enqueue(new Offer(connectionId, SystemNoticeKind.GuildWarChallenge, GuildWarAction.Accept, match.Sides[0].Guild.Name, match.Sides[0].Guild.Tag));
            return this.Refuse(connectionId, GuildWarResult.NoArena);
        }

        match.Arena = arena;
        match.Phase = GuildWarPhase.SignUp;
        match.PhaseEndTick = _clock.CurrentTick + ((ulong)GuildWarRules.SignUpSeconds * _tickRate);
        for (int side = 0; side < 2; side++)
        {
            _online.Clear();
            _roster.CollectOnline(match.Sides[side].Guild.GuildId, _online);
            for (int i = 0; i < _online.Count; i++)
            {
                _offers.Enqueue(new Offer(_online[i].ConnectionId, SystemNoticeKind.GuildWarSignUp, GuildWarAction.SignUp, match.Sides[1 - side].Guild.Name, string.Empty));
            }
        }

        this.Send(match);
        return GuildWarResult.None;
    }

    // The challengers take their challenge back.
    private GuildWarResult Withdraw(GuildWarMatch match)
    {
        this.End(match, GuildWarResult.Cancelled);
        this.CoolDown(match);
        return GuildWarResult.None;
    }

    private void CoolDown(GuildWarMatch match) =>
        _cooldowns[Pair(match.Sides[0].Guild.GuildId, match.Sides[1].Guild.GuildId)] =
            _time.GetUtcNow().AddSeconds(GuildWarRules.ChallengeCooldownSeconds);

    private static (Guid, Guid) Pair(Guid a, Guid b) => a.CompareTo(b) < 0 ? (a, b) : (b, a);

    private GuildWarResult SignUp(GuildWarMatch match, in GuildWarMember member)
    {
        GuildWarSide side = match.Sides[match.SideOf(member.GuildId)];
        if (side.SignedUp.Contains(member.CharacterId))
        {
            return GuildWarResult.None;
        }

        if (!GuildWarRules.HasWaited(member.JoinedUnixSeconds, _time.GetUtcNow().ToUnixTimeSeconds()))
        {
            return this.Refuse(member.ConnectionId, GuildWarResult.TooNew);
        }

        if (side.SignedUp.Count >= GuildWarRules.MaxPerSide)
        {
            return this.Refuse(member.ConnectionId, GuildWarResult.TeamFull);
        }

        side.SignedUp.Add(member.CharacterId);
        return this.Changed(match);
    }

    private GuildWarResult Changed(GuildWarMatch match)
    {
        this.Send(match);
        return GuildWarResult.None;
    }

    private void SetHealth(PlayerState state, float health)
    {
        HealthComponent hp = _simulation.Entities.GetHealth(state.Entity);
        _simulation.Entities.SetHealth(state.Entity, new HealthComponent(MathF.Min(health, hp.Max), hp.Max));
        _simulation.MarkDirty(state.Entity, EntityDirtyMask.Health);
        state.IsStatsDirty = true;
    }

    private void ClearEffects(PlayerState state)
    {
        if (_statusEffects.TryGetBuffer(state.Entity, out Carbon.Combat.Statuses.StatusEffectBuffer buffer))
        {
            buffer.Clear();
        }
    }

    private void Stop(PlayerState state)
    {
        state.PendingDirection = default;
        state.IsPendingJump = false;
        state.HasPendingAttack = false;
        if (_simulation.Entities.HasVelocity(state.Entity))
        {
            _simulation.Entities.GetVelocity(state.Entity).Linear = default;
            _simulation.MarkDirty(state.Entity, EntityDirtyMask.Velocity);
        }
    }

    // Full vitals in the camp: the start of the fight and every time a downed fighter stands up.
    private void Stand(WarFighter fighter)
    {
        PlayerState state = fighter.State;
        fighter.DownUntilTick = 0UL;
        this.ClearEffects(state);
        this.SetHealth(state, float.MaxValue);
        state.CurrentMana = state.Stats.MaxMana;
        state.Stamina.Sync(state.Stats.MaxStamina, false);
        (int x, int y) = WarfieldLayout.GetCampTile(fighter.Match.Arena, fighter.Side);
        Transform2D transform = _simulation.Entities.GetTransform(state.Entity);
        _simulation.Entities.SetTransform(state.Entity, transform with { Position = new Vector2((x + 0.5f) * _tileSize, (y + 0.5f) * _tileSize) });
        _simulation.MarkDirty(state.Entity, EntityDirtyMask.Transform);
        this.Stop(state);
        _protection.GrantLocked(state, FairFightRules.WarProtectionSeconds); // After the effects were cleared (ADR-124 D1).
    }

    private GuildWarResult Refuse(ulong connectionId, GuildWarResult result)
    {
        _outbound.Pending.GuildWarStatuses.Add(new OutboundGuildWarStatus(
            connectionId,
            new GuildWarStatusSnapshot(GuildWarPhase.None, result, string.Empty, string.Empty, false, false, 0, 0, 0, 0, 0, 0,
                GuildWarFlagOwner.Neutral, GuildWarFlagOwner.Neutral, GuildWarFlagOwner.Neutral, 0U, 0U, 0)));
        return result;
    }

    /// <summary>
    /// An Accept/Decline line to raise; accepting sends <paramref name="OnAccept"/>. Declining a challenge names
    /// <paramref name="ChallengerTag"/>, so an old line never withdraws the guild's own challenge.
    /// </summary>
    internal readonly record struct Offer(
        ulong ConnectionId, SystemNoticeKind Kind, GuildWarAction OnAccept, string GuildName, string ChallengerTag);

    /// <summary>Members to check off the world lock for whether they are free; <paramref name="Busy"/> gets those who are not.</summary>
    internal sealed record RollCall(GuildWarMatch Match, List<GuildWarMember> Members, HashSet<Guid> Busy);

    private sealed record Request(GuildWarAction Action, string TargetTag, bool Unfit);
}
