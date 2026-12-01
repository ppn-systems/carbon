// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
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
/// only reads the chat roster and queues the send (it takes no lock this service also takes).
/// </summary>
public sealed class SocialService : ISocialService, IGuildChannel, IPlayerPresenceObserver, IDisposable
{
    private readonly SocialRules _rules;
    private readonly ISocialOutboundSink _sink;
    private readonly ISystemNoticeService _notices;
    private readonly IChatBlockList? _blocks;
    private readonly ISocialStore? _store;
    private readonly IGoldFeeCollector? _gold;
    private readonly Func<long> _createCost;
    private readonly GuildNameRules _names;
    private readonly TimeProvider _time;
    private readonly ILogger _logger;
    private readonly Lock _gate = new();
    private readonly Dictionary<ulong, SocialMember> _byConnection = [];
    private readonly Dictionary<Guid, SocialMember> _byId = [];
    private readonly Dictionary<string, SocialMember> _byName = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<Guid, Guild> _guilds = [];
    private readonly Dictionary<Guid, Guild> _guildOf = [];
    private readonly HashSet<string> _guildNames = new(StringComparer.Ordinal);
    private readonly HashSet<string> _guildTags = new(StringComparer.Ordinal);
    private readonly HashSet<Guid> _founding = [];
    private readonly ConcurrentQueue<Func<ISocialStore, Task>> _saves = new();
    private readonly SemaphoreSlim _saveGate = new(1, 1);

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
        _rules = rules ?? throw new ArgumentNullException(nameof(rules));
        _sink = sink ?? throw new ArgumentNullException(nameof(sink));
        _notices = notices ?? throw new ArgumentNullException(nameof(notices));
        _names = new GuildNameRules(mask ?? throw new ArgumentNullException(nameof(mask)));
        _createCost = createCostGold ?? throw new ArgumentNullException(nameof(createCostGold));
        _store = store;
        _blocks = blocks;
        _gold = gold;
        _time = time ?? TimeProvider.System;
        _logger = logger ?? NullLogger.Instance;
    }

    /// <summary>Gets the number of guilds.</summary>
    public int GuildCount
    {
        get
        {
            lock (_gate)
            {
                return _guilds.Count;
            }
        }
    }

    /// <summary>Loads the saved guilds (boot, before any player enters).</summary>
    /// <param name="guilds">The guilds.</param>
    public void LoadGuilds(IReadOnlyList<GuildRecord> guilds)
    {
        ArgumentNullException.ThrowIfNull(guilds);
        lock (_gate)
        {
            for (int i = 0; i < guilds.Count; i++)
            {
                GuildRecord record = guilds[i];
                Guild guild = new(record.GuildId, record.Name, record.Tag, record.CreatedUtc);
                for (int m = 0; m < record.Members.Count; m++)
                {
                    GuildMemberRecord member = record.Members[m];
                    if (_guildOf.TryAdd(member.CharacterId, guild))
                    {
                        guild.Members.Add(member);
                    }
                }

                _guilds[guild.Id] = guild;
                _ = _guildNames.Add(GuildNameRules.NameKey(guild.Name));
                _ = _guildTags.Add(guild.Tag);
            }
        }
    }

    /// <inheritdoc/>
    public void OnPlayerEntered(ulong connectionId, Guid characterId, string characterName, ulong networkId)
    {
        ArgumentException.ThrowIfNullOrEmpty(characterName);
        SocialMember member;
        lock (_gate)
        {
            if (_byConnection.TryGetValue(connectionId, out SocialMember? existing) && existing.CharacterId == characterId)
            {
                // A zone change: not a presence change, and never sent (friends see online/offline only).
                return;
            }
        }

        this.OnPlayerLeft(connectionId);
        lock (_gate)
        {
            member = new SocialMember(connectionId, characterId, characterName);
            _byConnection[connectionId] = member;
            _byId[characterId] = member;
            _byName[characterName] = member;
        }

        _ = this.LoadAndAnnounceAsync(member);
    }

    /// <inheritdoc/>
    public void OnPlayerLeft(ulong connectionId)
    {
        List<ulong> friendsOnline = [];
        List<(ulong, GuildInfoView)> infos = [];
        string name;
        lock (_gate)
        {
            if (!_byConnection.Remove(connectionId, out SocialMember? member))
            {
                return;
            }

            _ = _byId.Remove(member.CharacterId);
            _ = _byName.Remove(member.Name);
            name = member.Name;
            this.CollectOnlineFriendsLocked(member, friendsOnline);
            if (_guildOf.TryGetValue(member.CharacterId, out Guild? guild))
            {
                this.CollectGuildInfosLocked(guild, infos);
            }
        }

        if (friendsOnline.Count > 0)
        {
            _sink.SendFriendPresence(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(friendsOnline), name, online: false);
        }

        this.SendInfos(infos);
    }

    /// <inheritdoc/>
    public bool TryCollectGuildRecipients(ulong connectionId, List<ulong> output)
    {
        ArgumentNullException.ThrowIfNull(output);
        lock (_gate)
        {
            if (!_byConnection.TryGetValue(connectionId, out SocialMember? member) ||
                !_guildOf.TryGetValue(member.CharacterId, out Guild? guild))
            {
                return false;
            }

            this.CollectOnlineMembersLocked(guild, output);
            return true;
        }
    }

    /// <inheritdoc/>
    public ValueTask FriendAsync(ulong connectionId, FriendAction action, string? targetName) => action switch
    {
        FriendAction.Request => this.RequestFriendAsync(connectionId, targetName),
        FriendAction.Remove => this.RemoveFriendAsync(connectionId, targetName),
        FriendAction.None => this.RefuseAsync(connectionId, SystemNoticeKind.MessageRejected),
        _ => this.RefuseAsync(connectionId, SystemNoticeKind.MessageRejected),
    };

    /// <inheritdoc/>
    public ValueTask GuildAsync(ulong connectionId, GuildAction action, string? targetName, string? guildName, string? guildTag) => action switch
    {
        GuildAction.Create => this.CreateGuildAsync(connectionId, guildName, guildTag),
        GuildAction.Invite => this.InviteAsync(connectionId, targetName),
        GuildAction.Leave => this.LeaveAsync(connectionId),
        GuildAction.Kick or GuildAction.Promote or GuildAction.Demote or GuildAction.TransferLeader => this.ChangeMemberAsync(connectionId, action, targetName),
        GuildAction.Disband => this.DisbandAsync(connectionId),
        GuildAction.None => this.RefuseAsync(connectionId, SystemNoticeKind.MessageRejected),
        _ => this.RefuseAsync(connectionId, SystemNoticeKind.MessageRejected),
    };

    /// <inheritdoc/>
    public void Dispose() => _saveGate.Dispose();

    /// <summary>Waits until every queued save has reached the store (tests, shutdown).</summary>
    /// <returns>A task that completes when the queue is empty.</returns>
    public async Task FlushAsync() => await this.DrainSavesAsync().ConfigureAwait(false);

    private async Task LoadAndAnnounceAsync(SocialMember member)
    {
        IReadOnlyList<FriendRecord> friends = [];
        if (_store is not null)
        {
            try
            {
                friends = await _store.LoadFriendsAsync(member.CharacterId).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                LogStoreFailure(_logger, member.CharacterId, ex);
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
        lock (_gate)
        {
            if (!_byConnection.TryGetValue(member.ConnectionId, out SocialMember? current) || current != member)
            {
                return;
            }

            for (int i = 0; i < friends.Count; i++)
            {
                member.Friends[friends[i].FriendId] = friends[i].FriendName;
            }

            member.FriendsLoaded = true;
            (friendNames, friendOnline) = this.BuildFriendListLocked(member);
            this.CollectOnlineFriendsLocked(member, friendsOnline);
            if (_guildOf.TryGetValue(member.CharacterId, out Guild? guild))
            {
                ownTag = guild.Tag;
                this.CollectGuildInfosLocked(guild, infos);
            }
            else
            {
                infos.Add((member.ConnectionId, this.EmptyView()));
            }

            (tagNames, tagValues) = this.BuildTagSnapshotLocked();
            foreach (ulong connection in _byConnection.Keys)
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

        this.SendInfos(infos);
        _sink.SendGuildTags([member.ConnectionId], replace: true, tagNames, tagValues);
        if (ownTag.Length > 0 && everyoneElse.Count > 0)
        {
            _sink.SendGuildTags(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(everyoneElse), replace: false, [member.Name], [ownTag]);
        }
    }

    // ── Friends ─────────────────────────────────────────────────────────────────

    private ValueTask RequestFriendAsync(ulong connectionId, string? targetName)
    {
        if (!ChatTextSanitizer.TryCleanName(targetName, ChatLimits.MaxNameLength, out string name))
        {
            return this.RefuseAsync(connectionId, SystemNoticeKind.PlayerNotFound, ShortName(targetName));
        }

        SocialMember me;
        SocialMember target;
        lock (_gate)
        {
            if (!_byConnection.TryGetValue(connectionId, out SocialMember? sender) || !sender.FriendsLoaded)
            {
                return ValueTask.CompletedTask;
            }

            me = sender;
            if (string.Equals(name, me.Name, StringComparison.OrdinalIgnoreCase))
            {
                return this.RefuseAsync(connectionId, SystemNoticeKind.MessageRejected);
            }

            if (!_byName.TryGetValue(name, out SocialMember? found) || !found.FriendsLoaded)
            {
                return this.RefuseAsync(connectionId, SystemNoticeKind.PlayerNotFound, name);
            }

            target = found;
            if (me.Friends.ContainsKey(target.CharacterId))
            {
                return this.RefuseAsync(connectionId, SystemNoticeKind.AlreadyFriends, target.Name);
            }

            if (me.Friends.Count >= SocialLimits.MaxFriends)
            {
                return this.RefuseAsync(connectionId, SystemNoticeKind.FriendListFull, me.Name);
            }

            if (target.Friends.Count >= SocialLimits.MaxFriends)
            {
                return this.RefuseAsync(connectionId, SystemNoticeKind.FriendListFull, target.Name);
            }

            if (!me.Requests.TryTake(_time.GetUtcNow(), _rules))
            {
                return this.RefuseAsync(connectionId, SystemNoticeKind.TooManyRequests);
            }
        }

        // A player who blocked the sender never sees the request; the sender is not told (ADR-060 D3).
        if (_blocks?.IsBlocking(target.ConnectionId, me.Name) != true)
        {
            Guid requesterId = me.CharacterId;
            Guid targetId = target.CharacterId;
            _ = _notices.Offer(
                target.ConnectionId,
                SystemNoticeKind.FriendInvite,
                TimeSpan.FromSeconds(_rules.OfferLifetimeSeconds),
                accept => _ = this.CompleteFriendRequestAsync(requesterId, targetId, accept),
                me.Name);
        }

        _notices.Notify(connectionId, SystemNoticeKind.FriendRequestSent, target.Name);
        return ValueTask.CompletedTask;
    }

    private async Task CompleteFriendRequestAsync(Guid requesterId, Guid targetId, bool accept)
    {
        SocialMember requester;
        SocialMember target;
        string[] requesterNames;
        byte[] requesterOnline;
        string[] targetNames;
        byte[] targetOnline;
        lock (_gate)
        {
            if (!_byId.TryGetValue(targetId, out SocialMember? t))
            {
                return;
            }

            target = t;
            if (!_byId.TryGetValue(requesterId, out SocialMember? r))
            {
                if (accept)
                {
                    _notices.Notify(target.ConnectionId, SystemNoticeKind.OfferExpired);
                }

                return;
            }

            requester = r;
            if (!accept)
            {
                _notices.Notify(requester.ConnectionId, SystemNoticeKind.RequestDeclined, target.Name);
                return;
            }

            if (requester.Friends.ContainsKey(targetId))
            {
                _notices.Notify(target.ConnectionId, SystemNoticeKind.AlreadyFriends, requester.Name);
                return;
            }

            SocialMember? full = requester.Friends.Count >= SocialLimits.MaxFriends ? requester
                : target.Friends.Count >= SocialLimits.MaxFriends ? target
                : null;
            if (full is not null)
            {
                _notices.Notify(target.ConnectionId, SystemNoticeKind.FriendListFull, full.Name);
                _notices.Notify(requester.ConnectionId, SystemNoticeKind.FriendListFull, full.Name);
                return;
            }

            requester.Friends[targetId] = target.Name;
            target.Friends[requesterId] = requester.Name;
            (requesterNames, requesterOnline) = this.BuildFriendListLocked(requester);
            (targetNames, targetOnline) = this.BuildFriendListLocked(target);
            FriendRecord a = new(requesterId, requester.Name);
            FriendRecord b = new(targetId, target.Name);
            _saves.Enqueue(store => store.AddFriendshipAsync(a, b));
        }

        _sink.SendFriendList(requester.ConnectionId, requesterNames, requesterOnline);
        _sink.SendFriendList(target.ConnectionId, targetNames, targetOnline);
        _notices.Notify(requester.ConnectionId, SystemNoticeKind.FriendAdded, target.Name);
        _notices.Notify(target.ConnectionId, SystemNoticeKind.FriendAdded, requester.Name);
        await this.DrainSavesAsync().ConfigureAwait(false);
    }

    private async ValueTask RemoveFriendAsync(ulong connectionId, string? targetName)
    {
        if (!ChatTextSanitizer.TryCleanName(targetName, ChatLimits.MaxNameLength, out string name))
        {
            await this.RefuseAsync(connectionId, SystemNoticeKind.PlayerNotFound, ShortName(targetName)).ConfigureAwait(false);
            return;
        }

        string friendName;
        string[] myNames;
        byte[] myOnline;
        SocialMember? other;
        string[]? otherNames = null;
        byte[]? otherOnline = null;
        string myName;
        lock (_gate)
        {
            if (!_byConnection.TryGetValue(connectionId, out SocialMember? me))
            {
                return;
            }

            Guid friendId = Guid.Empty;
            friendName = string.Empty;
            foreach (KeyValuePair<Guid, string> kvp in me.Friends)
            {
                if (string.Equals(kvp.Value, name, StringComparison.OrdinalIgnoreCase))
                {
                    friendId = kvp.Key;
                    friendName = kvp.Value;
                    break;
                }
            }

            if (friendId == Guid.Empty)
            {
                _notices.Notify(connectionId, SystemNoticeKind.PlayerNotFound, name);
                return;
            }

            myName = me.Name;
            _ = me.Friends.Remove(friendId);
            (myNames, myOnline) = this.BuildFriendListLocked(me);
            if (_byId.TryGetValue(friendId, out other) && other.Friends.Remove(me.CharacterId))
            {
                (otherNames, otherOnline) = this.BuildFriendListLocked(other);
            }

            Guid myId = me.CharacterId;
            _saves.Enqueue(store => store.RemoveFriendshipAsync(myId, friendId));
        }

        _sink.SendFriendList(connectionId, myNames, myOnline);
        _notices.Notify(connectionId, SystemNoticeKind.FriendRemoved, friendName);
        if (other is not null && otherNames is not null)
        {
            _sink.SendFriendList(other.ConnectionId, otherNames, otherOnline!);
            _notices.Notify(other.ConnectionId, SystemNoticeKind.FriendRemoved, myName);
        }

        await this.DrainSavesAsync().ConfigureAwait(false);
    }

    // ── Guilds ──────────────────────────────────────────────────────────────────

    private async ValueTask CreateGuildAsync(ulong connectionId, string? guildName, string? guildTag)
    {
        if (!_names.TryCleanName(guildName, out string name) || !_names.TryCleanTag(guildTag, out string tag))
        {
            await this.RefuseAsync(connectionId, SystemNoticeKind.GuildNameInvalid).ConfigureAwait(false);
            return;
        }

        string nameKey = GuildNameRules.NameKey(name);
        SocialMember me;
        lock (_gate)
        {
            if (!_byConnection.TryGetValue(connectionId, out SocialMember? sender))
            {
                return;
            }

            me = sender;
            if (_guildOf.ContainsKey(me.CharacterId) || _founding.Contains(me.CharacterId))
            {
                _notices.Notify(connectionId, SystemNoticeKind.AlreadyInGuild, me.Name);
                return;
            }

            if (_guildNames.Contains(nameKey) || _guildTags.Contains(tag))
            {
                _notices.Notify(connectionId, SystemNoticeKind.GuildNameTaken);
                return;
            }

            // Reserve the name, the tag and the founder while the gold is charged on the world tick.
            _ = _guildNames.Add(nameKey);
            _ = _guildTags.Add(tag);
            _ = _founding.Add(me.CharacterId);
        }

        long cost = Math.Max(0L, _createCost());
        bool paid = cost == 0L || _gold is null || await _gold.TryChargeGoldAsync(connectionId, cost).ConfigureAwait(false);
        Guild guild;
        List<ulong> everyone = [];
        lock (_gate)
        {
            _ = _founding.Remove(me.CharacterId);
            if (!paid)
            {
                _ = _guildNames.Remove(nameKey);
                _ = _guildTags.Remove(tag);
                _notices.Notify(connectionId, SystemNoticeKind.InsufficientGold, cost.ToString(CultureInfo.InvariantCulture));
                return;
            }

            guild = new Guild(Guid.NewGuid(), name, tag, _time.GetUtcNow());
            guild.Members.Add(new GuildMemberRecord(me.CharacterId, me.Name, GuildRank.Leader));
            _guilds[guild.Id] = guild;
            _guildOf[me.CharacterId] = guild;
            GuildRecord record = guild.ToRecord();
            _saves.Enqueue(store => store.SaveGuildAsync(record));
            everyone.AddRange(_byConnection.Keys);
        }

        _notices.Notify(connectionId, SystemNoticeKind.GuildCreated, name, tag);
        this.SendGuildInfo(guild);
        this.SendTags(everyone, me.Name, tag);
        await this.DrainSavesAsync().ConfigureAwait(false);
    }

    private ValueTask InviteAsync(ulong connectionId, string? targetName)
    {
        if (!ChatTextSanitizer.TryCleanName(targetName, ChatLimits.MaxNameLength, out string name))
        {
            return this.RefuseAsync(connectionId, SystemNoticeKind.PlayerNotFound, ShortName(targetName));
        }

        SocialMember me;
        SocialMember target;
        Guild guild;
        lock (_gate)
        {
            if (!_byConnection.TryGetValue(connectionId, out SocialMember? sender))
            {
                return ValueTask.CompletedTask;
            }

            me = sender;
            if (!_guildOf.TryGetValue(me.CharacterId, out Guild? own))
            {
                return this.RefuseAsync(connectionId, SystemNoticeKind.NotInGuild);
            }

            guild = own;
            if (!GuildPermissions.CanInvite(guild.RankOf(me.CharacterId)))
            {
                return this.RefuseAsync(connectionId, SystemNoticeKind.GuildPermissionDenied);
            }

            if (!_byName.TryGetValue(name, out SocialMember? found))
            {
                return this.RefuseAsync(connectionId, SystemNoticeKind.PlayerNotFound, name);
            }

            target = found;
            if (_guildOf.ContainsKey(target.CharacterId) || _founding.Contains(target.CharacterId))
            {
                return this.RefuseAsync(connectionId, SystemNoticeKind.AlreadyInGuild, target.Name);
            }

            if (guild.Members.Count >= SocialLimits.MaxGuildMembers)
            {
                return this.RefuseAsync(connectionId, SystemNoticeKind.GuildFull);
            }

            if (!me.Requests.TryTake(_time.GetUtcNow(), _rules))
            {
                return this.RefuseAsync(connectionId, SystemNoticeKind.TooManyRequests);
            }
        }

        if (_blocks?.IsBlocking(target.ConnectionId, me.Name) != true)
        {
            Guid guildId = guild.Id;
            Guid inviterId = me.CharacterId;
            Guid targetId = target.CharacterId;
            _ = _notices.Offer(
                target.ConnectionId,
                SystemNoticeKind.GuildInvite,
                TimeSpan.FromSeconds(_rules.OfferLifetimeSeconds),
                accept => _ = this.CompleteGuildInviteAsync(guildId, inviterId, targetId, accept),
                me.Name,
                guild.Name);
        }

        _notices.Notify(connectionId, SystemNoticeKind.GuildInviteSent, target.Name);
        return ValueTask.CompletedTask;
    }

    private async Task CompleteGuildInviteAsync(Guid guildId, Guid inviterId, Guid targetId, bool accept)
    {
        SocialMember target;
        Guild guild;
        List<ulong> members = [];
        List<ulong> everyone = [];
        lock (_gate)
        {
            if (!_byId.TryGetValue(targetId, out SocialMember? t))
            {
                return;
            }

            target = t;
            _ = _byId.TryGetValue(inviterId, out SocialMember? inviter);
            if (!accept)
            {
                if (inviter is not null)
                {
                    _notices.Notify(inviter.ConnectionId, SystemNoticeKind.RequestDeclined, target.Name);
                }

                return;
            }

            // The invite stands only while the guild exists and the inviter may still invite into it.
            if (!_guilds.TryGetValue(guildId, out Guild? g) || !GuildPermissions.CanInvite(g.RankOf(inviterId)))
            {
                _notices.Notify(target.ConnectionId, SystemNoticeKind.OfferExpired);
                return;
            }

            guild = g;
            if (_guildOf.ContainsKey(targetId) || _founding.Contains(targetId))
            {
                _notices.Notify(target.ConnectionId, SystemNoticeKind.AlreadyInGuild, target.Name);
                return;
            }

            if (guild.Members.Count >= SocialLimits.MaxGuildMembers)
            {
                _notices.Notify(target.ConnectionId, SystemNoticeKind.GuildFull);
                return;
            }

            guild.Members.Add(new GuildMemberRecord(targetId, target.Name, GuildRank.Member));
            _guildOf[targetId] = guild;
            GuildRecord record = guild.ToRecord();
            _saves.Enqueue(store => store.SaveGuildAsync(record));
            this.CollectOnlineMembersLocked(guild, members);
            everyone.AddRange(_byConnection.Keys);
        }

        this.NotifyAll(members, SystemNoticeKind.GuildJoined, target.Name);
        this.SendGuildInfo(guild);
        this.SendTags(everyone, target.Name, guild.Tag);
        await this.DrainSavesAsync().ConfigureAwait(false);
    }

    private async ValueTask LeaveAsync(ulong connectionId)
    {
        Guild guild;
        string myName;
        List<ulong> members = [];
        List<ulong> everyone = [];
        bool disband;
        lock (_gate)
        {
            if (!_byConnection.TryGetValue(connectionId, out SocialMember? me))
            {
                return;
            }

            if (!_guildOf.TryGetValue(me.CharacterId, out Guild? own))
            {
                _notices.Notify(connectionId, SystemNoticeKind.NotInGuild);
                return;
            }

            guild = own;
            myName = me.Name;
            if (!GuildPermissions.CanLeave(guild.RankOf(me.CharacterId), guild.Members.Count))
            {
                _notices.Notify(connectionId, SystemNoticeKind.GuildPermissionDenied);
                return;
            }

            disband = guild.Members.Count <= 1;
            this.CollectOnlineMembersLocked(guild, members);
            if (disband)
            {
                this.RemoveGuildLocked(guild);
            }
            else
            {
                guild.Members.RemoveAt(guild.IndexOf(me.CharacterId));
                _ = _guildOf.Remove(me.CharacterId);
                GuildRecord record = guild.ToRecord();
                _saves.Enqueue(store => store.SaveGuildAsync(record));
            }

            everyone.AddRange(_byConnection.Keys);
        }

        if (disband)
        {
            this.NotifyAll(members, SystemNoticeKind.GuildDisbanded, guild.Name);
        }
        else
        {
            this.NotifyAll(members, SystemNoticeKind.GuildLeft, myName);
            this.SendGuildInfo(guild);
        }

        _sink.SendGuildInfo(connectionId, this.EmptyView());
        this.SendTags(everyone, myName, string.Empty);
        await this.DrainSavesAsync().ConfigureAwait(false);
    }

    private async ValueTask ChangeMemberAsync(ulong connectionId, GuildAction action, string? targetName)
    {
        if (!ChatTextSanitizer.TryCleanName(targetName, ChatLimits.MaxNameLength, out string name))
        {
            await this.RefuseAsync(connectionId, SystemNoticeKind.PlayerNotFound, ShortName(targetName)).ConfigureAwait(false);
            return;
        }

        Guild guild;
        string memberName;
        List<ulong> members = [];
        List<ulong> everyone = [];
        ulong kickedConnection = 0UL;
        SystemNoticeKind kind;
        string[] args;
        lock (_gate)
        {
            if (!_byConnection.TryGetValue(connectionId, out SocialMember? me))
            {
                return;
            }

            if (!_guildOf.TryGetValue(me.CharacterId, out Guild? own))
            {
                _notices.Notify(connectionId, SystemNoticeKind.NotInGuild);
                return;
            }

            guild = own;
            int target = guild.IndexOf(name);
            if (target < 0)
            {
                _notices.Notify(connectionId, SystemNoticeKind.NotInGuild);
                return;
            }

            GuildMemberRecord targetRecord = guild.Members[target];
            GuildRank actor = guild.RankOf(me.CharacterId);
            memberName = targetRecord.Name;
            bool self = targetRecord.CharacterId == me.CharacterId;
            bool allowed = !self && action switch
            {
                GuildAction.Kick => GuildPermissions.CanKick(actor, targetRecord.Rank),
                GuildAction.Promote => GuildPermissions.CanChangeRanks(actor) && targetRecord.Rank == GuildRank.Member,
                GuildAction.Demote => GuildPermissions.CanChangeRanks(actor) && targetRecord.Rank == GuildRank.Officer,
                GuildAction.TransferLeader => GuildPermissions.CanTransferLead(actor),
                GuildAction.None or GuildAction.Create or GuildAction.Invite or GuildAction.Leave or GuildAction.Disband => false,
                _ => false,
            };

            if (!allowed)
            {
                _notices.Notify(connectionId, SystemNoticeKind.GuildPermissionDenied);
                return;
            }

            this.CollectOnlineMembersLocked(guild, members);
            if (action == GuildAction.Kick)
            {
                guild.Members.RemoveAt(target);
                _ = _guildOf.Remove(targetRecord.CharacterId);
                if (_byId.TryGetValue(targetRecord.CharacterId, out SocialMember? kicked))
                {
                    kickedConnection = kicked.ConnectionId;
                }

                kind = SystemNoticeKind.GuildKicked;
                args = [memberName];
                everyone.AddRange(_byConnection.Keys);
            }
            else if (action is GuildAction.Promote or GuildAction.Demote)
            {
                GuildRank rank = action == GuildAction.Promote ? GuildRank.Officer : GuildRank.Member;
                guild.Members[target] = targetRecord with { Rank = rank };
                kind = SystemNoticeKind.GuildRankChanged;
                args = [memberName, ((byte)rank).ToString(CultureInfo.InvariantCulture)];
            }
            else
            {
                guild.Members[target] = targetRecord with { Rank = GuildRank.Leader };
                int leader = guild.IndexOf(me.CharacterId);
                guild.Members[leader] = guild.Members[leader] with { Rank = GuildRank.Officer };
                kind = SystemNoticeKind.GuildLeaderChanged;
                args = [memberName];
            }

            GuildRecord record = guild.ToRecord();
            _saves.Enqueue(store => store.SaveGuildAsync(record));
        }

        this.NotifyAll(members, kind, args);
        this.SendGuildInfo(guild);
        if (action == GuildAction.Kick)
        {
            if (kickedConnection != 0UL)
            {
                _sink.SendGuildInfo(kickedConnection, this.EmptyView());
            }

            this.SendTags(everyone, memberName, string.Empty);
        }

        await this.DrainSavesAsync().ConfigureAwait(false);
    }

    private async ValueTask DisbandAsync(ulong connectionId)
    {
        Guild guild;
        List<ulong> members = [];
        List<ulong> everyone = [];
        lock (_gate)
        {
            if (!_byConnection.TryGetValue(connectionId, out SocialMember? me))
            {
                return;
            }

            if (!_guildOf.TryGetValue(me.CharacterId, out Guild? own))
            {
                _notices.Notify(connectionId, SystemNoticeKind.NotInGuild);
                return;
            }

            guild = own;
            if (!GuildPermissions.CanDisband(guild.RankOf(me.CharacterId)))
            {
                _notices.Notify(connectionId, SystemNoticeKind.GuildPermissionDenied);
                return;
            }

            this.CollectOnlineMembersLocked(guild, members);
            this.RemoveGuildLocked(guild);
            everyone.AddRange(_byConnection.Keys);
        }

        this.NotifyAll(members, SystemNoticeKind.GuildDisbanded, guild.Name);
        GuildInfoView empty = this.EmptyView();
        for (int i = 0; i < members.Count; i++)
        {
            _sink.SendGuildInfo(members[i], empty);
        }

        string[] names = new string[guild.Members.Count];
        string[] tags = new string[guild.Members.Count];
        for (int i = 0; i < names.Length; i++)
        {
            names[i] = guild.Members[i].Name;
            tags[i] = string.Empty;
        }

        if (everyone.Count > 0)
        {
            _sink.SendGuildTags(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(everyone), replace: false, names, tags);
        }

        await this.DrainSavesAsync().ConfigureAwait(false);
    }

    /// <summary>Removes a guild and frees its name and tag. Under the gate; the member list stays for the caller.</summary>
    private void RemoveGuildLocked(Guild guild)
    {
        _ = _guilds.Remove(guild.Id);
        _ = _guildNames.Remove(GuildNameRules.NameKey(guild.Name));
        _ = _guildTags.Remove(guild.Tag);
        for (int i = 0; i < guild.Members.Count; i++)
        {
            _ = _guildOf.Remove(guild.Members[i].CharacterId);
        }

        Guid id = guild.Id;
        _saves.Enqueue(store => store.DeleteGuildAsync(id));
    }

    // ── Helpers ─────────────────────────────────────────────────────────────────

    private (string[] Names, byte[] Online) BuildFriendListLocked(SocialMember member)
    {
        string[] names = new string[member.Friends.Count];
        byte[] online = new byte[names.Length];
        int i = 0;
        foreach (KeyValuePair<Guid, string> kvp in member.Friends)
        {
            names[i] = kvp.Value;
            online[i] = _byId.ContainsKey(kvp.Key) ? (byte)1 : (byte)0;
            i++;
        }

        return (names, online);
    }

    private void CollectOnlineFriendsLocked(SocialMember member, List<ulong> output)
    {
        foreach (Guid friendId in member.Friends.Keys)
        {
            if (_byId.TryGetValue(friendId, out SocialMember? friend) && friend.Friends.ContainsKey(member.CharacterId))
            {
                output.Add(friend.ConnectionId);
            }
        }
    }

    private void CollectOnlineMembersLocked(Guild guild, List<ulong> output)
    {
        for (int i = 0; i < guild.Members.Count; i++)
        {
            if (_byId.TryGetValue(guild.Members[i].CharacterId, out SocialMember? online))
            {
                output.Add(online.ConnectionId);
            }
        }
    }

    private void CollectGuildInfosLocked(Guild guild, List<(ulong, GuildInfoView)> output)
    {
        int count = guild.Members.Count;
        string[] names = new string[count];
        byte[] ranks = new byte[count];
        byte[] online = new byte[count];
        for (int i = 0; i < count; i++)
        {
            GuildMemberRecord m = guild.Members[i];
            names[i] = m.Name;
            ranks[i] = (byte)m.Rank;
            online[i] = _byId.ContainsKey(m.CharacterId) ? (byte)1 : (byte)0;
        }

        uint cost = this.CreateCost();
        for (int i = 0; i < count; i++)
        {
            if (_byId.TryGetValue(guild.Members[i].CharacterId, out SocialMember? member))
            {
                output.Add((member.ConnectionId, new GuildInfoView(guild.Name, guild.Tag, guild.Members[i].Rank, names, ranks, online, cost)));
            }
        }
    }

    private (string[] Names, string[] Tags) BuildTagSnapshotLocked()
    {
        List<string> names = [];
        List<string> tags = [];
        foreach (SocialMember member in _byConnection.Values)
        {
            if (_guildOf.TryGetValue(member.CharacterId, out Guild? guild))
            {
                names.Add(member.Name);
                tags.Add(guild.Tag);
            }
        }

        return ([.. names], [.. tags]);
    }

    private void SendGuildInfo(Guild guild)
    {
        List<(ulong, GuildInfoView)> infos = [];
        lock (_gate)
        {
            if (_guilds.ContainsKey(guild.Id))
            {
                this.CollectGuildInfosLocked(guild, infos);
            }
        }

        this.SendInfos(infos);
    }

    private void SendInfos(List<(ulong Connection, GuildInfoView View)> infos)
    {
        for (int i = 0; i < infos.Count; i++)
        {
            _sink.SendGuildInfo(infos[i].Connection, infos[i].View);
        }
    }

    private void SendTags(List<ulong> recipients, string name, string tag)
    {
        if (recipients.Count > 0)
        {
            _sink.SendGuildTags(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(recipients), replace: false, [name], [tag]);
        }
    }

    private void NotifyAll(List<ulong> recipients, SystemNoticeKind kind, params string[] args)
    {
        for (int i = 0; i < recipients.Count; i++)
        {
            _notices.Notify(recipients[i], kind, args);
        }
    }

    private GuildInfoView EmptyView() => new(string.Empty, string.Empty, GuildRank.None, [], [], [], this.CreateCost());

    private uint CreateCost() => (uint)Math.Clamp(_createCost(), 0L, uint.MaxValue);

    private ValueTask RefuseAsync(ulong connectionId, SystemNoticeKind kind, params string[] args)
    {
        _notices.Notify(connectionId, kind, args);
        return ValueTask.CompletedTask;
    }

    private async Task DrainSavesAsync()
    {
        if (_store is null)
        {
            while (_saves.TryDequeue(out _))
            {
            }

            return;
        }

        await _saveGate.WaitAsync().ConfigureAwait(false);
        try
        {
            // Saves were queued under the gate, so draining in queue order writes them in the order they happened.
            while (_saves.TryDequeue(out Func<ISocialStore, Task>? save))
            {
                try
                {
                    await save(_store).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    LogStoreFailure(_logger, Guid.Empty, ex);
                }
            }
        }
        finally
        {
            _ = _saveGate.Release();
        }
    }

    private static string ShortName(string? name)
    {
        string trimmed = (name ?? string.Empty).Trim();
        return trimmed.Length > ChatLimits.MaxNameLength ? trimmed[..ChatLimits.MaxNameLength] : trimmed;
    }

    private static void LogStoreFailure(ILogger logger, Guid characterId, Exception ex)
    {
        if (logger.IsEnabled(LogLevel.Warning))
        {
            logger.LogWarning(ex, "Social store failed (character {CharacterId}).", characterId);
        }
    }
}
