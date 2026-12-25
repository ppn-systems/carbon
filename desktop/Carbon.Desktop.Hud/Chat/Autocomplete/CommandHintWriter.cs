// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Text;
using Carbon.Contracts.Social.Commands;
using Carbon.Desktop.Abstractions.Localization;

namespace Carbon.Desktop.Hud.Chat.Autocomplete;

/// <summary>Writes forms for the player, with the names of the kinds in their language (ADR-132).</summary>
internal static class CommandHintWriter
{
    // The arguments that have a name of their own in the locales; any other is called by its kind.
    private static readonly FrozenDictionary<string, string> s_nameKeys = new Dictionary<string, string>
    {
        ["page"] = "cmd.arg.page",
        ["seconds"] = "cmd.arg.seconds",
        ["count"] = "cmd.arg.count",
        ["amount"] = "cmd.arg.amount",
        ["level"] = "cmd.arg.level",
        ["rank"] = "cmd.arg.rank",
        ["time"] = "cmd.arg.time",
        ["ticks"] = "cmd.arg.ticks",
        ["message"] = "cmd.arg.message",
        ["reason"] = "cmd.arg.reason",
        ["tag"] = "cmd.arg.tag",
        ["name"] = "cmd.arg.name",
        ["guild"] = "cmd.arg.guild",
        ["phase"] = "cmd.arg.phase",
        ["roleId"] = "cmd.arg.role_id",
    }.ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>Gets the argument tail of every form, as a row of the verb list shows it.</summary>
    public static string Arguments(CommandShape shape)
    {
        StringBuilder text = new();
        for (int f = 0; f < shape.Forms.Count; f++)
        {
            IReadOnlyList<CommandArgument> arguments = shape.Forms[f].Arguments;
            for (int a = 0; a < arguments.Count; a++)
            {
                _ = text.Append(a > 0 ? " " : f > 0 && text.Length > 0 ? " | " : string.Empty).Append(Argument(arguments[a]));
            }
        }

        return text.ToString();
    }

    /// <summary>Appends one form, the argument at <paramref name="current"/> accented.</summary>
    public static void Append(List<CommandHintPart> output, string verb, CommandForm form, int current)
    {
        StringBuilder plain = new("/");
        _ = plain.Append(verb);
        bool startsRow = true;
        for (int a = 0; a < form.Arguments.Count; a++)
        {
            _ = plain.Append(' ');
            if (a != current)
            {
                _ = plain.Append(Argument(form.Arguments[a]));
                continue;
            }

            output.Add(new CommandHintPart(plain.ToString(), IsAccent: false, startsRow));
            output.Add(new CommandHintPart(Argument(form.Arguments[a]), IsAccent: true));
            _ = plain.Clear();
            startsRow = false;
        }

        if (plain.Length > 0)
        {
            output.Add(new CommandHintPart(plain.ToString(), IsAccent: false, startsRow));
        }
    }

    private static string Argument(CommandArgument argument) => CommandUsageText.Argument(argument, NameOf);

    // x and y say more than "coordinate"; a number or a text is better called by what it is for.
    private static string NameOf(CommandArgument argument)
    {
        if (argument.Kind == CommandArgumentKind.Coordinate)
        {
            return argument.Name;
        }

        bool isNamed = argument.Kind is CommandArgumentKind.None or CommandArgumentKind.Number or CommandArgumentKind.Text;
        if (isNamed && s_nameKeys.TryGetValue(argument.Name, out string? key))
        {
            return GameText.Get(key);
        }

        return argument.Kind == CommandArgumentKind.None ? argument.Name : OfKind(argument.Kind);
    }

    private static string OfKind(CommandArgumentKind kind) => GameText.Get("cmd.kind." + GameText.ToSnakeCase(kind.ToString()));
}
