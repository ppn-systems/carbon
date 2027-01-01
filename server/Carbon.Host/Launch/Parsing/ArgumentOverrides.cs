// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Runtime.Launch;
using System;
using System.Globalization;

namespace Carbon.Host.Launch.Parsing;

/// <summary>
/// The third source of a launch: the arguments of <c>Carbon.Host</c> (ADR-064, ADR-069), over the variables. An argument is
/// known or refused: an unknown one, one without its value and one with a wrong value stop the start.
/// </summary>
internal static class ArgumentOverrides
{
    private const string Known = "--singleplayer, --allow-cheats, --verify-boot, --parent-pid <pid> and --mods-dir <folder>";

    public static LaunchDraft Apply(LaunchDraft draft, string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);
        for (int i = 0; i < args.Length; i++)
        {
            int equals = args[i].IndexOf('=', StringComparison.Ordinal);
            string name = equals < 0 ? args[i] : args[i][..equals];
            string? inline = equals < 0 ? null : args[i][(equals + 1)..];
            draft = name switch
            {
                "--singleplayer" => Flag(args[i], inline, draft with { AsksLocalWorld = true }),
                "--allow-cheats" => Flag(args[i], inline, draft with { LocalWorld = draft.LocalWorld with { AllowCheats = true } }),
                "--verify-boot" => Flag(args[i], inline, draft with { Launch = draft.Launch with { VerifyBoot = true } }),
                "--parent-pid" => ParentPid(draft, Value(args, ref i, name, inline)),
                "--mods-dir" => ModsDirectory(draft, Value(args, ref i, name, inline)),

                // Only the name: what follows '=' of a mistyped argument may be anything.
                _ => throw new RefusedSettingException($"Unknown argument '{name}'. The server takes {Known}."),
            };
        }

        return draft;
    }

    private static LaunchDraft Flag(string arg, string? inline, LaunchDraft set) =>
        inline is null ? set : throw new RefusedSettingException($"An argument without a value was given one: '{arg}'.");

    private static string Value(string[] args, ref int index, string name, string? inline)
    {
        string? value = inline ?? (index + 1 < args.Length && !args[index + 1].StartsWith("--", StringComparison.Ordinal) ? args[++index] : null);
        return string.IsNullOrWhiteSpace(value)
            ? throw new RefusedSettingException($"{name} needs a value.")
            : value.Trim();
    }

    private static LaunchDraft ParentPid(LaunchDraft draft, string raw) =>
        int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int pid) && pid > 0
            ? draft with { Launch = draft.Launch with { ParentPid = pid } }
            : throw VariableReader.Refusal("--parent-pid", "a process id", raw);

    private static LaunchDraft ModsDirectory(LaunchDraft draft, string folder) =>
        draft with { Launch = draft.Launch with { Content = draft.Launch.Content with { ModsDirectory = folder } } };
}
