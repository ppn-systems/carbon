// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;
using Carbon.Contracts.Identity.Characters;
using Carbon.Contracts.Social.Notices;
using Carbon.Abstractions.Social;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.World.Arenas;
using Carbon.Application.World.Sessions;

namespace Carbon.Application.World;

/// <summary>
/// Which connection plays in which world. A character is taken out of one world and put into another under
/// <see cref="Gate"/>, so it is never read or live twice. <see cref="Gate"/> is taken before the lock of a world.
/// </summary>
internal sealed class WorldSessions
{
    private readonly ConcurrentDictionary<ulong, string> _connectionWorld;
    private readonly IReadOnlyList<AuthoritativeWorld> _worldList;
    private readonly IReadOnlyDictionary<string, AuthoritativeWorld> _worlds;
    private readonly string _defaultWorldId;
    private readonly Persistence.CharacterWriteLedger _characterWrites;
    private readonly ShutdownDoors _doors;
    private readonly Hosting.SharedWorldState _shared;

    public WorldSessions(
        IReadOnlyList<AuthoritativeWorld> worldList,
        IReadOnlyDictionary<string, AuthoritativeWorld> worlds,
        string defaultWorldId,
        Hosting.SharedWorldState shared,
        ShutdownDoors doors,
        IReadOnlyList<ArenaReturn> arenaReturns)
    {
        this.ArenaReturns = arenaReturns;
        _connectionWorld = shared.ConnectionWorlds;
        this.Announcer = new PresenceAnnouncer(_connectionWorld.ContainsKey, shared.Presence);
        _shared = shared;
        _worldList = worldList;
        _worlds = worlds;
        _defaultWorldId = defaultWorldId;
        _characterWrites = shared.CharacterWrites;
        _doors = doors;
    }

    /// <summary>Gets the ways back from the arena worlds, asked who still has a place in one.</summary>
    public IReadOnlyList<ArenaReturn> ArenaReturns { get; }

    /// <summary>Gets the lock under which a player changes worlds.</summary>
    public Lock Gate { get; } = new();

    /// <summary>Gets who tells the observers (the chat roster, ADR-058) about players entering and leaving.</summary>
    public PresenceAnnouncer Announcer { get; }

    /// <summary>Gets or sets the world every character enters, for developers.</summary>
    public string? DebugEntryWorldId { get; set; }

    /// <summary>The world holding the connection, or the starter default.</summary>
    public AuthoritativeWorld WorldOf(ulong connectionId) =>
        this.TryGetWorldOf(connectionId, out AuthoritativeWorld? world) ? world : _worlds[_defaultWorldId];

    public bool TryGetWorldOf(ulong connectionId, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out AuthoritativeWorld? world)
    {
        world = null;
        return _connectionWorld.TryGetValue(connectionId, out string? worldId) && _worlds.TryGetValue(worldId, out world);
    }

    /// <summary>The world of that id, for the desk that is asked about one by name.</summary>
    public bool TryGetWorld(string worldId, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out AuthoritativeWorld? world) =>
        _worlds.TryGetValue(worldId, out world);

    /// <summary>Records the world a connection moved to. Call under <see cref="Gate"/>.</summary>
    public void MovedLocked(ulong connectionId, AuthoritativeWorld world) => _connectionWorld[connectionId] = world.WorldId;

    public EnterWorldOutcome TryEnter(ulong connectionId, CharacterRecord character, CharacterLook? look, long? saveStamp)
    {
        ArgumentNullException.ThrowIfNull(character);

        // A hero of the household wears the look the world keeps: the profile's is for making one (ADR-204 D4).
        if (_shared.Household.Includes(character.Id))
        {
            look = null;
        }

        // Entering the world finishes a sign-in, and a stopping server takes no new ones.
        if (_doors.IsClosed)
        {
            return new EnterWorldOutcome(OpStatus.Forbidden, 0, 0, 0, 0, 0, 0, 0, 0, 0);
        }

        EnterWorldOutcome outcome;
        List<ulong> ended = [];
        lock (this.Gate)
        {
            outcome = this.EnterNewestLocked(connectionId, ref character, look, saveStamp, ended);

            // The newest connection wins: the older ones leave before it arrives, also when it has to try once more.
            foreach (ulong older in ended)
            {
                _ = _connectionWorld.TryRemove(older, out _);
                this.Announcer.Left(older);
            }

            if (outcome.Status == OpStatus.Ok)
            {
                this.Announcer.Entered(connectionId, character.Id, character.Name, outcome.PlayerNetworkId, outcome.Power, outcome.ClassId);
            }
        }

        this.Announcer.Tell();
        return outcome with { EndedConnections = ended };
    }

