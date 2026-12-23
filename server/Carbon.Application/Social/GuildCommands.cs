// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Social;
using Carbon.Application.Chat;
using Carbon.Contracts.Social;
using Carbon.Progression.Achievements;
using Carbon.Abstractions.World.Commerce;

namespace Carbon.Application.Social;

/// <summary>
/// Guild commands (ADR-060): founding, invites, leaving, ranks and disbanding, plus the guild info and tag views the
/// presence path sends. All state lives in <see cref="SocialState"/> under its one gate.
/// </summary>
internal sealed class GuildCommands
{
    private readonly SocialState _state;
    private readonly SocialRules _rules;
    private readonly ISocialOutboundSink _sink;
    private readonly IChatBlockList? _blocks;
    private readonly IGoldFeeCollector? _gold;
    private readonly Func<long> _createCost;
    private readonly GuildNameRules _names;
    private readonly GuildDirectoryQueries _directory;
    private readonly TimeProvider _time;
    private readonly IGuildVaultStore? _vault;
    private GuildApplicationCommands? _applications;

    public GuildCommands(
        SocialState state,
        SocialRules rules,
        ISocialOutboundSink sink,
        IChatBlockList? blocks,
        IGoldFeeCollector? gold,
        Func<long> createCost,
        GuildNameRules names,
        GuildDirectoryQueries directory,
        TimeProvider time,
        IGuildVaultStore? vault = null)
    {
        _vault = vault;
        _state = state;
        _rules = rules;
        _sink = sink;
        _blocks = blocks;
        _gold = gold;
        _createCost = createCost;
        _names = names;
        _directory = directory;
        _time = time;
    }

    public void AttachApplications(GuildApplicationCommands applications) => _applications = applications;

    /// <summary>Gets the number of guilds.</summary>
    public int GuildCount
    {
        get
        {
            lock (_state.Gate)
            {
                return _state.Guilds.Count;
            }
        }
    }

    /// <summary>Loads the saved guilds (boot, before any player enters).</summary>
    /// <param name="guilds">The guilds.</param>
    public void LoadGuilds(IReadOnlyList<GuildRecord> guilds)
    {
        ArgumentNullException.ThrowIfNull(guilds);
        lock (_state.Gate)
        {
            for (int i = 0; i < guilds.Count; i++)
            {
                GuildRecord record = guilds[i];
                Guild guild = new(record.GuildId, record.Name, record.Tag, record.CreatedUtc, record.Notice) { Renown = record.Renown };
                for (int m = 0; m < record.Members.Count; m++)
                {
                    GuildMemberRecord member = record.Members[m];
                    if (_state.GuildOf.TryAdd(member.CharacterId, guild))
                    {
                        guild.Members.Add(member);
                    }
                }

                _state.Guilds[guild.Id] = guild;
                _state.GuildByTag[guild.Tag] = guild;
                _ = _state.GuildNames.Add(GuildNameRules.NameKey(guild.Name));
                _ = _state.GuildTags.Add(guild.Tag);
            }
        }
    }

    public ValueTask HandleAsync(ulong connectionId, GuildAction action, string? targetName, string? guildName, string? guildTag, string? notice = null) =>
        action is GuildAction.Leave or GuildAction.Kick or GuildAction.Promote or GuildAction.Demote or GuildAction.TransferLeader or GuildAction.Disband
            ? this.ChangeMembershipAsync(connectionId, action, targetName)
            : this.DispatchAsync(connectionId, action, targetName, guildName, guildTag, notice);

    /// <summary>Runs a change of membership or rank while no vault operation of the guild is in flight (ADR-085).</summary>
    private async ValueTask ChangeMembershipAsync(ulong connectionId, GuildAction action, string? targetName)
    {
        Guild? guild = null;
        lock (_state.Gate)
        {
            if (_state.ByConnection.TryGetValue(connectionId, out SocialMember? me))
            {
                _ = _state.GuildOf.TryGetValue(me.CharacterId, out guild);
            }
        }

        if (guild is null)
        {
            await this.DispatchAsync(connectionId, action, targetName, null, null, null).ConfigureAwait(false);
            return;
        }

        SemaphoreSlim guildLock = await _state.LockGuildAsync(guild.Id).ConfigureAwait(false);
        try
        {
            if (this.WouldEmptyGuild(connectionId, action) && _vault is not null && await _vault.HasItemsAsync(guild.Id).ConfigureAwait(false))
            {
                _state.Notices.Notify(connectionId, SystemNoticeKind.GuildVaultNotEmpty);
                return;
            }

            await this.DispatchAsync(connectionId, action, targetName, null, null, null).ConfigureAwait(false);
        }
        finally
        {
            _ = guildLock.Release();
        }
    }

