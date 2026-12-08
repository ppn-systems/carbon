// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;

namespace Carbon.Infrastructure.Configuration;

/// <summary>
/// Parses command-line host launch arguments (<c>--singleplayer</c>, <c>--parent-pid</c>, <c>--allow-cheats</c>,
/// <c>--mods-dir</c>) onto a <see cref="HostRuntimeOptions"/> instance (ADR-064, ADR-069).
/// </summary>
internal static class HostCommandLineParser
{
    public static void Apply(HostRuntimeOptions target, string[] args)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(args);

        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i];
            if (string.Equals(arg, "--singleplayer", StringComparison.Ordinal))
            {
                target.Singleplayer = true;
            }
            else if (string.Equals(arg, "--allow-cheats", StringComparison.Ordinal))
            {
                target.SingleplayerAllowCheats = true;
            }
            else if (TryReadOptionValue(args, ref i, "--parent-pid", out string pidRaw) &&
                     int.TryParse(pidRaw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int pid) &&
                     pid > 0)
            {
                target.ParentPid = pid;
            }
            else if (TryReadOptionValue(args, ref i, "--mods-dir", out string modsRaw))
            {
                string trimmed = modsRaw.Trim();
                if (trimmed.Length > 0)
                {
                    target.ModsDirectory = trimmed;
                }
            }
        }
    }

    private static bool TryReadOptionValue(string[] args, ref int index, string flag, out string value)
    {
        string arg = args[index];
        if (string.Equals(arg, flag, StringComparison.Ordinal))
        {
            if (index + 1 < args.Length)
            {
                value = args[++index];
                return true;
            }

            value = string.Empty;
            return false;
        }

        if (arg.Length > flag.Length + 1 &&
            arg.StartsWith(flag, StringComparison.Ordinal) &&
            arg[flag.Length] == '=')
        {
            value = arg[(flag.Length + 1)..];
            return true;
        }

        value = string.Empty;
        return false;
    }
}
