// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Social;
using Carbon.Abstractions.Social.Parties;
using Carbon.Contracts.Social.GuildVault.C2S;
using Carbon.Economy.Vault;
using Carbon.Items.Containers;

namespace Carbon.Host.Tests;

/// <summary>A verb about friends, as a table of cases names it.</summary>
public enum FriendVerb
{
    Request,
    Remove,
}

/// <summary>A verb about a guild, as a table of cases names it.</summary>
public enum GuildVerb
{
    Create,
    Invite,
    Leave,
    Kick,
    Promote,
    Demote,
    TransferLeader,
    Disband,
    SetNotice,
    Apply,
    CancelApplication,
    AcceptApplication,
    DeclineApplication,
}

/// <summary>A verb about a party, as a table of cases names it.</summary>
public enum PartyVerb
{
    Invite,
    Leave,
    Kick,
    Promote,
    Disband,
}

/// <summary>Runs the verb a case names; a text the verb does not need is left out.</summary>
internal static class SocialVerbs
{
    public static ValueTask FriendAsync(this ISocialService social, ulong connectionId, FriendVerb verb, string target) => verb switch
    {
        FriendVerb.Request => social.Friends.RequestAsync(connectionId, target),
        FriendVerb.Remove => social.Friends.RemoveAsync(connectionId, target),
        _ => throw new ArgumentOutOfRangeException(nameof(verb)),
    };

    public static ValueTask GuildAsync(
        this ISocialService social, ulong connectionId, GuildVerb verb, string? target = null, string? guildName = null,
        string? guildTag = null, string? notice = null) => verb switch
        {
            GuildVerb.Create => social.Guilds.FoundAsync(connectionId, guildName ?? string.Empty, guildTag ?? string.Empty),
            GuildVerb.Invite => social.Guilds.InviteAsync(connectionId, target ?? string.Empty),
            GuildVerb.SetNotice => social.Guilds.SetNoticeAsync(connectionId, notice ?? string.Empty),
            GuildVerb.Leave => social.Membership.LeaveAsync(connectionId),
            GuildVerb.Kick => social.Membership.KickAsync(connectionId, target ?? string.Empty),
            GuildVerb.Promote => social.Membership.PromoteAsync(connectionId, target ?? string.Empty),
            GuildVerb.Demote => social.Membership.DemoteAsync(connectionId, target ?? string.Empty),
            GuildVerb.TransferLeader => social.Membership.HandOverLeadAsync(connectionId, target ?? string.Empty),
            GuildVerb.Disband => social.Membership.DisbandAsync(connectionId),
            GuildVerb.Apply => social.Applications.ApplyAsync(connectionId, guildTag ?? string.Empty),
            GuildVerb.CancelApplication => social.Applications.CancelAsync(connectionId, guildTag ?? string.Empty),
            GuildVerb.AcceptApplication => social.Applications.AcceptAsync(connectionId, target ?? string.Empty),
            GuildVerb.DeclineApplication => social.Applications.DeclineAsync(connectionId, target ?? string.Empty),
            _ => throw new ArgumentOutOfRangeException(nameof(verb)),
        };

    /// <summary>A slot that names none is given as the wire gives it.</summary>
    public static ValueTask VaultAsync(
        this ISocialService social, ulong connectionId, GuildVaultAction action, byte vaultSlot = DepositInGuildVault.AnyVaultSlot,
        ushort bagSlot = WithdrawFromGuildVault.AnyBagSlot, ushort quantity = 0, ushort item = 0, long gold = 0L)
    {
        int vault = vaultSlot == DepositInGuildVault.AnyVaultSlot ? StackTransfer.AnySlot : vaultSlot;
        int bag = bagSlot == WithdrawFromGuildVault.AnyBagSlot ? StackTransfer.AnySlot : bagSlot;
        return action switch
        {
            GuildVaultAction.Open => social.Vault.OpenAsync(connectionId),
            GuildVaultAction.Deposit => social.Vault.DepositAsync(connectionId, bag, vault, quantity, item),
            GuildVaultAction.Withdraw => social.Vault.WithdrawAsync(connectionId, vault, bag, quantity, item),
            GuildVaultAction.Donate => social.Vault.DonateAsync(connectionId, gold),
            _ => throw new ArgumentOutOfRangeException(nameof(action)),
        };
    }

    public static void Command(this IPartyService parties, ulong connectionId, PartyVerb verb, string? target = null)
    {
        switch (verb)
        {
            case PartyVerb.Invite:
                parties.Invite(connectionId, target ?? string.Empty);
                break;
            case PartyVerb.Leave:
                parties.Leave(connectionId);
                break;
            case PartyVerb.Kick:
                parties.Kick(connectionId, target ?? string.Empty);
                break;
            case PartyVerb.Promote:
                parties.Promote(connectionId, target ?? string.Empty);
                break;
            case PartyVerb.Disband:
                parties.Disband(connectionId);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(verb));
        }
    }
}