    private bool WouldEmptyGuild(ulong connectionId, GuildAction action)
    {
        lock (_state.Gate)
        {
            if (!_state.ByConnection.TryGetValue(connectionId, out SocialMember? me) || !_state.GuildOf.TryGetValue(me.CharacterId, out Guild? guild))
            {
                return false;
            }

            return action == GuildAction.Disband
                ? GuildPermissions.CanDisband(guild.RankOf(me.CharacterId))
                : action == GuildAction.Leave && guild.Members.Count <= 1;
        }
    }

    private ValueTask DispatchAsync(ulong connectionId, GuildAction action, string? targetName, string? guildName, string? guildTag, string? notice) => action switch
    {
        GuildAction.Create => this.CreateGuildAsync(connectionId, guildName, guildTag),
        GuildAction.Invite => this.InviteAsync(connectionId, targetName),
        GuildAction.Leave => this.LeaveAsync(connectionId),
        GuildAction.Kick or GuildAction.Promote or GuildAction.Demote or GuildAction.TransferLeader => this.ChangeMemberAsync(connectionId, action, targetName),
        GuildAction.Disband => this.DisbandAsync(connectionId),
        GuildAction.SetNotice => this.SetNoticeAsync(connectionId, notice),
        GuildAction.Apply => _applications?.ApplyAsync(connectionId, guildTag) ?? ValueTask.CompletedTask,
        GuildAction.CancelApplication => _applications?.CancelAsync(connectionId, guildTag) ?? ValueTask.CompletedTask,
        GuildAction.AcceptApplication => _applications?.ReviewAsync(connectionId, accept: true, targetName) ?? ValueTask.CompletedTask,
        GuildAction.DeclineApplication => _applications?.ReviewAsync(connectionId, accept: false, targetName) ?? ValueTask.CompletedTask,
        GuildAction.None => _state.RefuseAsync(connectionId, SystemNoticeKind.MessageRejected),
        _ => _state.RefuseAsync(connectionId, SystemNoticeKind.MessageRejected),
    };

    private async ValueTask CreateGuildAsync(ulong connectionId, string? guildName, string? guildTag)
    {
        if (!_names.TryCleanName(guildName, out string name) || !_names.TryCleanTag(guildTag, out string tag))
        {
            await _state.RefuseAsync(connectionId, SystemNoticeKind.GuildNameInvalid).ConfigureAwait(false);
            return;
        }

        string nameKey = GuildNameRules.NameKey(name);
        SocialMember me;
        lock (_state.Gate)
        {
            if (!_state.ByConnection.TryGetValue(connectionId, out SocialMember? sender))
            {
                return;
            }

            me = sender;
            if (_state.GuildOf.ContainsKey(me.CharacterId) || _state.Founding.Contains(me.CharacterId))
            {
                _state.Notices.Notify(connectionId, SystemNoticeKind.AlreadyInGuild, me.Name);
                return;
            }

            if (_state.GuildNames.Contains(nameKey) || _state.GuildTags.Contains(tag))
            {
                _state.Notices.Notify(connectionId, SystemNoticeKind.GuildNameTaken);
                return;
            }

            // Reserve the name, the tag and the founder while the gold is charged on the world tick.
            _ = _state.GuildNames.Add(nameKey);
            _ = _state.GuildTags.Add(tag);
            _ = _state.Founding.Add(me.CharacterId);
        }

        long cost = Math.Max(0L, _createCost());
        bool paid = cost == 0L || _gold is null || await _gold.TryChargeGoldAsync(connectionId, cost).ConfigureAwait(false);
        Guild guild;
        List<ulong> everyone = [];
        List<(ulong[] Officers, GuildApplicationsView View)> appUpdates = [];
        lock (_state.Gate)
        {
            _ = _state.Founding.Remove(me.CharacterId);
            if (!paid)
            {
                _ = _state.GuildNames.Remove(nameKey);
                _ = _state.GuildTags.Remove(tag);
                _state.Notices.Notify(connectionId, SystemNoticeKind.InsufficientGold, cost.ToString(CultureInfo.InvariantCulture));
                return;
            }

            guild = new Guild(Guid.NewGuid(), name, tag, _time.GetUtcNow());
            guild.Members.Add(new GuildMemberRecord(me.CharacterId, me.Name, GuildRank.Leader, me.Power, me.ClassId, 0L, _time.GetUtcNow().ToUnixTimeSeconds()));
            _state.Guilds[guild.Id] = guild;
            _state.GuildByTag[guild.Tag] = guild;
            _state.GuildOf[me.CharacterId] = guild;
            _state.Achievements?.Reach(me.CharacterId, AchievementCounter.GuildJoined, 1U);
            HashSet<Guid> touchedGuilds = [];
            _state.ClearApplicationsForCharacterLocked(me.CharacterId, touchedGuilds);
            this.CollectApplicationUpdatesLocked(touchedGuilds, appUpdates);
            GuildRecord record = guild.ToRecord();
            _state.Saves.Enqueue(store => store.SaveGuildAsync(record));
            everyone.AddRange(_state.ByConnection.Keys);
        }

        _state.Notices.Notify(connectionId, SystemNoticeKind.GuildCreated, name, tag);
        this.SendGuildInfo(guild);
        this.SendTags(everyone, me.Name, tag);
        this.SendApplicationUpdates(appUpdates);
        await _state.DrainSavesAsync().ConfigureAwait(false);
    }

