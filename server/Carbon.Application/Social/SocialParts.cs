// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.Achievements;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Social;
using Carbon.Abstractions.Social.Guilds;
using Carbon.Abstractions.Social.Vault;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Commerce;
using Carbon.Abstractions.World.Lifecycle;
using Carbon.Application.Data.Stores.Identity;
using Carbon.Application.Data.Stores.Social;
using Carbon.Application.Social.Applications;
using Carbon.Application.Social.Directory;
using Carbon.Application.Social.Friends;
using Carbon.Application.Social.Guilds;
using Carbon.Application.Social.Membership;
using Carbon.Application.Social.Membership.Operations;
using Carbon.Application.Social.Presence;
using Carbon.Application.Social.State;
using Carbon.Application.Social.Vault;
using Carbon.Application.World.Core.Text;
using Carbon.Economy.Vault;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Carbon.Application.Social;

/// <summary>
/// Friends and guilds (ADR-060), built from their parts: each port is served by whoever owns the subject. One gate
/// guards all social state (<see cref="SocialState.Gate"/>); no store call runs under it and no world lock is taken.
/// Friend, guild and tag packets go out after the gate is released; system lines may be raised under it, because
/// <see cref="ISystemNoticeService"/> only reads the chat roster and queues the send.
/// </summary>
public sealed class SocialParts : IDisposable
{
    private readonly SocialState _state;
    private readonly GuildTurns _turns = new();
    private readonly GuildRegistry _registry;
    private readonly GuildApplicationBook _applications;

    /// <summary>Initializes a new instance of the <see cref="SocialParts"/> class.</summary>
    /// <param name="rules">Request limits and offer lifetime.</param>
    /// <param name="sink">Outbound friend and guild packets.</param>
    /// <param name="notices">System lines and Accept/Decline offers (chat).</param>
    /// <param name="mask">Masked words; guild names and tags may not contain one.</param>
    /// <param name="stores">Saved friends and guilds, or <see langword="null"/> to keep them in memory only.</param>
    /// <param name="createCostGold">Gold it costs to found a guild (economy).</param>
    /// <param name="blocks">Chat block lists: a blocked player's requests and invites are never delivered.</param>
    /// <param name="gold">Charges the founding cost (the world); <see langword="null"/> makes founding free.</param>
    /// <param name="time">Clock (tests pass a fake).</param>
    /// <param name="logger">Store failures.</param>
    /// <param name="vault">Saved guild vaults (ADR-085); <see langword="null"/> turns the vault off.</param>
    /// <param name="vaultWorld">The world half of a vault operation.</param>
    /// <param name="vaultConfig">Guild levels and withdrawal rules (economy).</param>
    /// <param name="characters">Saved characters, which tell when an offline applicant was last seen.</param>
    public SocialParts(
        SocialRules rules,
        ISocialOutboundSink sink,
        ISystemNoticeService notices,
        ChatProfanityMask mask,
        SocialStores? stores,
        Func<long> createCostGold,
        IChatBlockList? blocks = null,
        IGoldFeeCollector? gold = null,
        TimeProvider? time = null,
        ILogger? logger = null,
        GuildVaultStore? vault = null,
        IPreparedStepWorld<GuildVaultTicket>? vaultWorld = null,
        Func<GuildConfig>? vaultConfig = null,
        CharacterStore? characters = null)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(sink);
        ArgumentNullException.ThrowIfNull(notices);
        ArgumentNullException.ThrowIfNull(mask);
        ArgumentNullException.ThrowIfNull(createCostGold);
        time ??= TimeProvider.System;
        _state = new SocialState(notices, stores, logger ?? NullLogger.Instance, time);
        _applications = new GuildApplicationBook(_state.Saves);
        _registry = new GuildRegistry(_state, _applications);
        GuildSeats seats = new(_state, _registry);
        ShownCharacters shown = new(_state);
        SocialOffers offers = new(_state, blocks);

        FriendshipLedger friendships = new(stores?.Friends, _state.Saves);
        FriendMessages friendMessages = new(_state, sink, shown);
        FriendLists friendLists = new(_state, friendships, friendMessages, time);
        FriendAnswering friendAnswering = new(_state, friendMessages, friendships, time);
        FriendService friends = new(
            new FriendRequesting(_state, rules, friendLists, offers, friendAnswering, time),
            new FriendRemoving(_state, friendLists, friendMessages, friendships));

