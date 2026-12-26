// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Social;
using Carbon.Abstractions.World;
using Carbon.Contracts.Social;
using Carbon.Economy.Config;
using Carbon.Economy.Handover;
using Carbon.Economy.Vault;
using Carbon.Items.Containers;
using Carbon.Social.Guilds;

namespace Carbon.Application.Social.Vault;

/// <summary>
/// One vault operation of a member, run in the guild's turn: load the saved vault, let the world tick apply the
/// player's side, commit character, vault and log in one transaction, let the tick finish, then answer. No world lock is
/// ever held here and no social gate is held across an await.
/// </summary>
internal sealed class VaultOperation(
    IPreparedStepWorld<GuildVaultTicket> world,
    Func<GuildConfig> config,
    TimeProvider time,
    VaultRecords records,
    VaultViewers viewers,
    VaultMessages messages)
{
    public async Task RunAsync(GuildSeat member, GuildVaultRequest request)
    {
        GuildConfig rules = config();
        Guid guildId = member.Guild.Id;
        ulong connectionId = member.Member.ConnectionId;
        GuildRank rank = member.Record.Rank;
        GuildVaultRecord vault = await records.LoadAsync(guildId).ConfigureAwait(false);
        GuildVaultProgress progress = GuildVaultRules.Progress(rules, vault.Donated, vault.Level);
        DateTimeOffset now = time.GetUtcNow();
        long dayStart = new DateTimeOffset(now.UtcDateTime.Date, TimeSpan.Zero).ToUnixTimeMilliseconds();
        bool unlimited = GuildPermissions.CanWithdrawWithoutLimits(rank);
        int withdrawn = unlimited
            ? 0
            : await records.CountWithdrawalsAsync(guildId, member.Member.CharacterId, dayStart).ConfigureAwait(false);
        VaultShown shown = new(vault.Slots, progress, vault.Donated, GuildVaultRules.WithdrawalsLeft(rules, rank, withdrawn));

        if (request.Action == GuildVaultAction.Withdraw &&
            GuildVaultRules.RefuseWithdrawal(rules, rank, member.Record.JoinedUnixSeconds, now.ToUnixTimeSeconds(), withdrawn) is { } why)
        {
            messages.SendStatus(connectionId, request.Action, why, shown);
            return;
        }

        if (request.Action == GuildVaultAction.Donate && progress.NextLevelGold == 0L)
        {
            messages.SendStatus(connectionId, request.Action, GuildVaultResult.MaxLevel, shown);
            return;
        }

        GuildVaultTicket ticket = TicketFor(member, request, vault, progress);
        await world.PrepareAsync(ticket).ConfigureAwait(false);
        if (ticket.Result != GuildVaultResult.Ok)
        {
            bool atChest = ticket.Result is not (GuildVaultResult.OutOfReach or GuildVaultResult.Unavailable);
            messages.SendStatus(connectionId, request.Action, ticket.Result, atChest ? shown : shown with { Slots = null });
            return;
        }

        if (request.Action == GuildVaultAction.Open)
        {
            viewers.Add(connectionId);
            messages.SendStatus(connectionId, request.Action, GuildVaultResult.Ok, shown);
            messages.SendLog(connectionId, await records.TryLoadLogAsync(guildId).ConfigureAwait(false));
            return;
        }

        long donated = vault.Donated + (request.Action == GuildVaultAction.Donate ? ticket.Gold : 0L);
        GuildVaultProgress after = GuildVaultRules.Progress(rules, donated, progress.Level);
        bool committed = false;
        try
        {
            HeldStep step = ticket.Held!;
            await step.PriorWrites.ConfigureAwait(false);
            GuildVaultCommit commit = new(
                Guid.NewGuid(), guildId, step.Record, ticket.Changed, after.Level, donated, LineFor(member, request.Action, ticket, now), dayStart);
            committed = await records.CommitAsync(commit).ConfigureAwait(false);
        }
        finally
        {
            await world.CompleteAsync(ticket, committed).ConfigureAwait(false);
        }

        if (!committed)
        {
            messages.SendStatus(connectionId, request.Action, GuildVaultResult.StorageFailed, shown);
            return;
        }

        if (request.Action == GuildVaultAction.Withdraw && !unlimited)
        {
            withdrawn++;
        }

        VaultShown changed = new(null, after, donated, GuildVaultRules.WithdrawalsLeft(rules, rank, withdrawn));
        await viewers.PublishAsync(member, request.Action, changed, rules, dayStart).ConfigureAwait(false);
    }

    private static GuildVaultTicket TicketFor(GuildSeat member, GuildVaultRequest request, GuildVaultRecord vault, GuildVaultProgress progress)
    {
        ItemSlot[] slots = new ItemSlot[SocialLimits.MaxGuildVaultSlots];
        foreach (GuildVaultSlotRecord slot in vault.Slots)
        {
            if (slot.Slot < slots.Length)
            {
                slots[slot.Slot] = slot.Item;
            }
        }

        return new GuildVaultTicket
        {
            ConnectionId = member.Member.ConnectionId,
            CharacterId = member.Member.CharacterId,
            Action = request.Action,
            VaultSlot = request.VaultSlot == byte.MaxValue ? -1 : request.VaultSlot,
            BagSlot = request.BagSlot == ushort.MaxValue ? -1 : request.BagSlot,
            Quantity = request.Quantity,
            ExpectedItemId = request.ExpectedItemId,
            Gold = request.Gold,
            Capacity = progress.Slots,
            Vault = slots,
        };
    }

    private static GuildVaultLogEntry LineFor(GuildSeat member, GuildVaultAction action, GuildVaultTicket ticket, DateTimeOffset now) => new(
        member.Member.CharacterId,
        member.Member.Name,
        action switch
        {
            GuildVaultAction.Deposit => GuildVaultLogKind.Deposit,
            GuildVaultAction.Withdraw => GuildVaultLogKind.Withdraw,
            GuildVaultAction.Donate or GuildVaultAction.Open or _ => GuildVaultLogKind.Donate,
        },
        action == GuildVaultAction.Donate ? (ushort)0 : (ushort)Moved(ticket).ItemId,
        action == GuildVaultAction.Donate ? ticket.Gold : Moved(ticket).Quantity,
        now.ToUnixTimeMilliseconds());

    // What left the bag for the vault, or comes to it from there; nothing for a donation.
    private static ItemSlot Moved(GuildVaultTicket ticket) =>
        ticket.Held!.Handover is { Leaving: [LeavingUnits left] } ? left.Stack
        : ticket.Held.Handover.Coming is [ItemSlot came] ? came
        : ItemSlot.Empty;
}
