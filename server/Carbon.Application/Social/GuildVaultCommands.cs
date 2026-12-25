// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Social;
using Carbon.Application.Persistence;
using Carbon.Abstractions.World;
using Carbon.Contracts.Social;
using Carbon.Economy.Config;
using Carbon.Economy.Vault;
using Carbon.Items.Containers;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.Social;

/// <summary>
/// Guild vault commands (ADR-085). Each runs alone for its guild: load the saved vault, let the world tick apply the
/// player's side, commit character, vault and log in one transaction, let the tick finish, then answer. No world lock is
/// ever held here and no social gate is held across an await.
/// </summary>
internal sealed partial class GuildVaultCommands
{
    private readonly SocialState _state;
    private readonly GuildRegistry _registry;
    private readonly ISocialOutboundSink _sink;
    private readonly IGuildVaultStore _store;
    private readonly IGuildVaultWorld _world;
    private readonly Func<GuildConfig> _config;
    private readonly TimeProvider _time;

    // Connections that opened the vault and get the changes others make. Guarded by the social gate.
    private readonly HashSet<ulong> _viewers = [];

    public GuildVaultCommands(
        SocialState state,
        GuildRegistry registry,
        ISocialOutboundSink sink,
        IGuildVaultStore store,
        IGuildVaultWorld world,
        Func<GuildConfig> config,
        TimeProvider time)
    {
        _state = state;
        _registry = registry;
        _sink = sink;
        _store = store;
        _world = world;
        _config = config;
        _time = time;
    }