    private ValueTask InviteAsync(ulong connectionId, string? targetName)
    {
        if (!ChatTextSanitizer.TryCleanName(targetName, ChatLimits.MaxNameLength, out string name))
        {
            return _state.RefuseAsync(connectionId, SystemNoticeKind.PlayerNotFound, SocialState.ShortName(targetName));
        }

        SocialMember me;
        SocialMember target;
        Guild guild;
        lock (_state.Gate)
        {
            if (!_state.ByConnection.TryGetValue(connectionId, out SocialMember? sender))
            {
                return ValueTask.CompletedTask;
            }

            me = sender;
            if (!_state.GuildOf.TryGetValue(me.CharacterId, out Guild? own))
            {
                return _state.RefuseAsync(connectionId, SystemNoticeKind.NotInGuild);
            }

            guild = own;
            if (!GuildPermissions.CanInvite(guild.RankOf(me.CharacterId)))
            {
                return _state.RefuseAsync(connectionId, SystemNoticeKind.GuildPermissionDenied);
            }

            if (!_state.ByName.TryGetValue(name, out SocialMember? found))
            {
                return _state.RefuseAsync(connectionId, SystemNoticeKind.PlayerNotFound, name);
            }

            target = found;
            if (_state.GuildOf.ContainsKey(target.CharacterId) || _state.Founding.Contains(target.CharacterId))
            {
                return _state.RefuseAsync(connectionId, SystemNoticeKind.AlreadyInGuild, target.Name);
            }

            if (guild.Members.Count >= SocialLimits.MaxGuildMembers)
            {
                return _state.RefuseAsync(connectionId, SystemNoticeKind.GuildFull);
            }

            if (!me.Requests.TryTake(_time.GetUtcNow(), _rules))
            {
                return _state.RefuseAsync(connectionId, SystemNoticeKind.TooManyRequests);
            }
        }

        if (_blocks?.IsBlocking(target.ConnectionId, me.Name) != true)
        {
            Guid guildId = guild.Id;
            Guid inviterId = me.CharacterId;
            Guid targetId = target.CharacterId;
            _ = _state.Notices.Offer(
                target.ConnectionId,
                SystemNoticeKind.GuildInvite,
                TimeSpan.FromSeconds(_rules.OfferLifetimeSeconds),
                accept => _ = this.CompleteGuildInviteAsync(guildId, inviterId, targetId, accept),
                me.Name,
                guild.Name);
        }

        _state.Notices.Notify(connectionId, SystemNoticeKind.GuildInviteSent, target.Name);
        return ValueTask.CompletedTask;
    }

