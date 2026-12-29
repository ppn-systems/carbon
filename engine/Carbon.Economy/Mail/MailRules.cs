// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Economy.Config;

namespace Carbon.Economy.Mail;

/// <summary>Pure mail arithmetic (ADR-110 D3). Gold is bounded by the config, so nothing overflows.</summary>
public static class MailRules
{
    private const long DayMs = 86_400_000L;

    /// <summary>Gets how long a letter waits to be collected.</summary>
    public static long KeepMs(MailConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        return config.KeepDays * DayMs;
    }

    /// <summary>Gets when a letter written at <paramref name="nowUnixMs"/> runs out.</summary>
    public static long ExpiresAt(MailConfig config, long nowUnixMs) => nowUnixMs + KeepMs(config);

    /// <summary>Gets the postage of a letter with <paramref name="items"/> stacks and <paramref name="gold"/> attached, rounded down.</summary>
    public static long Postage(MailConfig config, int items, long gold)
    {
        ArgumentNullException.ThrowIfNull(config);
        return Postage(config.Postage, config.PostagePerItem, config.GoldPercent, items, gold);
    }

    /// <summary>Gets the postage from the terms alone, which is how a client holds them.</summary>
    /// <param name="flat">What every letter costs.</param>
    /// <param name="perItem">What each stack adds.</param>
    /// <param name="goldPercent">The share of the attached gold, in percent, that is added, rounded down.</param>
    /// <param name="items">Attached stacks.</param>
    /// <param name="gold">Attached gold.</param>
    public static long Postage(long flat, long perItem, int goldPercent, int items, long gold) =>
        flat + (perItem * items) + (gold * goldPercent / 100L);
}
