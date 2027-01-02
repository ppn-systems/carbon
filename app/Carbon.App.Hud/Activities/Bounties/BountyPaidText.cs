// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.Localization.Text;

namespace Carbon.App.Hud.Activities.Bounties;

/// <summary>
/// The line of a claimed contract (ADR-224): everything it paid, in one sentence. The notice gives gold, diamonds, tickets
/// and the training, which is the minutes taken off it or <c>done</c>; what is zero is not told.
/// </summary>
internal static class BountyPaidText
{
    private const string Done = "done";
    private const int Kinds = 4;

    public static string Of(ReadOnlySpan<string> args)
    {
        // A slot an older or shorter notice does not give reads as nothing paid.
        Span<long> amounts = stackalloc long[Kinds];
        for (int i = 0; i < Math.Min(args.Length, Kinds); i++)
        {
            _ = long.TryParse(args[i], NumberStyles.None, NumberFormatInfo.InvariantInfo, out amounts[i]);
        }

        bool trained = args.Length >= Kinds && args[Kinds - 1] == Done;
        string?[] parts =
        [
            amounts[0] > 0 ? GameText.Format("bounty.paid.gold", TextArg.Digits("amount", args[0])) : null,
            amounts[1] > 0 ? GameText.Plural("bounty.paid.diamonds", amounts[1], TextArg.Digits("amount", args[1])) : null,
            amounts[2] > 0 ? GameText.Plural("bounty.paid.tickets", amounts[2], TextArg.Digits("amount", args[2])) : null,
            trained ? GameText.Get("bounty.paid.trained")
                : amounts[3] > 0 ? GameText.Plural("bounty.paid.minutes", amounts[3], TextArg.Digits("amount", args[3])) : null,
        ];

        // Joined from the end, so that only the last two are joined with "and".
        string? list = null;
        int left = 0;
        foreach (string? part in parts)
        {
            left += part is null ? 0 : 1;
        }

        foreach (string? part in parts)
        {
            if (part is null)
            {
                continue;
            }

            left--;
            list = list is null
                ? part
                : GameText.Format(left == 0 ? "bounty.paid.last" : "bounty.paid.next", new TextArg("list", list), new TextArg("item", part));
        }

        return GameText.Format("chat.notice.bounty_claimed", new TextArg("paid", list ?? string.Empty));
    }
}
