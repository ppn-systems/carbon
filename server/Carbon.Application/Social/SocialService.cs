// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Social;
using Carbon.Abstractions.World;
using Carbon.Application.Chat;
using Carbon.Contracts.Social;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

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
/// <see cref="GuildCommands"/>, while this class keeps presence (entry, exit, guild chat recipients).
/// </summary>
public sealed class SocialService : ISocialService, IGuildChannel, IPlayerPresenceObserver, IDisposable
{
    private readonly ISocialOutboundSink _sink;
    private readonly SocialState _state;
    private readonly FriendCommands _friends;
    private readonly GuildCommands _guilds;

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
        ILogger? logger = null)
    {
        ArgumentNullException.ThrowIfNull(rules);
        _sink = sink ?? throw new ArgumentNullException(nameof(sink));
        ArgumentNullException.ThrowIfNull(notices);
        GuildNameRules names = new(mask ?? throw new ArgumentNullException(nameof(mask)));
        ArgumentNullException.ThrowIfNull(createCostGold);
        TimeProvider clock = time ?? TimeProvider.System;
        _state = new SocialState(notices, store, logger ?? NullLogger.Instance);
        _friends = new FriendCommands(_state, rules, sink, blocks, clock);
        _guilds = new GuildCommands(_state, rules, sink, blocks, gold, createCostGold, names, clock);
    }

    /// <summary>Gets the number of guilds.</summary>
    public int GuildCount => _guilds.GuildCount;

    /// <summary>Loads the saved guilds (boot, before any player enters).</summary>
    /// <param name="guilds">The guilds.</param>
    public void LoadGuilds(IReadOnlyList<GuildRecord> guilds) => _guilds.LoadGuilds(guilds);

    /// <inheritdoc/>
    public void OnPlayerEntered(ulong connectionId, Guid characterId, string characterName, ulong networkId)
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
            member = new SocialMember(connectionId, characterId, characterName);
            _state.ByConnection[connectionId] = member;
            _state.ById[characterId] = member;
            _state.ByName[characterName] = member;
        }

        _ = this.LoadAndAnnounceAsync(member);
    }

    /// <inheritdoc/>
    public void OnPlayerLeft(ulong connectionId)
    {
        List<ulong> friendsOnline = [];
        List<(ulong, GuildInfoView)> infos = [];
        string name;
        lock (_state.Gate)
        {
            if (!_state.ByConnection.Remove(connectionId, out SocialMember? member))
            {
                return;
            }

            _ = _state.ById.Remove(member.CharacterId);
            _ = _state.ByName.Remove(member.Name);
            name = member.Name;
            _friends.CollectOnlineFriendsLocked(member, friendsOnline);
            if (_state.GuildOf.TryGetValue(member.CharacterId, out Guild? guild))
            {
                _guilds.CollectGuildInfosLocked(guild, infos);
            }
        }

        if (friendsOnline.Count > 0)
        {
            _sink.SendFriendPresence(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(friendsOnline), name, online: false);
        }

        _guilds.SendInfos(infos);
    }

    /// <inheritdoc/>
    public bool TryCollectGuildRecipients(ulong connectionId, List<ulong> output)
    {
        ArgumentNullException.ThrowIfNull(output);
        lock (_state.Gate)
        {
            if (!_state.ByConnection.TryGetValue(connectionId, out SocialMember? member) ||
                !_state.GuildOf.TryGetValue(member.CharacterId, out Guild? guild))
            {
                return false;
            }

            _guilds.CollectOnlineMembersLocked(guild, output);
            return true;
        }
    }

    /// <inheritdoc/>
    public ValueTask FriendAsync(ulong connectionId, FriendAction action, string? targetName) => _friends.HandleAsync(connectionId, action, targetName);

    /// <inheritdoc/>
    public ValueTask GuildAsync(ulong connectionId, GuildAction action, string? targetName, string? guildName, string? guildTag) =>
        _guilds.HandleAsync(connectionId, action, targetName, guildName, guildTag);

    /// <inheritdoc/>
    public void Dispose() => _state.Dispose();

    /// <summary>Waits until every queued save has reached the store (tests, shutdown).</summary>
    /// <returns>A task that completes when the queue is empty.</returns>
    public async Task FlushAsync() => await _state.DrainSavesAsync().ConfigureAwait(false);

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
                SocialState.LogStoreFailure(_state.Logger, member.CharacterId, ex);
            }
        }

        List<ulong> friendsOnline = [];
        List<(ulong, GuildInfoView)> infos = [];
        List<ulong> everyoneElse = [];
        string[] friendNames;
        byte[] friendOnline;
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
                member.Friends[friends[i].FriendId] = friends[i].FriendName;
            }

            member.FriendsLoaded = true;
            (friendNames, friendOnline) = _friends.BuildFriendListLocked(member);
            _friends.CollectOnlineFriendsLocked(member, friendsOnline);
            if (_state.GuildOf.TryGetValue(member.CharacterId, out Guild? guild))
            {
                ownTag = guild.Tag;
                _guilds.CollectGuildInfosLocked(guild, infos);
            }
            else
            {
                infos.Add((member.ConnectionId, _guilds.EmptyView()));
            }

            (tagNames, tagValues) = _guilds.BuildTagSnapshotLocked();
            foreach (ulong connection in _state.ByConnection.Keys)
            {
                if (connection != member.ConnectionId)
                {
                    everyoneElse.Add(connection);
                }
            }
        }

        _sink.SendFriendList(member.ConnectionId, friendNames, friendOnline);
        if (friendsOnline.Count > 0)
        {
            _sink.SendFriendPresence(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(friendsOnline), member.Name, online: true);
        }

        _guilds.SendInfos(infos);
        _sink.SendGuildTags([member.ConnectionId], replace: true, tagNames, tagValues);
        if (ownTag.Length > 0 && everyoneElse.Count > 0)
        {
            _sink.SendGuildTags(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(everyoneElse), replace: false, [member.Name], [ownTag]);
        }
    }
}
