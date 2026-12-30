// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.Social.Guilds;
using Carbon.Application.World.Core.Time;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Steps;
using Carbon.Application.World.War.Arena;
using Carbon.Combat.War;
using Carbon.Contracts.Social.GuildWars;

namespace Carbon.Application.World.War.Matches;

/// <summary>
/// The fighters on the field: who enters, leaves, is brought down, stands up again and is thrown out. Only used under the
/// war world's lock.
/// </summary>
/// <param name="matches">The wars of this world.</param>
/// <param name="bodies">The fighters' bodies.</param>
/// <param name="telling">Tells what changed.</param>
/// <param name="roster">Who is still of which guild.</param>
/// <param name="wayHome">Sends a fighter home.</param>
/// <param name="protection">A fighter who leaves loses their protection.</param>
/// <param name="ticks">The current tick.</param>
internal sealed class GuildWarFighters(
    GuildWarMatches matches, WarBodies bodies, GuildWarTelling telling, IGuildWarRoster roster, GuildWarWayHome wayHome,
    PlayerProtection protection, WorldTicks ticks)
{
    /// <summary>A player entered the battlefield world: attaches them to the war that moved them here.</summary>
    public void EnterLocked(PlayerState state, CharacterRecord? home, uint matchId)
    {
        if (home is null || matches.Find(matchId) is not { } match || !match.War.Travellers.Arrive(home.Id, out int side))
        {
            return;
        }

        WarFighter fighter = new(match, side, state, home);
        if (match.Sides[side].TryAdd(fighter))
        {
            state.Bout = fighter;
            state.PendingPickupLootId = 0UL;
            state.HasPendingAttack = false;
            if (match.War.Travellers.Rejoin(home.Id, out GuildWarDrop dropped))
            {
                bodies.Stand(fighter);

                // Reconnecting does not shorten the wait.
                fighter.DownUntilTick = dropped.DownUntilTick > ticks.Now ? dropped.DownUntilTick : 0UL;
            }
        }
    }

    /// <summary>A move into the war did not happen.</summary>
    public void ArrivalFailedLocked(uint matchId, System.Guid characterId, ulong connectionId)
    {
        if (matches.Find(matchId)?.War.Travellers.GiveUp(characterId) == true)
        {
            _ = telling.Refuse(connectionId, GuildWarResult.Busy);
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
        protection.EndLocked(state);

        // Gone without asking to: the connection dropped.
        if (!fighter.Leaving)
        {
            _ = match.War.Travellers.Drop(state.SourceCharacter.Id, fighter.Side, fighter.DownUntilTick, ticks.Now);
        }

        // What they cast goes with them: it is scaled to the war's share only while they are an opponent.
        GuildWarSide others = match.Sides[1 - fighter.Side];
        for (int i = 0; i < others.Count; i++)
        {
            bodies.StripCast(others.Fighters[i]!.State, state);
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
        bodies.SetHealth(state, 1f);
        bodies.ClearEffects(state);
        if (!fighting)
        {
            return;
        }

        fighter.DownUntilTick = ticks.Now + ticks.Of(GuildWarRules.RespawnSeconds);
        bodies.Stop(state);
        if (byEnemy)
        {
            fighter.Match.War.Board.AddDown(1 - fighter.Side);
        }

        telling.Send(fighter.Match);
    }

    /// <summary>Stands up whoever has waited long enough.</summary>
    public void StandUpDue(GuildWarMatch match)
    {
        for (int side = 0; side < 2; side++)
        {
            for (int i = 0; i < match.Sides[side].Count; i++)
            {
                WarFighter fighter = match.Sides[side].Fighters[i]!;
                if (fighter.DownUntilTick != 0UL && ticks.Now >= fighter.DownUntilTick)
                {
                    bodies.Stand(fighter);
                    telling.Send(match);
                }
            }
        }
    }

    /// <summary>Sends home whoever is no longer a member of the guild of their side.</summary>
    public void EjectFormerMembers(GuildWarMatch match)
    {
        for (int side = 0; side < 2; side++)
        {
            for (int i = 0; i < match.Sides[side].Count; i++)
            {
                WarFighter fighter = match.Sides[side].Fighters[i]!;
                if (!fighter.Leaving &&
                    (!roster.TryGetMember(fighter.State.Session.ConnectionId, out GuildWarMember member) || !match.Sides[side].IsOwn(member)))
                {
                    wayHome.LeaveLocked(fighter);
                }
            }
        }
    }
}
