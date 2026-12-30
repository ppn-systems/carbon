// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.Social.Guilds;
using Carbon.Abstractions.World.Lifecycle;
using Carbon.Application.Data.Stores.Social;
using Carbon.Application.World.Core;
using Carbon.Application.World.Core.Combat;
using Carbon.Application.World.Core.Text;
using Carbon.Application.World.Deeds;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.War.Diplomacy;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.War.Arena;

/// <summary>
/// The battlefield's side of the guild war (ADR-097): it starts the wars of this world, and leads into them what happens
/// to the world. Until they have started there is no war.
/// </summary>
/// <param name="gate">The world's lock.</param>
/// <param name="ground">What the wars are fought on.</param>
/// <param name="deeds">A won war counts.</param>
/// <param name="time">The clock of the daily limits.</param>
/// <param name="logger">Hears of a save that failed.</param>
/// <param name="notices">Raises the lines, when the server has chat.</param>
/// <param name="doors">A stopping server declares no war.</param>
internal sealed class WarfieldService(
    Lock gate, WarGround ground, PlayerDeeds deeds, TimeProvider time, ILogger logger, NoticeBoard notices,
    ShutdownDoors doors) : IWarRoster, IClosesWithWorld
{
    private readonly WarArrivals _arrivals = new();
    private GuildWarDispatch? _dispatch;

    /// <summary>Gets the wars, once <see cref="OpenGuildWarsAsync"/> has run; else <see langword="null"/>.</summary>
    public GuildWarService? War { get; private set; }

    /// <inheritdoc/>
    public void FailPending() => this.War?.Inbox.FailPending();

    /// <inheritdoc/>
    public void CloseLocked()
    {
    }

    /// <summary>Starts the guild war in this world. Call once at boot, when the guilds are loaded.</summary>
    public async Task OpenGuildWarsAsync(IGuildWarRoster roster, GuildWarStore store, WarRecruits recruits, GuildWarMover mover)
    {
        ArgumentNullException.ThrowIfNull(store);
        GuildWarResults results = new(store, roster, time, logger);
        GuildWarService war = new(
            ground, roster, results, time, recruits, state => deeds.RecordDeed(state, AchievementDeed.GuildWarWon), doors);
        await results.LoadTodayAsync().ConfigureAwait(false);
        lock (gate)
        {
            _dispatch = new GuildWarDispatch(gate, war, mover, notices);
            this.War = war;
        }
    }

    /// <summary>Takes down a guild war fighter, who never dies on the battlefield. Call under the world lock.</summary>
    public void DownLocked(PlayerState state, bool byEnemy) => this.War?.Fighters.DownLocked(state, byEnemy);

    /// <summary>The next entry of <paramref name="home"/>'s character is a fighter of that war.</summary>
    public void ExpectWarFighter(CharacterRecord home, uint matchId)
    {
        lock (gate)
        {
            _arrivals.Expect(home, matchId);
        }
    }

    /// <summary>A move into the war did not happen.</summary>
    public void WarArrivalFailed(uint matchId, Guid characterId, ulong connectionId)
    {
        lock (gate)
        {
            _arrivals.Forget(characterId);
            this.War?.Fighters.ArrivalFailedLocked(matchId, characterId, connectionId);
        }
    }

    /// <summary>Takes a leaving player out of the war this world fights.</summary>
    public void RemoveWarFighterLocked(PlayerState state) => this.War?.Fighters.RemoveLocked(state);

    public void AttachWarFighterLocked(PlayerState state)
    {
        if (this.War is { } war)
        {
            _arrivals.AttachLocked(state, war.Fighters);
        }
    }

    // After the tick, outside the lock: moves lock other worlds, and offers go through chat.
    public void DispatchGuildWar() => _dispatch?.Run();
}