    private async Task CompleteGuildInviteAsync(Guid guildId, Guid inviterId, Guid targetId, bool accept)
    {
        SocialMember target;
        Guild guild;
        List<ulong> members = [];
        List<ulong> everyone = [];
        List<(ulong[] Officers, GuildApplicationsView View)> appUpdates = [];
        lock (_state.Gate)
        {
            if (!_state.ById.TryGetValue(targetId, out SocialMember? t))
            {
                return;
            }

            target = t;
            _ = _state.ById.TryGetValue(inviterId, out SocialMember? inviter);
            if (!accept)
            {
                if (inviter is not null)
                {
                    _state.Notices.Notify(inviter.ConnectionId, SystemNoticeKind.RequestDeclined, target.Name);
                }

                return;
            }

            // The invite stands only while the guild exists and the inviter may still invite into it.
            if (!_state.Guilds.TryGetValue(guildId, out Guild? g) || !GuildPermissions.CanInvite(g.RankOf(inviterId)))
            {
                _state.Notices.Notify(target.ConnectionId, SystemNoticeKind.OfferExpired);
                return;
            }

            guild = g;
            if (_state.GuildOf.ContainsKey(targetId) || _state.Founding.Contains(targetId))
            {
                _state.Notices.Notify(target.ConnectionId, SystemNoticeKind.AlreadyInGuild, target.Name);
                return;
            }

            if (guild.Members.Count >= SocialLimits.MaxGuildMembers)
            {
                _state.Notices.Notify(target.ConnectionId, SystemNoticeKind.GuildFull);
                return;
            }

            guild.Members.Add(new GuildMemberRecord(targetId, target.Name, GuildRank.Member, target.Power, target.ClassId, 0L, _time.GetUtcNow().ToUnixTimeSeconds()));
            _state.GuildOf[targetId] = guild;
            _state.Achievements?.Reach(targetId, AchievementCounter.GuildJoined, 1U);
            HashSet<Guid> touchedGuilds = [];
            _state.ClearApplicationsForCharacterLocked(targetId, touchedGuilds);
            this.CollectApplicationUpdatesLocked(touchedGuilds, appUpdates);
            GuildRecord record = guild.ToRecord();
            _state.Saves.Enqueue(store => store.SaveGuildAsync(record));
            this.CollectOnlineMembersLocked(guild, members);
            everyone.AddRange(_state.ByConnection.Keys);
        }

        this.NotifyAll(members, SystemNoticeKind.GuildJoined, target.Name);
        this.SendGuildInfo(guild);
        this.SendTags(everyone, target.Name, guild.Tag);
        this.SendApplicationUpdates(appUpdates);
        await _state.DrainSavesAsync().ConfigureAwait(false);
    }

    private async ValueTask LeaveAsync(ulong connectionId)
    {
        Guild guild;
        string myName;
        List<ulong> members = [];
        List<ulong> everyone = [];
        bool disband;
        lock (_state.Gate)
        {
            if (!_state.ByConnection.TryGetValue(connectionId, out SocialMember? me))
            {
                return;
            }

            if (!_state.GuildOf.TryGetValue(me.CharacterId, out Guild? own))
            {
                _state.Notices.Notify(connectionId, SystemNoticeKind.NotInGuild);
                return;
            }

            guild = own;
            myName = me.Name;
            if (!GuildPermissions.CanLeave(guild.RankOf(me.CharacterId), guild.Members.Count))
            {
                _state.Notices.Notify(connectionId, SystemNoticeKind.GuildPermissionDenied);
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
                _ = _state.GuildOf.Remove(me.CharacterId);
                GuildRecord record = guild.ToRecord();
                _state.Saves.Enqueue(store => store.SaveGuildAsync(record));
            }

            everyone.AddRange(_state.ByConnection.Keys);
        }

        if (disband)
        {
            this.NotifyAll(members, SystemNoticeKind.GuildDisbanded, guild.Name);
            _sink.SendGuildApplications([connectionId], GuildApplicationCommands.EmptyApplicationsView());
        }
        else
        {
            this.NotifyAll(members, SystemNoticeKind.GuildLeft, myName);
            this.SendGuildInfo(guild);
            _sink.SendGuildApplications([connectionId], GuildApplicationCommands.EmptyApplicationsView());
        }

        _sink.SendGuildInfo(connectionId, this.EmptyView());
        this.SendTags(everyone, myName, string.Empty);
        await _state.DrainSavesAsync().ConfigureAwait(false);
    }

