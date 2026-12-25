// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Social;
using Carbon.Application.Chat;
using Carbon.Application.Persistence;
using Carbon.Contracts.Social;
using Carbon.Social.Guilds;

namespace Carbon.Application.Social;

/// <summary>
/// What members ask of their guild (ADR-060): invites, leaving, the notice, kicks, ranks, the lead and disbanding.
/// </summary>
internal sealed class GuildCommands(
    SocialState state,
    SocialRules rules,
    GuildRegistry registry,
    GuildActorGate actors,
    GuildBroadcast broadcast,
    IChatBlockList? blocks,
    GuildNameRules names,
    TimeProvider time,
    IGuildVaultStore? vault)
{
    private readonly SocialState _state = state;
    private readonly SocialRules _rules = rules;
    private readonly GuildRegistry _registry = registry;
    private readonly GuildActorGate _actors = actors;
    private readonly GuildBroadcast _broadcast = broadcast;
    private readonly IChatBlockList? _blocks = blocks;
    private readonly GuildNameRules _names = names;
    private readonly TimeProvider _time = time;
    private readonly IGuildVaultStore? _vault = vault;

    public ValueTask HandleAsync(ulong connectionId, GuildAction action, string? targetName, string? notice) =>
        action is GuildAction.Leave or GuildAction.Kick or GuildAction.Promote or GuildAction.Demote or GuildAction.TransferLeader or GuildAction.Disband
            ? this.ChangeMembershipAsync(connectionId, action, targetName)
            : this.DispatchAsync(connectionId, action, targetName, notice);

    /// <summary>Runs a change of membership or rank while no vault operation of the guild is in flight (ADR-085).</summary>
    private async ValueTask ChangeMembershipAsync(ulong connectionId, GuildAction action, string? targetName)
    {
        Guild? guild = null;
        lock (_state.Gate)
        {
            if (_state.ByConnection.TryGetValue(connectionId, out SocialMember? me))
            {
                _ = _registry.TryGetGuildOfLocked(me.CharacterId, out guild);
            }
        }

        if (guild is null)
        {
            await this.DispatchAsync(connectionId, action, targetName, null).ConfigureAwait(false);
            return;
        }

        SemaphoreSlim guildLock = await _state.LockGuildAsync(guild.Id).ConfigureAwait(false);
        try
        {
            if (this.WouldEmptyGuild(connectionId, action) && _vault is not null)
            {
                bool hasItems;
                try
                {
                    hasItems = await _vault.HasItemsAsync(guild.Id).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    _state.Logger.StoreFailed(ex, "Guild vault", guild.Id);
                    _state.Notices.Notify(connectionId, SystemNoticeKind.GuildStoreFailed);
                    return;
                }

                if (hasItems)
                {
                    _state.Notices.Notify(connectionId, SystemNoticeKind.GuildVaultNotEmpty);
                    return;
                }
            }

            await this.DispatchAsync(connectionId, action, targetName, null).ConfigureAwait(false);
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
            if (!_state.ByConnection.TryGetValue(connectionId, out SocialMember? me) || !_registry.TryGetGuildOfLocked(me.CharacterId, out Guild guild))
            {
                return false;
            }

            return action == GuildAction.Disband
                ? GuildPermissions.CanDisband(guild.RankOf(me.CharacterId))
                : action == GuildAction.Leave && guild.Members.Count <= 1;
        }
    }

    private ValueTask DispatchAsync(ulong connectionId, GuildAction action, string? targetName, string? notice) => action switch
    {
        GuildAction.Invite => this.InviteAsync(connectionId, targetName),
        GuildAction.Leave => this.LeaveAsync(connectionId),
        GuildAction.Kick or GuildAction.Promote or GuildAction.Demote or GuildAction.TransferLeader => this.ChangeMemberAsync(connectionId, action, targetName),
        GuildAction.Disband => this.DisbandAsync(connectionId),
        GuildAction.SetNotice => this.SetNoticeAsync(connectionId, notice),
        GuildAction.None
        or GuildAction.Create
        or GuildAction.Apply
        or GuildAction.CancelApplication
        or GuildAction.AcceptApplication
        or GuildAction.DeclineApplication => _state.RefuseAsync(connectionId, SystemNoticeKind.MessageRejected),
        _ => _state.RefuseAsync(connectionId, SystemNoticeKind.MessageRejected),
    };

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
            if (!_actors.TryGetActorLocked(connectionId, static (rank, _) => GuildPermissions.CanInvite(rank), out GuildActor actor))
            {
                return ValueTask.CompletedTask;
            }

            (me, guild) = actor;
            if (!_state.ByName.TryGetValue(name, out SocialMember? found))
            {
                return _state.RefuseAsync(connectionId, SystemNoticeKind.PlayerNotFound, name);
            }

            target = found;
            if (_registry.IsBoundLocked(target.CharacterId))
            {
                return _state.RefuseAsync(connectionId, SystemNoticeKind.AlreadyInGuild, target.Name);
            }

            if (guild.IsFull)
            {
                return _state.RefuseAsync(connectionId, SystemNoticeKind.GuildFull);
            }

            if (!me.Requests.TryTake(_time.GetUtcNow(), _rules.MaxRequests, _rules.RequestWindowSeconds))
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
            if (!_registry.TryGetLocked(guildId, out Guild g) || !GuildPermissions.CanInvite(g.RankOf(inviterId)))
            {
                _state.Notices.Notify(target.ConnectionId, SystemNoticeKind.OfferExpired);
                return;
            }

            guild = g;
            if (_registry.IsBoundLocked(targetId))
            {
                _state.Notices.Notify(target.ConnectionId, SystemNoticeKind.AlreadyInGuild, target.Name);
                return;
            }

            HashSet<Guid> touchedGuilds = [];
            long joined = _time.GetUtcNow().ToUnixTimeSeconds();
            GuildMember recruit = new(targetId, target.Name, GuildRank.Member, target.Power, target.ClassId, 0L, joined);
            // Not in any guild, so only a full one refuses.
            if (_registry.JoinLocked(guild, recruit, touchedGuilds) != GuildRefusal.None)
            {
                _state.Notices.Notify(target.ConnectionId, SystemNoticeKind.GuildFull);
                return;
            }

            _broadcast.CollectApplicationUpdatesLocked(touchedGuilds, appUpdates);
            _broadcast.CollectOnlineMembersLocked(guild, members);
            everyone.AddRange(_state.ByConnection.Keys);
        }

        _broadcast.NotifyAll(members, SystemNoticeKind.GuildJoined, target.Name);
        _broadcast.SendGuildInfo(guild);
        _broadcast.SendTag(everyone, target.Name, guild.Tag);
        _broadcast.SendApplicationUpdates(appUpdates);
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
            // Whether this member may leave is the guild's to answer.
            if (!_actors.TryGetActorLocked(connectionId, static (_, _) => true, out GuildActor actor))
            {
                return;
            }

            guild = actor.Guild;
            myName = actor.Member.Name;
            _broadcast.CollectOnlineMembersLocked(guild, members);
            GuildRefusal refusal = guild.Leave(actor.Member.CharacterId);
            disband = refusal == GuildRefusal.LastMember;
            if (disband)
            {
                _registry.DisbandLocked(guild);
            }
            else if (refusal == GuildRefusal.None)
            {
                _registry.MemberLeftLocked(guild, actor.Member.CharacterId);
            }
            else
            {
                _state.Notices.Notify(connectionId, SystemNoticeKind.GuildPermissionDenied);
                return;
            }

            everyone.AddRange(_state.ByConnection.Keys);
        }

        if (disband)
        {
            _broadcast.NotifyAll(members, SystemNoticeKind.GuildDisbanded, guild.Name);
        }
        else
        {
            _broadcast.NotifyAll(members, SystemNoticeKind.GuildLeft, myName);
            _broadcast.SendGuildInfo(guild);
        }

        _broadcast.SendNoApplications(connectionId);
        _broadcast.SendEmptyInfo(connectionId);
        _broadcast.SendTag(everyone, myName, string.Empty);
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
            if (!_actors.TryGetActorLocked(connectionId, static (_, _) => true, out GuildActor actor))
            {
                return;
            }

            guild = actor.Guild;
            if (guild.SetNotice(actor.Member.CharacterId, cleanNotice) != GuildRefusal.None)
            {
                _state.Notices.Notify(connectionId, SystemNoticeKind.GuildPermissionDenied);
                return;
            }

            editorName = actor.Member.Name;
            _broadcast.CollectOnlineMembersLocked(guild, members);
            _state.Saves.EnqueueGuild(guild.ToRecord());
        }

        _broadcast.NotifyAll(members, SystemNoticeKind.GuildNoticeUpdated, editorName);
        _broadcast.SendGuildInfo(guild);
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
            if (!_actors.TryGetActorLocked(connectionId, static (_, _) => true, out GuildActor mine))
            {
                return;
            }

            (SocialMember me, guild) = mine;
            if (!guild.TryGetMember(name, out GuildMember targetRecord))
            {
                _state.Notices.Notify(connectionId, SystemNoticeKind.NotInGuild);
                return;
            }

            memberName = targetRecord.Name;
            _broadcast.CollectOnlineMembersLocked(guild, members);
            GuildRefusal refusal = action switch
            {
                GuildAction.Kick => guild.Kick(me.CharacterId, targetRecord.CharacterId),
                GuildAction.Promote => guild.Promote(me.CharacterId, targetRecord.CharacterId),
                GuildAction.Demote => guild.Demote(me.CharacterId, targetRecord.CharacterId),
                GuildAction.TransferLeader => guild.HandOverLead(me.CharacterId, targetRecord.CharacterId),
                GuildAction.None
                or GuildAction.Create
                or GuildAction.Invite
                or GuildAction.Leave
                or GuildAction.Disband
                or GuildAction.SetNotice
                or GuildAction.Apply
                or GuildAction.CancelApplication
                or GuildAction.AcceptApplication
                or GuildAction.DeclineApplication => GuildRefusal.NotPermitted,
                _ => GuildRefusal.NotPermitted,
            };

            if (refusal != GuildRefusal.None)
            {
                _state.Notices.Notify(connectionId, SystemNoticeKind.GuildPermissionDenied);
                return;
            }

            if (action == GuildAction.Kick)
            {
                _registry.MemberLeftLocked(guild, targetRecord.CharacterId);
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
                _state.Saves.EnqueueGuild(guild.ToRecord());
                kind = SystemNoticeKind.GuildRankChanged;
                args = [memberName, ((byte)rank).ToString(CultureInfo.InvariantCulture)];
                if (_state.ById.TryGetValue(targetRecord.CharacterId, out SocialMember? promotedOnline))
                {
                    targetConnectionForAppSync = promotedOnline.ConnectionId;
                    if (GuildPermissions.CanManageApplications(rank))
                    {
                        currentAppView = _broadcast.BuildApplicationsViewLocked(guild);
                    }
                    else
                    {
                        clearTargetAppSync = true;
                    }
                }
            }
            else
            {
                _state.Saves.EnqueueGuild(guild.ToRecord());
                kind = SystemNoticeKind.GuildLeaderChanged;
                args = [memberName];
                if (_state.ById.TryGetValue(targetRecord.CharacterId, out SocialMember? newLeaderOnline))
                {
                    targetConnectionForAppSync = newLeaderOnline.ConnectionId;
                    currentAppView = _broadcast.BuildApplicationsViewLocked(guild);
                }
            }
        }

        _broadcast.NotifyAll(members, kind, args);
        _broadcast.SendGuildInfo(guild);
        if (targetConnectionForAppSync != 0UL)
        {
            if (clearTargetAppSync)
            {
                _broadcast.SendNoApplications(targetConnectionForAppSync);
            }
            else if (currentAppView is not null)
            {
                _broadcast.SendApplications([targetConnectionForAppSync], currentAppView);
            }
        }

        if (action == GuildAction.Kick)
        {
            if (kickedConnection != 0UL)
            {
                _broadcast.SendEmptyInfo(kickedConnection);
                _broadcast.SendNoApplications(kickedConnection);
            }

            _broadcast.SendTag(everyone, memberName, string.Empty);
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
            if (!_actors.TryGetActorLocked(connectionId, static (rank, _) => GuildPermissions.CanDisband(rank), out GuildActor actor))
            {
                return;
            }

            guild = actor.Guild;
            _broadcast.CollectOnlineMembersLocked(guild, members);
            _registry.DisbandLocked(guild);
            everyone.AddRange(_state.ByConnection.Keys);
        }

        _broadcast.NotifyAll(members, SystemNoticeKind.GuildDisbanded, guild.Name);
        for (int i = 0; i < members.Count; i++)
        {
            _broadcast.SendEmptyInfo(members[i]);
            _broadcast.SendNoApplications(members[i]);
        }

        string[] names = new string[guild.Members.Count];
        string[] tags = new string[guild.Members.Count];
        for (int i = 0; i < names.Length; i++)
        {
            names[i] = guild.Members[i].Name;
            tags[i] = string.Empty;
        }

        _broadcast.SendTags(everyone, names, tags);
        await _state.DrainSavesAsync().ConfigureAwait(false);
    }
}