    public bool Leave(ulong connectionId)
    {
        bool left;

        // Under the gate: a journey in progress finishes first, so the player is left in the world they arrived in.
        lock (this.Gate)
        {
            left = this.LeaveLocked(connectionId);
        }

        this.Announcer.Tell();
        return left;
    }

    /// <summary>The owner of a local world steps out of it to play another hero (ADR-204 D3).</summary>
    public OpStatus LeaveForAnotherHero(ulong connectionId)
    {
        OpStatus status;
        lock (this.Gate)
        {
            status = this.MayLeaveForAnotherLocked(connectionId);
            if (status == OpStatus.Ok)
            {
                _ = this.LeaveLocked(connectionId);
            }
        }

        this.Announcer.Tell();
        return status;
    }

    private OpStatus MayLeaveForAnotherLocked(ulong connectionId)
    {
        if (!this.TryGetWorldOf(connectionId, out AuthoritativeWorld? world) || !world.TryGetSessionByConnection(connectionId, out ConnectedPlayerSession? session))
        {
            return OpStatus.NotFound;
        }

        for (int i = 0; i < _worldList.Count; i++)
        {
            if (_worldList[i].HoldsAnybodyBut(connectionId))
            {
                return OpStatus.Forbidden;
            }
        }

        if (!_shared.Household.Includes(session!.CharacterId))
        {
            return OpStatus.Forbidden;
        }

        if (world.IsRiftWorld || world.IsTowerWorld)
        {
            return OpStatus.OutOfRange;
        }

        return world.IsFighting(connectionId) ? OpStatus.Conflict : OpStatus.Ok;
    }

    /// <summary>Removes what a kicked or banned account left behind, in every world.</summary>
    public void Expel(Guid accountId)
    {
        lock (this.Gate)
        {
            for (int i = 0; i < _worldList.Count; i++)
            {
                _worldList[i].ExpelAccount(accountId);
            }
        }
    }

    public bool IsAccountOnline(Guid accountId)
    {
        if (accountId == Guid.Empty)
        {
            return false;
        }

        for (int i = 0; i < _worldList.Count; i++)
        {
            if (_worldList[i].IsAccountOnline(accountId))
            {
                return true;
            }
        }

        return false;
    }

    public bool TryGetPendingSnapshot(Guid characterId, out CharacterRecord? character)
    {
        for (int i = 0; i < _worldList.Count; i++)
        {
            if (_worldList[i].TryGetPendingCharacterSnapshot(characterId, out character))
            {
                return true;
            }
        }

        character = null;
        return false;
    }

    private bool LeaveLocked(ulong connectionId)
    {
        this.Announcer.Left(connectionId);
        return _connectionWorld.TryRemove(connectionId, out string? worldId)
            && _worlds.TryGetValue(worldId, out AuthoritativeWorld? world)
            && world.LeaveWorld(connectionId);
    }

