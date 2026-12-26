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
        return config.Postage + (config.PostagePerItem * items) + (gold * config.GoldPercent / 100L);
    }
}
