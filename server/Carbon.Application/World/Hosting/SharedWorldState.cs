// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Social;
using Carbon.Abstractions.World;
using Carbon.Application.Achievements;
using Carbon.Application.Parties;
using Carbon.Application.World.Bounties;
using Carbon.Application.World.Caverns;
using Carbon.Application.World.Codex;
using Carbon.Application.World.Rift;
using Carbon.Contracts.Social.Notices;
using Carbon.Maps.Building.Structures;

namespace Carbon.Application.World.Hosting;

/// <summary>
/// What the worlds of one server share, made before the first of them. A part that is built after the worlds, because it
/// needs them, has a slot here; a slot nobody fills means the host runs without that part.
/// </summary>
/// <param name="towerStore">Where the progress of the tower's climbers is kept.</param>
/// <param name="bounties">The bounty board of the worlds; <see langword="null"/> where no contract store runs.</param>
public sealed class SharedWorldState(ITowerStore towerStore, SharedBounties? bounties = null)
{
    /// <summary>Gets the bounty board of the worlds.</summary>
    public SharedBounties? Bounties { get; } = bounties;

    private Construction.BuildRights? _rights;

    /// <summary>Gets the tower progress of the server's climbers (ADR-095).</summary>
    internal Tower.TowerLedger TowerLedger { get; } = new(towerStore);

    /// <summary>Gets who only looks on, in any world (ADR-202 D11).</summary>
    internal Players.SpectatorRoll Spectators { get; } = new();

    /// <summary>Gets the Codex cache, so that a zone transfer keeps the state at once (ADR-079).</summary>
    public CodexTransferCache CodexCache { get; } = new();

    /// <summary>Gets the event switch of the worlds (ADR-109).</summary>
    public Seasons.SeasonSwitch SeasonSwitch { get; } = new();

    /// <summary>Gets the build and door rights of the worlds.</summary>
    internal Construction.BuildRights BuildRights => _rights ??= new(this.Household);

    /// <summary>Gets who owns as one in a local world (ADR-204 D5); empty on a server.</summary>
    public Household Household { get; } = new();

    /// <summary>Gets the cooldowns of characters between worlds.</summary>
    internal Combat.CooldownLedger Cooldowns { get; } = new();

    /// <summary>Gets the rift gold owed to members who were away.</summary>
    internal Rift.RiftPayouts RiftPayouts { get; } = new();

    /// <summary>Gets the count of character saves in flight (the guild vault waits on it, ADR-085).</summary>
    internal Persistence.CharacterWriteLedger CharacterWrites { get; } = new();

    /// <summary>Gets the cave entrances of the terrains, which a cavern shares with the ground above it.</summary>
    internal CaveEntranceBook CaveEntrances { get; } = new();

    /// <summary>Gets the unpaid world boss claims (ADR-102).</summary>
    internal WorldBoss.BossClaimBoard BossClaims { get; } = new();

    /// <summary>Gets the chat system lines (ADR-058 D9).</summary>
    public Late<ISystemNoticeService> Notices { get; } = new();

    /// <summary>Gets the chat block lists; without them nobody blocks anybody.</summary>
    public Late<IChatBlockList> BlockList { get; } = new();

    /// <summary>Gets who hears players entering and leaving.</summary>
    public Late<IPlayerPresenceObserver> Presence { get; } = new();

    /// <summary>Gets the domain lifecycle observer, called outside the world lock (ADR-069).</summary>
    public Late<IWorldLifecycleObserver> LifecycleObserver { get; } = new();

    /// <summary>Gets the post that carries what a rift could not put in a bag (ADR-120).</summary>
    public Late<ISystemMail> SystemMail { get; } = new();

    /// <summary>Gets the one achievement ledger of the worlds (ADR-108).</summary>
    public Late<AchievementLedger> Achievements { get; } = new();

    /// <summary>Gets the storage of the ledger's book; the directory's flush saves through it.</summary>
    public Late<AchievementStorage> AchievementStorage { get; } = new();

    /// <summary>Gets who is in a party with whom, as the worlds read it (ADR-101).</summary>
    internal Late<IPartyRoster> Parties { get; } = new();

    /// <summary>Gets the roster a rift offer is made from.</summary>
    internal Late<PartyRoster> PartyRoster { get; } = new();

    /// <summary>Gets what sends the party vitals out.</summary>
    internal Late<PartyHeartbeat> PartyHeartbeat { get; } = new();

    /// <summary>Gets what tells a line to the players of every world; without it a world tells only its own.</summary>
    internal Late<Action<SystemNoticeKind, string[]>> EveryWorld { get; } = new();

    /// <summary>Gets the world each playing connection is in, over all the worlds (ADR-200 D5 counts them).</summary>
    internal ConcurrentDictionary<ulong, string> ConnectionWorlds { get; } = new();

    /// <summary>Fills the party slots (boot, before players connect).</summary>
    /// <param name="roster">The roster of the server.</param>
    /// <param name="heartbeat">What sends the party vitals out.</param>
    public void JoinParties(PartyRoster roster, PartyHeartbeat heartbeat)
    {
        ArgumentNullException.ThrowIfNull(roster);
        ArgumentNullException.ThrowIfNull(heartbeat);
        this.Parties.Set(roster);
        this.PartyRoster.Set(roster);
        this.PartyHeartbeat.Set(heartbeat);
    }
}
