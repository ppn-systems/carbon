// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Social;
using Carbon.Application.World.Defence;
using Carbon.Application.World.Players;
using Carbon.Application.World.War;
using Carbon.Combat.War;
using Carbon.Contracts.Social;
using Carbon.Maps.Generators;

namespace Carbon.Application.World;

/// <summary>The guild war battlefield (ADR-097): the world that holds <see cref="GuildWarService"/>.</summary>
public sealed partial class AuthoritativeWorld
{
    private readonly Dictionary<Guid, (CharacterRecord Home, uint MatchId)> _warArrivals = new();
    private readonly List<GuildWarMove> _warMoves = new(32);
    private GuildWarService? _war;
    private Action<GuildWarMove>? _onWarMove;

    /// <summary>Gets whether this world is the guild war battlefield.</summary>
    public bool IsWarWorld => string.Equals(this.GeneratorKind, WorldGeneratorFactory.WarfieldKind, StringComparison.OrdinalIgnoreCase);

    internal GuildWarService? War => _war;

    /// <summary>Starts the guild war in this world. Call once at boot.</summary>
    internal async Task AttachGuildWarAsync(IGuildWarRoster roster, IGuildWarStore? store, Action<GuildWarMove> onMove)
    {
        GuildWarService war = new(
            _players, _simulation, _statusEffects, this.TileSize, this.TickRate, () => _currentTick, _outbound, roster, store, _time, _logger)
        {
            Won = state => this.OnAchievementDeedLocked(state, AchievementDeed.GuildWarWon),
        };
        if (store is not null)
        {
            long now = _time.GetUtcNow().ToUnixTimeMilliseconds();
            war.LoadResults(await store.LoadResultsSinceAsync(now - (now % 86_400_000L)).ConfigureAwait(false));
        }

        lock (_gate)
        {
            _onWarMove = onMove;
            _war = war;
        }
    }

    /// <summary>The next entry of <paramref name="home"/>'s character is a fighter of that war.</summary>
    internal void ExpectWarFighter(CharacterRecord home, uint matchId)
    {
        lock (_gate)
        {
            _warArrivals[home.Id] = (home, matchId);
        }
    }

    /// <summary>A move into the war did not happen.</summary>
    internal void WarArrivalFailed(uint matchId, Guid characterId, ulong connectionId)
    {
        lock (_gate)
        {
            _ = _warArrivals.Remove(characterId);
            _war?.ArrivalFailedLocked(matchId, characterId, connectionId);
        }
    }

    /// <summary>
    /// Gets whether the player may be taken to a war: alive, and in no duel, trade or vault operation. A tower run or any
    /// other instance is its own world and is refused by the caller.
    /// </summary>
    internal bool IsFreeForWar(ulong connectionId)
    {
        lock (_gate)
        {
            return _players.TryGetByConnection(connectionId, out PlayerState? state) && this.IsFreeForWarLocked(state);
        }
    }

    private bool IsFreeForWarLocked(PlayerState state) =>
        !state.IsDead && state.Bout is null &&
        !_playerTrade.TryGetSession(state.Session.ConnectionId, out _) &&
        !_guildVault.IsBusy(state.Session.ConnectionId) &&
        !_persistence.IsHeld(state.SourceCharacter.Id) &&
        !this.IsDefendingLocked(state);

    // ADR-096: whoever is holding a base against a running battle stays there.
    private bool IsDefendingLocked(PlayerState state)
    {
        for (int i = 0; i < _defence.Battles.Count; i++)
        {
            DefenceBattle battle = _defence.Battles[i];
            if (this.IsDefenderNearLocked(state, battle.OwnerId, battle.PostX, battle.PostY))
            {
                return true;
            }
        }

        return false;
    }

    private void AttachWarFighterLocked(PlayerState state)
    {
        if (_war is not null && _warArrivals.Remove(state.SourceCharacter.Id, out (CharacterRecord Home, uint MatchId) arrival))
        {
            _war.EnterLocked(state, arrival.Home, arrival.MatchId);
        }
    }

    // After the tick, outside the lock: moves lock other worlds, and offers go through chat.
    private void DispatchGuildWar()
    {
        if (_war is not { } war)
        {
            return;
        }

        while (war.TryTakeOffer(out GuildWarService.Offer offer))
        {
            this.RaiseWarOffer(war, offer);
        }

        lock (_gate)
        {
            war.TakeMovesLocked(_warMoves);
        }

        for (int i = 0; i < _warMoves.Count; i++)
        {
            _onWarMove?.Invoke(_warMoves[i]);
        }

        _warMoves.Clear();
    }

    // Its own method: the answer's closure must not be built on the ticks that raise nothing.
    private void RaiseWarOffer(GuildWarService war, GuildWarService.Offer offer)
    {
        ulong target = offer.ConnectionId;
        GuildWarAction action = offer.OnAccept;
        _ = this.Notices?.Offer(
            target,
            offer.Kind,
            TimeSpan.FromSeconds(offer.Kind == SystemNoticeKind.GuildWarChallenge ? GuildWarRules.ChallengeSeconds : GuildWarRules.SignUpSeconds),
            accept =>
            {
                // Declining a sign-up is simply not signing up.
                if (accept || action == GuildWarAction.Accept)
                {
                    _ = war.SubmitAsync(target, accept ? action : GuildWarAction.Decline, string.Empty).AsTask();
                }
            },
            offer.GuildName);
    }
}