        GuildDirectoryQueries directory = new(_registry, _applications, shown);
        GuildMessages guildMessages = new(_state, _registry, shown, directory, sink, createCostGold);
        ApplicationMessages applicationMessages = new(_state, _registry, _applications, shown, sink);
        GuildActorGate actors = new(_state, seats);
        GuildJoining joining = new(_state, _registry, guildMessages, time);
        GuildNameRules names = new(mask);
        GuildMemberTargets targets = new(_state, actors);
        GuildApplicants applicants = new(_state, seats, _applications, shown, characters);
        GuildApplicationService applicationService = new(
            new GuildApplicationFiling(_state, rules, _registry, _applications, applicationMessages, directory, time),
            new GuildApplicationCancelling(_state, _registry, _applications, applicationMessages, directory),
            new GuildApplicationAccepting(_state, actors, _applications, applicants, joining, guildMessages, applicationMessages),
            new GuildApplicationDeclining(_state, actors, _applications, applicationMessages));

        // A server without a vault has none of its parts, and nothing to leave behind.
        Func<ulong, Guid, ValueTask<bool>> mayEmpty = vault is null
            ? static (_, _) => ValueTask.FromResult(true)
            : new VaultLeftBehind(_state, vault).AllowsEmptyingAsync;
        IGuildVaultService vaultRequests = new NoGuildVault();
        if (vault is not null && vaultWorld is not null)
        {
            VaultRecords records = new(vault, _state.Logger);
            VaultMessages vaultMessages = new(sink);
            VaultViewers viewers = new(_state, seats, records, vaultMessages);
            VaultOperation operation = new(
                vaultWorld, vaultConfig ?? (static () => new GuildConfig()), time, records, viewers, vaultMessages);
            vaultRequests = new VaultRequests(_state, seats, _turns, operation, records, vaultMessages);
        }

        GuildMembershipService membership = new(
            new MembershipTurns(_state, seats, _turns, mayEmpty),
            new GuildLeaving(_state, _registry, actors, guildMessages, applicationMessages),
            new GuildExpelling(_state, targets, _registry, guildMessages, applicationMessages),
            new GuildRanking(_state, targets, guildMessages, applicationMessages),
            new GuildLeadHandingOver(_state, targets, guildMessages, applicationMessages),
            new GuildDisbanding(_state, _registry, actors, guildMessages, applicationMessages));
        GuildInviteAnswering inviteAnswering = new(_state, _registry, joining, guildMessages, applicationMessages);
        GuildService guilds = new(
            new GuildFounding(_state, _registry, guildMessages, applicationMessages, names, new FoundingFee(gold, createCostGold), time),
            new GuildInviting(_state, rules, actors, joining, offers, inviteAnswering, time),
            new GuildNoticeSetting(_state, actors, names, guildMessages));

        this.Requests = new SocialRequests(
            friends, guilds, membership, applicationService, new GuildDirectoryRequesting(_state, directory, sink), vaultRequests);
        this.Presence = new SocialPresence(
            _state,
            _registry,
            friendLists,
            friendMessages,
            guildMessages,
            new GuildWelcome(_state, _registry, guildMessages, applicationMessages),
            time);
        this.GuildChannel = new GuildChatChannel(_state, seats, guildMessages);
        this.WarRoster = new GuildWarMembers(_state, _registry, seats);
        this.Flushing = new SocialFlushing(_state, time);
    }

    /// <summary>Gets what players ask of friends and guilds.</summary>
    public ISocialService Requests { get; }

    /// <summary>Gets who hears of players entering and leaving.</summary>
    public IPlayerPresenceObserver Presence { get; }

    /// <summary>Gets who hears the Guild chat channel.</summary>
    public IGuildChannel GuildChannel { get; }

    /// <summary>Gets what the guild war asks of the guilds.</summary>
    public IGuildWarRoster WarRoster { get; }

    /// <summary>Gets what writes the queued saves.</summary>
    public SocialFlushing Flushing { get; }

    /// <summary>
    /// Gets or sets where friends and guild membership are counted (ADR-108). It is handed over after the parts are
    /// built, because what announces an achievement asks <see cref="GuildChannel"/>.
    /// </summary>
    public IAchievementRecorder? Achievements
    {
        get => _state.Achievements;
        set => _state.Achievements = value;
    }

    /// <summary>Gets the number of guilds.</summary>
    internal int GuildCount => _registry.Count;

    /// <summary>Loads what was saved (boot, before any player enters).</summary>
    /// <param name="guilds">The guilds.</param>
    /// <param name="applications">The pending applications to join them.</param>
    public void Load(IReadOnlyList<GuildRecord> guilds, IReadOnlyList<GuildApplicationRecord>? applications = null)
    {
        _registry.Load(guilds);
        _registry.LoadApplications(applications ?? []);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _turns.Dispose();
        _state.Dispose();
    }
}
