// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Deeds;
using System;
using System.Collections.Generic;
using System.Threading;
using Carbon.Abstractions.World;
using Carbon.Abstractions.Chat;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Persistence;
using Carbon.Application.World.PlayerTrade;
using Carbon.Application.World.Replication;
using Carbon.Application.World.StatusEffects;
using Carbon.Application.World.Storage;
using Carbon.Simulation.World;
using Microsoft.Extensions.Logging;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Social;
using Carbon.Application.World.Players;
using Carbon.Combat.War;
using Carbon.Contracts.Social;

namespace Carbon.Application.World.War;

/// <summary>
/// The battlefield's side of the guild war (ADR-097): it holds the wars of this world, who is on the way to them, and the
/// moves and offers that leave the world after its tick.
/// </summary>
internal sealed class WarfieldService
{
    private readonly Dictionary<Guid, (CharacterRecord Home, uint MatchId)> _warArrivals = new();
    private readonly List<GuildWarMove> _warMoves = new(32);
    private readonly Lock _gate;
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly StatusEffectService _statusEffects;
    private readonly float _tileSize;
    private readonly ushort _tickRate;
    private readonly OutboundTickBuffer _outbound;
    private readonly TimeProvider _time;
    private readonly ILogger _logger;
    private readonly PlayerTradeTable _trades;
    private readonly GuildVaultWorldService _guildVault;
    private readonly CharacterPersistenceService _persistence;
    private readonly IWorldClock _clock;
    private readonly PlayerDeeds _deeds;
    private readonly IBaseDefenders _defenders;
    private readonly Func<ISystemNoticeService?> _notices;
    private readonly PlayerProtection _protection;
    private GuildWarService? _war;
    private GuildWarMover? _mover;

    public ShutdownDoors Doors { get; init; } = new();

    public WarfieldService(
        Lock gate,
        PlayerRegistry players,
        WorldSimulation simulation,
        StatusEffectService statusEffects,
        float tileSize,
        ushort tickRate,
        OutboundTickBuffer outbound,
        TimeProvider time,
        ILogger logger,
        PlayerTradeTable trades,
        GuildVaultWorldService guildVault,
        CharacterPersistenceService persistence,
        IWorldClock clock,
        PlayerDeeds deeds,
        IBaseDefenders defenders,
        Func<ISystemNoticeService?> notices,
        PlayerProtection protection)
    {
        _protection = protection;
        _gate = gate;
        _players = players;
        _simulation = simulation;
        _statusEffects = statusEffects;
        _tileSize = tileSize;
        _tickRate = tickRate;
        _outbound = outbound;
        _time = time;
        _logger = logger;
        _trades = trades;
        _guildVault = guildVault;
        _persistence = persistence;
        _clock = clock;
        _deeds = deeds;
        _defenders = defenders;
        _notices = notices;
    }

    /// <summary>Takes down a guild war fighter, who never dies on the battlefield. Call under the world lock.</summary>
    public void DownLocked(PlayerState state, bool byEnemy) => _war?.Fighters.DownLocked(state, byEnemy);

    /// <summary>Gets the wars, once <see cref="AttachGuildWarAsync"/> has run; else <see langword="null"/>.</summary>
    public GuildWarService? War => _war;

    /// <summary>Starts the guild war in this world. Call once at boot, when the guilds are loaded.</summary>
    public async Task AttachGuildWarAsync(IGuildWarRoster roster, IGuildWarStore store, WarRecruits recruits, GuildWarMover mover)
    {
        ArgumentNullException.ThrowIfNull(store);
        GuildWarResults results = new(store, roster, _time, _logger);
        WarGround ground = new(_players, _simulation, _statusEffects, _protection, _outbound, new WarTicks(_clock, _tickRate), _tileSize);
        GuildWarService war = new(
            ground, roster, results, _time, recruits, state => _deeds.RecordDeed(state, AchievementDeed.GuildWarWon), this.Doors);
        await results.LoadTodayAsync().ConfigureAwait(false);
        lock (_gate)
        {
            _mover = mover;
            _war = war;
        }
    }

    /// <summary>The next entry of <paramref name="home"/>'s character is a fighter of that war.</summary>
    public void ExpectWarFighter(CharacterRecord home, uint matchId)
    {
        lock (_gate)
        {
            _warArrivals[home.Id] = (home, matchId);
        }
    }

    /// <summary>A move into the war did not happen.</summary>
    public void WarArrivalFailed(uint matchId, Guid characterId, ulong connectionId)
    {
        lock (_gate)
        {
            _ = _warArrivals.Remove(characterId);
            _war?.Fighters.ArrivalFailedLocked(matchId, characterId, connectionId);
        }
    }

    /// <summary>
    /// Gets whether the player may be taken to a war: alive, and in no duel, trade or vault operation. A tower run or any
    /// other instance is its own world and is refused by the caller.
    /// </summary>
    public bool IsFreeForWar(ulong connectionId)
    {
        lock (_gate)
        {
            return _players.TryGetByConnection(connectionId, out PlayerState? state) && this.IsFreeForWarLocked(state);
        }
    }

    private bool IsFreeForWarLocked(PlayerState state) =>
        !state.IsDead && !state.IsLingering && state.Bout is null && !state.IsCreative && !state.IsGodMode &&
        !_trades.TryGet(state.Session.ConnectionId, out _) &&
        !_guildVault.IsBusy(state.Session.ConnectionId) &&
        !_persistence.IsHeld(state.SourceCharacter.Id) &&
        !_defenders.IsDefendingLocked(state);

    public void AttachWarFighterLocked(PlayerState state)
    {
        if (_war is not null && _warArrivals.Remove(state.SourceCharacter.Id, out (CharacterRecord Home, uint MatchId) arrival))
        {
            _war.Fighters.EnterLocked(state, arrival.Home, arrival.MatchId);
        }
    }

    // After the tick, outside the lock: moves lock other worlds, and offers go through chat.
    public void DispatchGuildWar()
    {
        if (_war is not { } war)
        {
            return;
        }

        while (war.Offers.TryTake(out GuildWarOffers.Offer offer))
        {
            this.RaiseWarOffer(war, offer);
        }

        while (war.Muster.TryTakeRollCall(out GuildWarMuster.RollCall? call))
        {
            war.Muster.Check(call);
            lock (_gate)
            {
                war.Muster.AnswerLocked(call);
            }
        }

        lock (_gate)
        {
            war.Departures.TakeMovesLocked(_warMoves);
        }

        for (int i = 0; i < _warMoves.Count; i++)
        {
            _ = _mover?.RunAsync(_warMoves[i]);
        }

        _warMoves.Clear();
    }

    // Its own method: the answer's closure must not be built on the ticks that raise nothing.
    private void RaiseWarOffer(GuildWarService war, GuildWarOffers.Offer offer)
    {
        ulong target = offer.ConnectionId;
        GuildWarAction action = offer.OnAccept;
        string challengerTag = offer.ChallengerTag;
        _ = _notices()?.Offer(
            target,
            offer.Kind,
            TimeSpan.FromSeconds(offer.Kind == SystemNoticeKind.GuildWarChallenge ? GuildWarRules.ChallengeSeconds : GuildWarRules.SignUpSeconds),
            accept =>
            {
                // Declining a sign-up is simply not signing up.
                if (accept || action == GuildWarAction.Accept)
                {
                    _ = war.Inbox.SubmitAsync(target, accept ? action : GuildWarAction.Decline, accept ? string.Empty : challengerTag).AsTask();
                }
            },
            offer.GuildName);
    }
}