    private async ValueTask SetNoticeAsync(ulong connectionId, string? rawNotice)
    {
        string trimmed = (rawNotice ?? string.Empty).Trim();
        string cleanNotice;
        if (trimmed.Length == 0)
        {
            cleanNotice = string.Empty;
        }
        else if (ChatTextSanitizer.TryClean(trimmed, SocialLimits.MaxGuildNoticeLength, out string cleaned))
        {
            cleanNotice = _names.MaskText(cleaned);
        }
        else
        {
            await _state.RefuseAsync(connectionId, SystemNoticeKind.GuildNoticeInvalid).ConfigureAwait(false);
            return;
        }

        Guild guild;
        string editorName;
        List<ulong> members = [];
        lock (_state.Gate)
        {
            if (!_state.ByConnection.TryGetValue(connectionId, out SocialMember? me))
            {
                return;
            }

            if (!_state.GuildOf.TryGetValue(me.CharacterId, out Guild? own))
            {
                _state.Notices.Notify(connectionId, SystemNoticeKind.NotInGuild);
                return;
            }

            guild = own;
            if (!GuildPermissions.CanEditNotice(guild.RankOf(me.CharacterId)))
            {
                _state.Notices.Notify(connectionId, SystemNoticeKind.GuildPermissionDenied);
                return;
            }

            guild.Notice = cleanNotice;
            editorName = me.Name;
            this.CollectOnlineMembersLocked(guild, members);
            GuildRecord record = guild.ToRecord();
            _state.Saves.Enqueue(store => store.SaveGuildAsync(record));
        }

        this.NotifyAll(members, SystemNoticeKind.GuildNoticeUpdated, editorName);
        this.SendGuildInfo(guild);
        await _state.DrainSavesAsync().ConfigureAwait(false);
    }

    private async ValueTask ChangeMemberAsync(ulong connectionId, GuildAction action, string? targetName)
    {
        if (!ChatTextSanitizer.TryCleanName(targetName, ChatLimits.MaxNameLength, out string name))
        {
            await _state.RefuseAsync(connectionId, SystemNoticeKind.PlayerNotFound, SocialState.ShortName(targetName)).ConfigureAwait(false);
            return;
        }

        Guild guild;
        string memberName;
        List<ulong> members = [];
        List<ulong> everyone = [];
        ulong kickedConnection = 0UL;
        ulong targetConnectionForAppSync = 0UL;
        GuildApplicationsView? currentAppView = null;
        bool clearTargetAppSync = false;
        SystemNoticeKind kind;
        string[] args;
        lock (_state.Gate)
        {
            if (!_state.ByConnection.TryGetValue(connectionId, out SocialMember? me))
            {
                return;
            }

            if (!_state.GuildOf.TryGetValue(me.CharacterId, out Guild? own))
            {
                _state.Notices.Notify(connectionId, SystemNoticeKind.NotInGuild);
                return;
            }

            guild = own;
            int target = guild.IndexOf(name);
            if (target < 0)
            {
                _state.Notices.Notify(connectionId, SystemNoticeKind.NotInGuild);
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
                GuildAction.None
                or GuildAction.Create
                or GuildAction.Invite
                or GuildAction.Leave
                or GuildAction.Disband
                or GuildAction.SetNotice
                or GuildAction.Apply
                or GuildAction.CancelApplication
                or GuildAction.AcceptApplication
                or GuildAction.DeclineApplication => false,
                _ => false,
            };

            if (!allowed)
            {
                _state.Notices.Notify(connectionId, SystemNoticeKind.GuildPermissionDenied);
                return;
            }

            this.CollectOnlineMembersLocked(guild, members);
            if (action == GuildAction.Kick)
            {
                guild.Members.RemoveAt(target);
                _ = _state.GuildOf.Remove(targetRecord.CharacterId);
                if (_state.ById.TryGetValue(targetRecord.CharacterId, out SocialMember? kicked))
                {
                    kickedConnection = kicked.ConnectionId;
                }

                kind = SystemNoticeKind.GuildKicked;
                args = [memberName];
                everyone.AddRange(_state.ByConnection.Keys);
            }
            else if (action is GuildAction.Promote or GuildAction.Demote)
            {
                GuildRank rank = action == GuildAction.Promote ? GuildRank.Officer : GuildRank.Member;
                guild.Members[target] = targetRecord with { Rank = rank };
                kind = SystemNoticeKind.GuildRankChanged;
                args = [memberName, ((byte)rank).ToString(CultureInfo.InvariantCulture)];
                if (_state.ById.TryGetValue(targetRecord.CharacterId, out SocialMember? promotedOnline))
                {
                    targetConnectionForAppSync = promotedOnline.ConnectionId;
                    if (GuildPermissions.CanManageApplications(rank) && _applications is not null)
                    {
                        currentAppView = _applications.BuildApplicationsViewLocked(guild);
                    }
                    else
                    {
                        clearTargetAppSync = true;
                    }
                }
            }
            else
            {
                guild.Members[target] = targetRecord with { Rank = GuildRank.Leader };
                int leader = guild.IndexOf(me.CharacterId);
                guild.Members[leader] = guild.Members[leader] with { Rank = GuildRank.Officer };
                kind = SystemNoticeKind.GuildLeaderChanged;
                args = [memberName];
                if (_state.ById.TryGetValue(targetRecord.CharacterId, out SocialMember? newLeaderOnline) && _applications is not null)
                {
                    targetConnectionForAppSync = newLeaderOnline.ConnectionId;
                    currentAppView = _applications.BuildApplicationsViewLocked(guild);
                }
            }

            GuildRecord record = guild.ToRecord();
            _state.Saves.Enqueue(store => store.SaveGuildAsync(record));
        }

        this.NotifyAll(members, kind, args);
        this.SendGuildInfo(guild);
        if (targetConnectionForAppSync != 0UL)
        {
            if (clearTargetAppSync)
            {
                _sink.SendGuildApplications([targetConnectionForAppSync], GuildApplicationCommands.EmptyApplicationsView());
            }
            else if (currentAppView is not null)
            {
                _sink.SendGuildApplications([targetConnectionForAppSync], currentAppView);
            }
        }

        if (action == GuildAction.Kick)
        {
            if (kickedConnection != 0UL)
            {
                _sink.SendGuildInfo(kickedConnection, this.EmptyView());
                _sink.SendGuildApplications([kickedConnection], GuildApplicationCommands.EmptyApplicationsView());
            }

            this.SendTags(everyone, memberName, string.Empty);
        }

        await _state.DrainSavesAsync().ConfigureAwait(false);
    }