    // Ends every session of the character in any world, then enters with what the newest of them held. A conflict (a
    // commit holds the bag elsewhere, or a save finished after the row was read) asks the caller to read again.
    private EnterWorldOutcome EnterNewestLocked(
        ulong connectionId, ref CharacterRecord character, CharacterLook? look, long? saveStamp, List<ulong> endedConnections)
    {
        Guid characterId = character.Id;

        // Choosing another character in a fight quits this one like any other way of leaving (ADR-124 D5).
        if (_connectionWorld.TryGetValue(connectionId, out string? playingId)
            && _worlds.TryGetValue(playingId, out AuthoritativeWorld? playing)
            && playing.WouldLingerOnSwitch(connectionId, characterId))
        {
            _ = this.LeaveLocked(connectionId);
        }

        if (AuthoritativeWorld.ResumeOrRefuse(_worldList, connectionId, character, look, out AuthoritativeWorld? resumedIn) is { } resumedOrRefused)
        {
            if (resumedIn is not null)
            {
                this.BindToLocked(connectionId, resumedIn);
            }

            return resumedOrRefused;
        }

        CharacterRecord peek = this.TryGetPendingSnapshot(characterId, out CharacterRecord? live) ? live! : character;
        string peekTarget = this.EntryWorldOf(peek);
        for (int i = 0; i < _worldList.Count; i++)
        {
            if (_worldList[i].IsSaveHeld(characterId) && !string.Equals(_worldList[i].WorldId, peekTarget, StringComparison.OrdinalIgnoreCase))
            {
                return new EnterWorldOutcome(OpStatus.Conflict, 0, 0, 0, 0, 0, 0, 0, 0, 0);
            }
        }

        CharacterRecord? newest = null;
        bool fromSession = false;
        for (int i = 0; i < _worldList.Count; i++)
        {
            List<ulong> sessions = _worldList[i].EndSessionsOf(characterId);
            bool ended = sessions.Count > 0;
            foreach (ulong session in sessions)
            {
                if (session != connectionId)
                {
                    endedConnections.Add(session);
                }
            }

            if (_worldList[i].TryGetPendingCharacterSnapshot(characterId, out CharacterRecord? pending) && pending is not null &&
                (ended || newest is null || (!fromSession && pending.UpdatedAtUtc > newest.UpdatedAtUtc)))
            {
                newest = pending;
                fromSession |= ended;
            }
        }

        if (newest is null && saveStamp is { } stamp && stamp != _characterWrites.FinishedCount(characterId))
        {
            return new EnterWorldOutcome(OpStatus.Conflict, 0, 0, 0, 0, 0, 0, 0, 0, 0);
        }

        character = newest ?? character;

        // ADR-097: nobody logs in onto the battlefield.
        for (int i = 0; i < this.ArenaReturns.Count; i++)
        {
            character = this.ArenaReturns[i].LeaveEnded(character);
        }

        character = this.LeaveCavernsIfDead(character);
        string targetId = this.EntryWorldOf(character);

        if (_connectionWorld.TryGetValue(connectionId, out string? previousId)
            && !string.Equals(previousId, targetId, StringComparison.OrdinalIgnoreCase)
            && _worlds.TryGetValue(previousId, out AuthoritativeWorld? previousWorld))
        {
            _ = previousWorld.LeaveWorld(connectionId);
        }

        AuthoritativeWorld target = _worlds[targetId];
        EnterWorldOutcome outcome = target.Admission.Admit(connectionId, character, look, unsaved: newest is not null);
        if (outcome.Status != OpStatus.Ok)
        {
            return outcome;
        }

        _connectionWorld[connectionId] = target.WorldId;
        for (int i = 0; i < _worldList.Count; i++)
        {
            if (!ReferenceEquals(_worldList[i], target))
            {
                _worldList[i].HandOn(characterId);
            }
        }

        return outcome;
    }

    // ADR-124 D6: the connection now plays in the world the lingering player stood in.
    private void BindToLocked(ulong connectionId, AuthoritativeWorld world)
    {
        if (_connectionWorld.TryGetValue(connectionId, out string? previousId)
            && !string.Equals(previousId, world.WorldId, StringComparison.OrdinalIgnoreCase)
            && _worlds.TryGetValue(previousId, out AuthoritativeWorld? previousWorld))
        {
            _ = previousWorld.LeaveWorld(connectionId);
        }

        _connectionWorld[connectionId] = world.WorldId;
    }

    private string EntryWorldOf(CharacterRecord character) =>
        this.DebugEntryWorldId ?? (!string.IsNullOrWhiteSpace(character.WorldId) && _worlds.TryGetValue(character.WorldId, out AuthoritativeWorld? saved) && !saved.IsWarWorld
            ? saved.WorldId
            : _defaultWorldId);

    // ADR-031 D6, ADR-076 D5: who logged out dead in the caverns rises at the sanctuary, not at a cave down there.
    private CharacterRecord LeaveCavernsIfDead(CharacterRecord character) =>
        character.CurrentHealth <= 0f
        && !string.IsNullOrWhiteSpace(character.WorldId)
        && _worlds.TryGetValue(character.WorldId, out AuthoritativeWorld? saved)
        && saved.IsCavern
            ? character with { WorldId = _defaultWorldId, HasReturnPosition = false }
            : character;

    /// <summary>Reads the vitals of the player on <paramref name="connectionId"/> from the world that holds it.</summary>
    public bool TryReadPartyVitals(ulong connectionId, out PartyVitalsSnapshot vitals) =>
        this.WorldOf(connectionId).Features.PartyVitals.TryRead(connectionId, out vitals);

    /// <summary>Tells a line to the players of every world (ADR-102 D1).</summary>
    public void NotifyEveryWorld(SystemNoticeKind kind, string[] args)
    {
        List<ulong> connections = [];
        for (int i = 0; i < _worldList.Count; i++)
        {
            _worldList[i].CollectConnections(connections);
        }

        for (int i = 0; i < connections.Count; i++)
        {
            _shared.Notices.OrNull?.Notify(connections[i], kind, args);
        }
    }
}
