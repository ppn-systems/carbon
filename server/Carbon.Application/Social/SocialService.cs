// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.Persistence;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.Achievements;
using Carbon.Progression.Achievements;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Social;
using Carbon.Abstractions.World;
using Carbon.Application.Chat;
using Carbon.Contracts.Social;
using Carbon.Economy.Config;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Carbon.Abstractions.World.Commerce;

namespace Carbon.Application.Social;

/// <summary>
/// Friends and guilds (ADR-060). Keeps the online roster (fed by <see cref="IPlayerPresenceObserver"/>), each online
/// player's friend list (loaded on entry) and every guild (loaded at boot), answers friend and guild commands, sends
/// requests and invites as Accept/Decline system lines (<see cref="ISystemNoticeService.Offer"/>), and serves the Guild
/// chat channel's recipients (<see cref="IGuildChannel"/>). Presence is online/offline only: a zone change is not sent
/// and no location ever leaves the server (owner decision). Runs on network threads and never takes the world lock:
/// one gate guards all social state, and saves run in the order the changes were made. Friend, guild and tag packets go
/// out after the gate is released; system lines may be raised under it, because <see cref="ISystemNoticeService"/>
/// only reads the chat roster and queues the send (it takes no lock this service also takes). The shared state and
/// gate live in <see cref="SocialState"/>; friend commands run in <see cref="FriendCommands"/> and guild commands in
/// <see cref="GuildFounding"/>, <see cref="GuildCommands"/> and <see cref="GuildApplicationCommands"/>, while this class keeps
/// presence (entry, exit, guild chat recipients).
/// </summary>
public sealed partial class SocialService : ISocialService, IGuildChannel, IPlayerPresenceObserver, IDisposable
{
    private readonly ISocialOutboundSink _sink;
    private readonly SocialState _state;
    private readonly FriendCommands _friends;
    private readonly GuildRegistry _registry;
    private readonly GuildBroadcast _broadcast;
    private readonly GuildFounding _founding;
    private readonly GuildCommands _guilds;
    private readonly GuildDirectoryQueries _directory;
    private readonly GuildApplicationCommands _applications;
    private readonly GuildVaultCommands? _vault;
    private readonly TimeProvider _time;

    private static readonly TimeSpan s_shutdownLimit = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan s_shutdownPause = TimeSpan.FromSeconds(1);

    /// <summary>Initializes a new instance of the <see cref="SocialService"/> class.</summary>
    /// <param name="rules">Request limits and offer lifetime.</param>
    /// <param name="sink">Outbound friend and guild packets.</param>
    /// <param name="notices">System lines and Accept/Decline offers (chat).</param>
    /// <param name="mask">Masked words; guild names and tags may not contain one.</param>
    /// <param name="store">Saved friends and guilds, or <see langword="null"/> to keep them in memory only.</param>
    /// <param name="createCostGold">Gold it costs to found a guild (economy).</param>
    /// <param name="blocks">Chat block lists: a blocked player's requests and invites are never delivered.</param>
    /// <param name="gold">Charges the founding cost (the world); <see langword="null"/> makes founding free.</param>
    /// <param name="time">Clock (tests pass a fake).</param>
    /// <param name="logger">Store failures.</param>
    /// <param name="vault">Saved guild vaults (ADR-085); <see langword="null"/> turns the vault off.</param>
    /// <param name="vaultWorld">The world half of a vault operation.</param>
    /// <param name="vaultConfig">Guild levels and withdrawal rules (economy).</param>
    /// <param name="characters">Saved characters, which tell when an offline applicant was last seen.</param>
    public SocialService(
        SocialRules rules,
        ISocialOutboundSink sink,
        ISystemNoticeService notices,
        ChatProfanityMask mask,
        ISocialStore? store,
        Func<long> createCostGold,
        IChatBlockList? blocks = null,
        IGoldFeeCollector? gold = null,
        TimeProvider? time = null,
        ILogger? logger = null,
        IGuildVaultStore? vault = null,
        IGuildVaultWorld? vaultWorld = null,
        Func<GuildConfig>? vaultConfig = null,
        ICharacterStore? characters = null)
    {
        ArgumentNullException.ThrowIfNull(rules);
        _sink = sink ?? throw new ArgumentNullException(nameof(sink));
        ArgumentNullException.ThrowIfNull(notices);
        GuildNameRules names = new(mask ?? throw new ArgumentNullException(nameof(mask)));
        ArgumentNullException.ThrowIfNull(createCostGold);
        _time = time ?? TimeProvider.System;
        _state = new SocialState(notices, store, logger ?? NullLogger.Instance, _time);
        GuildApplicationBook applications = new(_state.Saves);
        _registry = new GuildRegistry(_state, applications);
        _directory = new GuildDirectoryQueries(_state, _registry, applications);
        _broadcast = new GuildBroadcast(_state, _registry, applications, _directory, sink, createCostGold);
        GuildActorGate actors = new(_state, _registry);
        _friends = new FriendCommands(_state, rules, sink, blocks, _time);
        _founding = new GuildFounding(_state, _registry, _broadcast, names, gold, createCostGold, _time);
        _guilds = new GuildCommands(_state, rules, _registry, actors, _broadcast, blocks, names, _time, vault);
        if (vault is not null && vaultWorld is not null)
        {
            _vault = new GuildVaultCommands(_state, _registry, sink, vault, vaultWorld, vaultConfig ?? (static () => new GuildConfig()), _time);
        }

        ApplicantLastSeen lastSeen = new(characters, logger ?? NullLogger.Instance);
        _applications = new GuildApplicationCommands(_state, rules, sink, _registry, actors, applications, _broadcast, _directory, lastSeen, _time);
    }