    private async ValueTask DisbandAsync(ulong connectionId)
    {
        Guild guild;
        List<ulong> members = [];
        List<ulong> everyone = [];
        lock (_state.Gate)
        {
            if (!_state.ByConnection.TryGetValue(connectionId, out SocialMember? me))
            {
                return;
            }

            if (!_state.GuildOf.TryGetValue(me.CharacterId, out Guild? own))
            {
                _state.Notices.Notify(connectionId, SystemNoticeKind.NotInGuild);
                return;
            }

            guild = own;
            if (!GuildPermissions.CanDisband(guild.RankOf(me.CharacterId)))
            {
                _state.Notices.Notify(connectionId, SystemNoticeKind.GuildPermissionDenied);
                return;
            }

            this.CollectOnlineMembersLocked(guild, members);
            this.RemoveGuildLocked(guild);
            everyone.AddRange(_state.ByConnection.Keys);
        }

        this.NotifyAll(members, SystemNoticeKind.GuildDisbanded, guild.Name);
        GuildInfoView empty = this.EmptyView();
        GuildApplicationsView emptyApps = GuildApplicationCommands.EmptyApplicationsView();
        for (int i = 0; i < members.Count; i++)
        {
            _sink.SendGuildInfo(members[i], empty);
            _sink.SendGuildApplications([members[i]], emptyApps);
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

        await _state.DrainSavesAsync().ConfigureAwait(false);
    }

    /// <summary>Removes a guild and frees its name and tag. Under the gate; the member list stays for the caller.</summary>
    private void RemoveGuildLocked(Guild guild)
    {
        _ = _state.Guilds.Remove(guild.Id);
        _ = _state.GuildByTag.Remove(guild.Tag);
        _ = _state.GuildNames.Remove(GuildNameRules.NameKey(guild.Name));
        _ = _state.GuildTags.Remove(guild.Tag);
        for (int i = 0; i < guild.Members.Count; i++)
        {
            _ = _state.GuildOf.Remove(guild.Members[i].CharacterId);
        }

        _state.ClearApplicationsForGuildLocked(guild.Id);
        Guid id = guild.Id;
        _state.Saves.Enqueue(store => store.DeleteGuildAsync(id));
    }

    internal void CollectOnlineMembersLocked(Guild guild, List<ulong> output)
    {
        for (int i = 0; i < guild.Members.Count; i++)
        {
            if (_state.ById.TryGetValue(guild.Members[i].CharacterId, out SocialMember? online))
            {
                output.Add(online.ConnectionId);
            }
        }
    }

    internal void CollectGuildInfosLocked(Guild guild, List<(ulong, GuildInfoView)> output)
    {
        int count = guild.Members.Count;
        string[] names = new string[count];
        byte[] ranks = new byte[count];
        byte[] online = new byte[count];
        ulong[] powers = new ulong[count];
        byte[] classIds = new byte[count];
        long[] lastOnline = new long[count];
        for (int i = 0; i < count; i++)
        {
            GuildMemberRecord m = guild.Members[i];
            names[i] = m.Name;
            ranks[i] = (byte)m.Rank;
            if (_state.ById.TryGetValue(m.CharacterId, out SocialMember? live))
            {
                online[i] = 1;
                powers[i] = live.Power;
                classIds[i] = live.ClassId;
                lastOnline[i] = 0L;
            }
            else
            {
                online[i] = 0;
                powers[i] = m.Power;
                classIds[i] = m.ClassId;
                lastOnline[i] = m.LastOnlineUnixSeconds;
            }
        }

        (ushort bxhRank, ulong totalPower) = _directory.ComputeRankAndPowerLocked(guild);
        long createdUnix = guild.CreatedUtc.ToUnixTimeSeconds();
        uint cost = this.CreateCost();
        for (int i = 0; i < count; i++)
        {
            if (_state.ById.TryGetValue(guild.Members[i].CharacterId, out SocialMember? member))
            {
                output.Add((member.ConnectionId, new GuildInfoView(
                    guild.Name,
                    guild.Tag,
                    guild.Members[i].Rank,
                    names,
                    ranks,
                    online,
                    cost,
                    powers,
                    classIds,
                    lastOnline,
                    createdUnix,
                    guild.Notice,
                    bxhRank,
                    totalPower)));
            }
        }
    }

    private void CollectApplicationUpdatesLocked(HashSet<Guid> touchedGuildIds, List<(ulong[] Officers, GuildApplicationsView View)> output)
    {
        if (_applications is null || touchedGuildIds.Count == 0)
        {
            return;
        }

        foreach (Guid gid in touchedGuildIds)
        {
            if (_state.Guilds.TryGetValue(gid, out Guild? other))
            {
                List<ulong> officers = [];
                _applications.CollectOnlineOfficersLocked(other, officers);
                if (officers.Count > 0)
                {
                    output.Add(([.. officers], _applications.BuildApplicationsViewLocked(other)));
                }
            }
        }
    }

    private void SendApplicationUpdates(List<(ulong[] Officers, GuildApplicationsView View)> updates)
    {
        for (int i = 0; i < updates.Count; i++)
        {
            _sink.SendGuildApplications(updates[i].Officers, updates[i].View);
        }
    }

    internal (string[] Names, string[] Tags) BuildTagSnapshotLocked()
    {
        List<string> names = [];
        List<string> tags = [];
        foreach (SocialMember member in _state.ByConnection.Values)
        {
            if (_state.GuildOf.TryGetValue(member.CharacterId, out Guild? guild))
            {
                names.Add(member.Name);
                tags.Add(guild.Tag);
            }
        }

        return ([.. names], [.. tags]);
    }

    internal void SendGuildInfo(Guild guild)
    {
        List<(ulong, GuildInfoView)> infos = [];
        lock (_state.Gate)
        {
            if (_state.Guilds.ContainsKey(guild.Id))
            {
                this.CollectGuildInfosLocked(guild, infos);
            }
        }

        this.SendInfos(infos);
    }

    internal void SendInfos(List<(ulong Connection, GuildInfoView View)> infos)
    {
        for (int i = 0; i < infos.Count; i++)
        {
            _sink.SendGuildInfo(infos[i].Connection, infos[i].View);
        }
    }

    internal void SendTags(List<ulong> recipients, string name, string tag)
    {
        if (recipients.Count > 0)
        {
            _sink.SendGuildTags(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(recipients), replace: false, [name], [tag]);
        }
    }

    internal void NotifyAll(List<ulong> recipients, SystemNoticeKind kind, params string[] args)
    {
        for (int i = 0; i < recipients.Count; i++)
        {
            _state.Notices.Notify(recipients[i], kind, args);
        }
    }

    internal GuildInfoView EmptyView() => new(string.Empty, string.Empty, GuildRank.None, [], [], [], this.CreateCost(), [], [], [], 0L, string.Empty, 0, 0U);

    internal uint CreateCost() => (uint)Math.Clamp(_createCost(), 0L, uint.MaxValue);
}