    public async ValueTask HandleAsync(ulong connectionId, GuildVaultRequest request)
    {
        if (request.Action > GuildVaultAction.Donate)
        {
            this.Refuse(connectionId, request.Action, GuildVaultResult.Invalid);
            return;
        }

        if (!this.TryGetMember(connectionId, out Member member))
        {
            this.Refuse(connectionId, request.Action, GuildVaultResult.NotInGuild);
            return;
        }

        SemaphoreSlim guildLock = await _state.LockGuildAsync(member.GuildId).ConfigureAwait(false);
        try
        {
            // Read again under the guild lock: a kick or a rank change that was running has finished.
            if (!this.TryGetMember(connectionId, out Member current) || current.GuildId != member.GuildId)
            {
                this.Refuse(connectionId, request.Action, GuildVaultResult.NotInGuild);
                return;
            }

            await _state.DrainSavesAsync().ConfigureAwait(false);
            await this.RunAsync(current, request).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogFailure(_state.Logger, member.GuildId, ex);
            this.Refuse(connectionId, request.Action, GuildVaultResult.StorageFailed);
        }
        finally
        {
            _ = guildLock.Release();
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Guild vault operation failed (guild {GuildId}).")]
    private static partial void LogFailure(ILogger logger, Guid guildId, Exception ex);

    private async Task RunAsync(Member member, GuildVaultRequest request)
    {
        GuildConfig config = _config();
        GuildVaultRecord vault = await _store.LoadAsync(member.GuildId).ConfigureAwait(false);
        GuildVaultProgress progress = GuildVaultRules.Progress(config, vault.Donated, vault.Level);
        DateTimeOffset now = _time.GetUtcNow();
        long dayStart = new DateTimeOffset(now.UtcDateTime.Date, TimeSpan.Zero).ToUnixTimeMilliseconds();
        int withdrawn = member.Rank >= GuildRank.Officer
            ? 0
            : await _store.CountWithdrawalsAsync(member.GuildId, member.CharacterId, dayStart).ConfigureAwait(false);

        if (request.Action == GuildVaultAction.Withdraw && member.Rank < GuildRank.Officer)
        {
            GuildVaultResult? refusal =
                now.ToUnixTimeSeconds() - member.JoinedUnixSeconds < config.MemberWithdrawWaitHours * 3600L ? GuildVaultResult.JoinedTooRecently
                : withdrawn >= config.MemberWithdrawalsPerDay ? GuildVaultResult.DailyLimit
                : null;
            if (refusal is { } why)
            {
                this.SendStatus(member.ConnectionId, request.Action, why, vault.Slots, progress, vault.Donated, Left(config, member.Rank, withdrawn));
                return;
            }
        }

        if (request.Action == GuildVaultAction.Donate && progress.NextLevelGold == 0L)
        {
            this.SendStatus(member.ConnectionId, request.Action, GuildVaultResult.MaxLevel, vault.Slots, progress, vault.Donated, Left(config, member.Rank, withdrawn));
            return;
        }

        ItemSlot[] slots = new ItemSlot[SocialLimits.MaxGuildVaultSlots];
        foreach (GuildVaultSlotRecord slot in vault.Slots)
        {
            if (slot.Slot < slots.Length)
            {
                slots[slot.Slot] = slot.Item;
            }
        }

        GuildVaultTicket ticket = new()
        {
            ConnectionId = member.ConnectionId,
            CharacterId = member.CharacterId,
            Action = request.Action,
            VaultSlot = request.VaultSlot == byte.MaxValue ? -1 : request.VaultSlot,
            BagSlot = request.BagSlot == ushort.MaxValue ? -1 : request.BagSlot,
            Quantity = request.Quantity,
            ExpectedItemId = request.ExpectedItemId,
            Gold = request.Gold,
            Capacity = progress.Slots,
            Vault = slots,
        };
        await _world.PrepareVaultAsync(ticket).ConfigureAwait(false);
        if (ticket.Result != GuildVaultResult.Ok)
        {
            bool atChest = ticket.Result is not (GuildVaultResult.OutOfReach or GuildVaultResult.Unavailable);
            this.SendStatus(
                member.ConnectionId, request.Action, ticket.Result, atChest ? vault.Slots : null, progress, vault.Donated, Left(config, member.Rank, withdrawn));
            return;
        }

        if (request.Action == GuildVaultAction.Open)
        {
            lock (_state.Gate)
            {
                _ = _viewers.Add(member.ConnectionId);
            }

            this.SendStatus(member.ConnectionId, request.Action, GuildVaultResult.Ok, vault.Slots, progress, vault.Donated, Left(config, member.Rank, withdrawn));
            if (await this.TryLoadLogAsync(member.GuildId).ConfigureAwait(false) is { } lines)
            {
                _sink.SendGuildVaultLog(member.ConnectionId, lines);
            }

            return;
        }

        long donated = vault.Donated + (request.Action == GuildVaultAction.Donate ? ticket.Gold : 0L);
        GuildVaultProgress after = GuildVaultRules.Progress(config, donated, progress.Level);
        bool committed = false;
        try
        {
            await ticket.PriorWrites.ConfigureAwait(false);
            GuildVaultCommit commit = new(
                Guid.NewGuid(),
                member.GuildId,
                ticket.Character!,
                ticket.Changed,
                after.Level,
                donated,
                new GuildVaultLogEntry(
                    member.CharacterId,
                    member.Name,
                    request.Action switch
                    {
                        GuildVaultAction.Deposit => GuildVaultLogKind.Deposit,
                        GuildVaultAction.Withdraw => GuildVaultLogKind.Withdraw,
                        GuildVaultAction.Donate or GuildVaultAction.Open or _ => GuildVaultLogKind.Donate,
                    },
                    request.Action == GuildVaultAction.Donate ? (ushort)0 : (ushort)ticket.Moved.ItemId,
                    request.Action == GuildVaultAction.Donate ? ticket.Gold : ticket.Moved.Quantity,
                    now.ToUnixTimeMilliseconds()),
                dayStart);
            committed = await this.CommitAsync(commit).ConfigureAwait(false);
        }
        finally
        {
            await _world.CompleteVaultAsync(ticket, committed).ConfigureAwait(false);
        }

        if (!committed)
        {
            this.SendStatus(
                member.ConnectionId, request.Action, GuildVaultResult.StorageFailed, vault.Slots, progress, vault.Donated, Left(config, member.Rank, withdrawn));
            return;
        }

        if (request.Action == GuildVaultAction.Withdraw && member.Rank < GuildRank.Officer)
        {
            withdrawn++;
        }

        await this.PublishAsync(member, request.Action, after, donated, Left(config, member.Rank, withdrawn), config, dayStart).ConfigureAwait(false);
    }

    /// <summary>Commits, and finds out what happened when the answer is lost: the reply waits until it is known.</summary>
    private async Task<bool> CommitAsync(GuildVaultCommit commit)
    {
        try
        {
            await _store.CommitAsync(commit).ConfigureAwait(false);
            return true;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogFailure(_state.Logger, commit.GuildId, ex);
        }

        return await LostAnswerCommit.ResolveAsync(
            () => _store.IsCommittedAsync(commit.OperationId), ex => LogFailure(_state.Logger, commit.GuildId, ex), _time).ConfigureAwait(false);
    }

    private async Task PublishAsync(
        Member actor,
        GuildVaultAction action,
        GuildVaultProgress progress,
        long donated,
        byte actorLeft,
        GuildConfig config,
        long dayStart)
    {
        // The change is saved: no failure from here on may reach the actor as "nothing moved".
        IReadOnlyList<GuildVaultSlotRecord>? slots = null;
        try
        {
            slots = (await _store.LoadAsync(actor.GuildId).ConfigureAwait(false)).Slots;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogFailure(_state.Logger, actor.GuildId, ex);
        }

        IReadOnlyList<GuildVaultLogEntry>? log = await this.TryLoadLogAsync(actor.GuildId).ConfigureAwait(false);

        List<Member> others = [];
        lock (_state.Gate)
        {
            _ = _viewers.RemoveWhere(connection => !_state.ByConnection.ContainsKey(connection));
            foreach (ulong connection in _viewers)
            {
                if (connection != actor.ConnectionId && this.TryGetMember(connection, out Member other) && other.GuildId == actor.GuildId)
                {
                    others.Add(other);
                }
            }
        }

        this.SendStatus(actor.ConnectionId, action, GuildVaultResult.Ok, slots, progress, donated, actorLeft);
        if (log is not null)
        {
            _sink.SendGuildVaultLog(actor.ConnectionId, log);
        }

        foreach (Member other in others)
        {
            int withdrawn = 0;
            if (other.Rank < GuildRank.Officer)
            {
                // Each viewer is told on its own: a count that cannot be read leaves only that viewer without the news.
                try
                {
                    withdrawn = await _store.CountWithdrawalsAsync(actor.GuildId, other.CharacterId, dayStart).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    LogFailure(_state.Logger, actor.GuildId, ex);
                    continue;
                }
            }

            this.SendStatus(other.ConnectionId, GuildVaultAction.Open, GuildVaultResult.Ok, slots, progress, donated, Left(config, other.Rank, withdrawn));
            if (log is not null)
            {
                _sink.SendGuildVaultLog(other.ConnectionId, log);
            }
        }
    }

    private async Task<IReadOnlyList<GuildVaultLogEntry>?> TryLoadLogAsync(Guid guildId)
    {
        try
        {
            return await _store.LoadLogAsync(guildId, SocialLimits.GuildVaultLogLines).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogFailure(_state.Logger, guildId, ex);
            return null;
        }
    }

    private bool TryGetMember(ulong connectionId, out Member member)
    {
        lock (_state.Gate)
        {
            if (_state.ByConnection.TryGetValue(connectionId, out SocialMember? me) && _registry.TryGetGuildOfLocked(me.CharacterId, out Guild guild))
            {
                int index = guild.IndexOf(me.CharacterId);
                if (index >= 0)
                {
                    GuildMemberRecord record = guild.Members[index];
                    member = new Member(connectionId, me.CharacterId, me.Name, guild.Id, record.Rank, record.JoinedUnixSeconds);
                    return true;
                }
            }
        }

        member = default;
        return false;
    }

    private static byte Left(GuildConfig config, GuildRank rank, int withdrawn) =>
        rank >= GuildRank.Officer ? byte.MaxValue : (byte)Math.Clamp(config.MemberWithdrawalsPerDay - withdrawn, 0, byte.MaxValue - 1);

    private void Refuse(ulong connectionId, GuildVaultAction action, GuildVaultResult result) =>
        _sink.SendGuildVaultStatus(connectionId, new GuildVaultView(result, action, 0, 0, 0L, 0L, 0L, 0, []));

    private void SendStatus(
        ulong connectionId,
        GuildVaultAction action,
        GuildVaultResult result,
        IReadOnlyList<GuildVaultSlotRecord>? slots,
        GuildVaultProgress progress,
        long donated,
        byte withdrawalsLeft) =>
        _sink.SendGuildVaultStatus(
            connectionId,
            new GuildVaultView(
                result,
                action,
                progress.Level,
                slots is null ? (byte)0 : progress.Slots,
                donated,
                progress.LevelGold,
                progress.NextLevelGold,
                withdrawalsLeft,
                slots ?? []));

    private readonly record struct Member(
        ulong ConnectionId,
        Guid CharacterId,
        string Name,
        Guid GuildId,
        GuildRank Rank,
        long JoinedUnixSeconds);
}