    /// <summary>Gets or sets where friends and guild membership are counted (ADR-108).</summary>
    public IAchievementRecorder? Achievements
    {
        get => _state.Achievements;
        set => _state.Achievements = value;
    }

    /// <summary>Gets the number of guilds.</summary>
    internal int GuildCount => _registry.Count;

    /// <summary>Loads the saved guilds (boot, before any player enters).</summary>
    /// <param name="guilds">The guilds.</param>
    public void LoadGuilds(IReadOnlyList<GuildRecord> guilds) => _registry.Load(guilds);

    /// <summary>Loads pending guild join applications (boot, right after <see cref="LoadGuilds"/>).</summary>
    /// <param name="applications">The pending applications.</param>
    public void LoadGuildApplications(IReadOnlyList<GuildApplicationRecord> applications) => _applications.LoadApplications(applications);

    /// <inheritdoc/>
    public void OnPlayerEntered(ulong connectionId, Guid characterId, string characterName, ulong networkId, ulong power = 100UL, byte classId = 255)
    {
        ArgumentException.ThrowIfNullOrEmpty(characterName);
        SocialMember member;
        lock (_state.Gate)
        {
            if (_state.ByConnection.TryGetValue(connectionId, out SocialMember? existing) && existing.CharacterId == characterId)
            {
                // A zone change: not a presence change, and never sent (friends see online/offline only).
                return;
            }
        }

        this.OnPlayerLeft(connectionId);
        lock (_state.Gate)
        {
            member = new SocialMember(connectionId, characterId, characterName, Math.Max(100UL, power), classId);
            _state.ByConnection[connectionId] = member;
            _state.ById[characterId] = member;
            _state.ByName[characterName] = member;
            if (_registry.TryGetGuildOfLocked(characterId, out Guild guild))
            {
                guild.Refresh(member, 0L);
            }
        }

        _ = this.LoadAndAnnounceAsync(member);
    }

    /// <inheritdoc/>
    public void OnPlayerLevelChanged(ulong connectionId, Guid characterId, ulong power)
    {
        ulong safePower = Math.Max(100UL, power);
        List<ulong> friendsOnline = [];
        List<(ulong, GuildInfoView)> infos = [];
        string name;
        byte classId;
        lock (_state.Gate)
        {
            if (!_state.ByConnection.TryGetValue(connectionId, out SocialMember? member) || member.CharacterId != characterId)
            {
                return;
            }

            if (member.Power == safePower)
            {
                return;
            }

            member.Power = safePower;
            name = member.Name;
            classId = member.ClassId;
            foreach (Guid friendId in member.Friends.Keys)
            {
                if (_state.ById.TryGetValue(friendId, out SocialMember? friend) &&
                    friend.Friends.TryGetValue(characterId, out FriendRecord? cached))
                {
                    friend.Friends[characterId] = cached with { Power = safePower };
                    friendsOnline.Add(friend.ConnectionId);
                }
            }

            if (_registry.TryGetGuildOfLocked(characterId, out Guild guild))
            {
                guild.Refresh(member, 0L);
                _broadcast.CollectGuildInfosLocked(guild, infos);
            }
        }

        if (friendsOnline.Count > 0)
        {
            _sink.SendFriendPresence(
                System.Runtime.InteropServices.CollectionsMarshal.AsSpan(friendsOnline),
                name,
                online: true,
                safePower,
                classId,
                0L);
        }

        _broadcast.SendInfos(infos);
    }

