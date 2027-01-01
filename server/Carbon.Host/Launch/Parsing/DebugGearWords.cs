// Copyright (c) 2026 PPN Systems. All rights reserved.

#if DEBUG
using System;
using System.Collections.Generic;
using System.Globalization;
using Carbon.Abstractions.Configuration;
using Carbon.Runtime.Launch;

namespace Carbon.Host.Launch.Parsing;

/// <summary>The three small languages of the Debug variables that dress a new character.</summary>
internal static class DebugGearWords
{
    /// <summary><c>level</c> or <c>level:lines</c>: a forge level from 0 to 10 and 0 to 4 enchant lines.</summary>
    public static (byte Level, byte Lines) ArmorFx(VariableReader variables, string name)
    {
        if (variables.Text(name) is not { } raw)
        {
            return default;
        }

        string[] parts = raw.Split(':', StringSplitOptions.TrimEntries);
        byte lines = 0;
        return parts.Length <= 2 && Whole(parts[0], 0, 10, out int level) && (parts.Length == 1 || Small(parts[1], 4, out lines))
            ? ((byte)level, lines)
            : throw VariableReader.Refusal(name, "'level:lines', a level from 0 to 10 and 0 to 4 lines", raw);
    }

    /// <summary>
    /// A switch (<c>1</c> wears the kits' gear to 40 %) or the durability percents (1 to 100) of the items in slot order
    /// (ADR-035).
    /// </summary>
    public static (bool Worn, int[] Percents) WornGear(VariableReader variables, string name)
    {
        if (variables.Text(name) is not { } raw)
        {
            return (false, []);
        }

        if (raw is "1" or "0" || bool.TryParse(raw, out _))
        {
            return (variables.Switch(name) ?? false, []);
        }

        string[] parts = raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        int[] percents = new int[parts.Length];
        for (int i = 0; i < parts.Length; i++)
        {
            if (!Whole(parts[i], 1, 100, out percents[i]))
            {
                throw Refused();
            }
        }

        return percents.Length > 0 ? (false, percents) : throw Refused();

        RefusedSettingException Refused() =>
            VariableReader.Refusal(name, "1, 0, true, false or a list of percents from 1 to 100", raw);
    }

    /// <summary><c>id[xQty][+Level]</c> entries separated by commas (e.g. <c>3+10,4x40</c>).</summary>
    public static List<DebugStarterItem> StarterItems(VariableReader variables, string name)
    {
        List<DebugStarterItem> items = [];
        foreach (string part in (variables.Text(name) ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string rest = part;
            int level = 0;
            int quantity = 1;
            int plus = rest.IndexOf('+', StringComparison.Ordinal);
            bool right = plus < 0 || Whole(rest[(plus + 1)..], 0, 10, out level);
            rest = plus < 0 ? rest : rest[..plus];
            int times = rest.IndexOf('x', StringComparison.Ordinal);
            right &= times < 0 || Whole(rest[(times + 1)..], 1, int.MaxValue, out quantity);
            rest = times < 0 ? rest : rest[..times];
            if (!right || !uint.TryParse(rest, NumberStyles.Integer, CultureInfo.InvariantCulture, out uint id) || id == 0)
            {
                throw VariableReader.Refusal(name, "a list of 'id[xQty][+Level]' with a level from 0 to 10", part);
            }

            items.Add(new DebugStarterItem(id, quantity, (byte)level));
        }

        return items;
    }

    private static bool Whole(string raw, int min, int max, out int value) =>
        int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out value) && value >= min && value <= max;

    private static bool Small(string raw, byte max, out byte value) =>
        byte.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out value) && value <= max;
}
#endif
