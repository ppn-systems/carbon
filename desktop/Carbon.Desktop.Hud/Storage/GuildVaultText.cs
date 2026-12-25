// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using Carbon.Contracts.Social;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Ui.Controls;
using Carbon.Items.Catalog;

namespace Carbon.Desktop.Hud.Storage;

/// <summary>The words of the guild vault window (ADR-085).</summary>
public static class GuildVaultText
{
    /// <summary>Gets the amounts of the donate buttons; the third is what the next level still needs.</summary>
    /// <param name="vault">The vault shown.</param>
    /// <param name="button">Button index.</param>
    /// <returns>Gold, or 0 when the button is off.</returns>
    public static long DonateAmount(GuildVaultContents vault, int button)
    {
        ArgumentNullException.ThrowIfNull(vault);
        if (vault.NextLevelGold == 0L)
        {
            return 0L;
        }

        return button switch
        {
            0 => 100L,
            1 => 1000L,
            _ => Math.Max(0L, vault.NextLevelGold - vault.Donated),
        };
    }

    /// <summary>Gets a donate button's label.</summary>
    public static string DonateLabel(GuildVaultContents vault, int button, bool confirming)
    {
        long amount = DonateAmount(vault, button);
        return GameText.Format(
            confirming ? "guild_vault.donate_confirm" : button == 2 ? "guild_vault.donate_rest" : "guild_vault.donate",
            new TextArg("gold", Number(amount)));
    }

    /// <summary>Gets the line under the title: progress to the next level.</summary>
    public static string Progress(GuildVaultContents vault)
    {
        ArgumentNullException.ThrowIfNull(vault);
        return vault.NextLevelGold == 0L
            ? GameText.Format("guild_vault.progress_max", new TextArg("gold", Number(vault.Donated)))
            : GameText.Format("guild_vault.progress", new TextArg("gold", Number(vault.Donated)), new TextArg("next", Number(vault.NextLevelGold)));
    }

    /// <summary>Gets how many withdrawals are left today.</summary>
    public static string Withdrawals(int left) => left == byte.MaxValue
        ? GameText.Get("guild_vault.withdrawals_unlimited")
        : GameText.Format("guild_vault.withdrawals_left", new TextArg("count", left.ToString(CultureInfo.InvariantCulture)));

    /// <summary>Gets one log line.</summary>
    /// <param name="line">The line.</param>
    /// <param name="itemName">Display name of the item moved.</param>
    public static string LogLine(in GuildVaultLine line, string itemName)
    {
        string time = DateTimeOffset.FromUnixTimeSeconds(line.UnixSeconds).ToLocalTime().ToString(GameText.Get("guild_vault.time_format"), CultureInfo.InvariantCulture);
        string key = line.Kind switch
        {
            GuildVaultLogKind.Deposit => "guild_vault.log.deposit",
            GuildVaultLogKind.Withdraw => "guild_vault.log.withdraw",
            GuildVaultLogKind.Donate or _ => "guild_vault.log.donate",
        };
        return GameText.Format(
            key, new TextArg("time", time), new TextArg("name", line.Name), new TextArg("item", itemName), new TextArg("amount", Number(line.Amount)));
    }

    /// <summary>Gets why the server refused.</summary>
    public static string Refusal(GuildVaultResult result) => GameText.Get(result switch
    {
        GuildVaultResult.NotInGuild => "guild_vault.error.not_in_guild",
        GuildVaultResult.OutOfReach => "guild_vault.error.out_of_reach",
        GuildVaultResult.Unavailable => "guild_vault.error.unavailable",
        GuildVaultResult.SlotChanged => "guild_vault.error.slot_changed",
        GuildVaultResult.VaultFull => "guild_vault.error.vault_full",
        GuildVaultResult.BagFull => "guild_vault.error.bag_full",
        GuildVaultResult.JoinedTooRecently => "guild_vault.error.joined_too_recently",
        GuildVaultResult.DailyLimit => "guild_vault.error.daily_limit",
        GuildVaultResult.NotEnoughGold => "guild_vault.error.not_enough_gold",
        GuildVaultResult.MaxLevel => "guild_vault.error.max_level",
        GuildVaultResult.StorageFailed => "guild_vault.error.storage_failed",
        GuildVaultResult.Invalid or GuildVaultResult.Ok or _ => "guild_vault.error.invalid",
    });

    /// <summary>Gets the level that opens room <paramref name="slot"/>: each level opens one more row (ADR-085 D1).</summary>
    public static int OpeningLevel(GuildVaultContents vault, int slot)
    {
        ArgumentNullException.ThrowIfNull(vault);
        return vault.Level + ((slot - vault.SlotCount) / PlayerInventoryLayout.HotbarCount) + 1;
    }

    private static string Number(long value)
    {
        Span<char> buffer = stackalloc char[32];
        return new string(MoneyText.Format(value, buffer));
    }
}