    /// <inheritdoc/>
    public void OnPlayerLeft(ulong connectionId)
    {
        List<ulong> friendsOnline = [];
        List<(ulong, GuildInfoView)> infos = [];
        string name;
        ulong power;
        byte classId;
        long nowUnix = Math.Max(0L, _time.GetUtcNow().ToUnixTimeSeconds());
        lock (_state.Gate)
        {
            if (!_state.ByConnection.Remove(connectionId, out SocialMember? member))
            {
                return;
            }

            // A newer session of the same character may hold the entries already: it stays online, and nothing is announced.
            if (!_state.ById.TryGetValue(member.CharacterId, out SocialMember? current) || current != member)
            {
                return;
            }

            _ = _state.ById.Remove(member.CharacterId);
            _ = _state.ByName.Remove(member.Name);
            name = member.Name;
            power = member.Power;
            classId = member.ClassId;

            foreach (Guid friendId in member.Friends.Keys)
            {
                if (_state.ById.TryGetValue(friendId, out SocialMember? friend) &&
                    friend.Friends.TryGetValue(member.CharacterId, out FriendRecord? cached))
                {
                    friend.Friends[member.CharacterId] = cached with { Power = power, ClassId = classId, LastOnlineUnixSeconds = nowUnix };
                    friendsOnline.Add(friend.ConnectionId);
                }
            }

            if (_registry.TryGetGuildOfLocked(member.CharacterId, out Guild guild))
            {
                guild.Refresh(member, nowUnix);
                _broadcast.CollectGuildInfosLocked(guild, infos);
            }
        }

        if (friendsOnline.Count > 0)
        {
            _sink.SendFriendPresence(
                System.Runtime.InteropServices.CollectionsMarshal.AsSpan(friendsOnline),
                name,
                online: false,
                power,
                classId,
                nowUnix);
        }

        _broadcast.SendInfos(infos);
    }

    /// <inheritdoc/>
    public bool TryCollectGuildRecipients(ulong connectionId, List<ulong> output)
    {
        ArgumentNullException.ThrowIfNull(output);
        lock (_state.Gate)
        {
            if (!_state.ByConnection.TryGetValue(connectionId, out SocialMember? member) ||
                !_registry.TryGetGuildOfLocked(member.CharacterId, out Guild guild))
            {
                return false;
            }

            _broadcast.CollectOnlineMembersLocked(guild, output);
            return true;
        }
    }

    /// <inheritdoc/>
    public ValueTask FriendAsync(ulong connectionId, FriendAction action, string? targetName) => _friends.HandleAsync(connectionId, action, targetName);

    /// <inheritdoc/>
    public ValueTask GuildAsync(ulong connectionId, GuildAction action, string? targetName, string? guildName = null, string? guildTag = null, string? notice = null) =>
        action switch
        {
            GuildAction.Create => _founding.CreateAsync(connectionId, guildName, guildTag),
            GuildAction.Apply => _applications.ApplyAsync(connectionId, guildTag),
            GuildAction.CancelApplication => _applications.CancelAsync(connectionId, guildTag),
            GuildAction.AcceptApplication => _applications.ReviewAsync(connectionId, accept: true, targetName),
            GuildAction.DeclineApplication => _applications.ReviewAsync(connectionId, accept: false, targetName),
            GuildAction.None
            or GuildAction.Invite
            or GuildAction.Leave
            or GuildAction.Kick
            or GuildAction.Promote
            or GuildAction.Demote
            or GuildAction.TransferLeader
            or GuildAction.Disband
            or GuildAction.SetNotice => _guilds.HandleAsync(connectionId, action, targetName, notice),
            _ => _guilds.HandleAsync(connectionId, action, targetName, notice),
        };

    /// <inheritdoc/>
    public ValueTask RequestGuildDirectoryAsync(ulong connectionId, string? searchQuery, GuildDirectorySort sort, ushort page)
    {
        GuildDirectoryView? view = null;
        lock (_state.Gate)
        {
            if (_state.ByConnection.TryGetValue(connectionId, out SocialMember? member))
            {
                member.LastDirectoryQuery = GuildDirectoryQueries.CleanSearch(searchQuery);
                member.LastDirectorySort = sort;
                member.LastDirectoryPage = page;
                view = _directory.BuildDirectoryViewLocked(member, searchQuery, sort, page);
            }
        }

        if (view is not null)
        {
            _sink.SendGuildDirectory(connectionId, view);
        }

        return ValueTask.CompletedTask;
    }

    /// <inheritdoc/>
    public ValueTask GuildVaultAsync(ulong connectionId, GuildVaultRequest request) =>
        _vault?.HandleAsync(connectionId, request) ?? ValueTask.CompletedTask;

    /// <inheritdoc/>
    public void Dispose() => _state.Dispose();

    /// <summary>Gets how many friend and guild saves are queued and not yet written.</summary>
    public int QueuedSaveCount => _state.Saves.Count;

    /// <summary>Writes the queued saves, trying a failed one again (the regular flush of the host).</summary>
    /// <returns>A task that completes when every save that could be tried was.</returns>
    public async Task FlushAsync() => await _state.DrainSavesAsync(retry: true).ConfigureAwait(false);

    /// <summary>
    /// Flushes until every queued save is stored, for at most <see cref="s_shutdownLimit"/> (shutdown); what is left
    /// then is lost and logged.
    /// </summary>
    /// <returns>A task that completes when the queue is empty or the time is up.</returns>
    public async Task FlushAllAsync()
    {
        DateTimeOffset end = _time.GetUtcNow() + s_shutdownLimit;
        for (TimeSpan left = s_shutdownLimit; left > TimeSpan.Zero; left = end - _time.GetUtcNow())
        {
            try
            {
                // A store call that hangs must not hold the shutdown.
                await this.FlushAsync().WaitAsync(left, _time).ConfigureAwait(false);
            }
            catch (TimeoutException)
            {
                break;
            }

            if (_state.Saves.IsEmpty)
            {
                return;
            }

            await Task.Delay(s_shutdownPause, _time).ConfigureAwait(false);
        }

        LogUnwritten(_state.Logger, _state.Saves.Count);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "{Count} friend or guild saves were not written before shutdown.")]
    private static partial void LogUnwritten(ILogger logger, int count);

    private async Task LoadAndAnnounceAsync(SocialMember member)
    {
        IReadOnlyList<FriendRecord> friends = [];
        if (_state.Store is not null)
        {
            try
            {
                friends = await _state.Store.LoadFriendsAsync(member.CharacterId).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                _state.Logger.StoreFailed(ex, "Social", member.CharacterId);
            }
        }

        List<ulong> friendsOnline = [];
        List<(ulong, GuildInfoView)> infos = [];
        List<ulong> everyoneElse = [];
        FriendListView friendListView;
        GuildApplicationsView? appView = null;
        string[] tagNames;
        string[] tagValues;
        string ownTag = string.Empty;
        lock (_state.Gate)
        {
            if (!_state.ByConnection.TryGetValue(member.ConnectionId, out SocialMember? current) || current != member)
            {
                return;
            }

            for (int i = 0; i < friends.Count; i++)
            {
                FriendRecord f = friends[i];
                member.Friends[f.FriendId] = f;
            }

            member.FriendsLoaded = true;
            friendListView = _friends.BuildFriendListLocked(member);
            foreach (Guid friendId in member.Friends.Keys)
            {
                if (_state.ById.TryGetValue(friendId, out SocialMember? onlineFriend) &&
                    onlineFriend.Friends.TryGetValue(member.CharacterId, out FriendRecord? cached))
                {
                    onlineFriend.Friends[member.CharacterId] = cached with { Power = member.Power, ClassId = member.ClassId, LastOnlineUnixSeconds = 0L };
                    friendsOnline.Add(onlineFriend.ConnectionId);
                }
            }

            if (_registry.TryGetGuildOfLocked(member.CharacterId, out Guild guild))
            {
                ownTag = guild.Tag;
                _broadcast.CollectGuildInfosLocked(guild, infos);
                if (GuildPermissions.CanManageApplications(guild.RankOf(member.CharacterId)))
                {
                    appView = _broadcast.BuildApplicationsViewLocked(guild);
                }
            }
            else
            {
                infos.Add((member.ConnectionId, _broadcast.EmptyInfo()));
            }

            (tagNames, tagValues) = _broadcast.BuildTagSnapshotLocked();
            foreach (ulong connection in _state.ByConnection.Keys)
            {
                if (connection != member.ConnectionId)
                {
                    everyoneElse.Add(connection);
                }
            }
        }

        // ADR-108 D2: friends and a guild the character already has count, without a notice.
        _state.Achievements?.Seed(member.CharacterId, AchievementCounter.Friends, (uint)friends.Count);
        _state.Achievements?.Seed(member.CharacterId, AchievementCounter.GuildJoined, ownTag.Length > 0 ? 1U : 0U);
        _sink.SendFriendList(member.ConnectionId, friendListView);
        if (friendsOnline.Count > 0)
        {
            _sink.SendFriendPresence(
                System.Runtime.InteropServices.CollectionsMarshal.AsSpan(friendsOnline),
                member.Name,
                online: true,
                member.Power,
                member.ClassId,
                0L);
        }

        _broadcast.SendInfos(infos);
        if (appView is not null)
        {
            _broadcast.SendApplications([member.ConnectionId], appView);
        }

        _broadcast.SendTagSnapshot(member.ConnectionId, tagNames, tagValues);
        if (ownTag.Length > 0)
        {
            _broadcast.SendTag(everyoneElse, member.Name, ownTag);
        }
    }
}
