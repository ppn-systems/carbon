// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using Carbon.Configuration.Modding;
using Carbon.Configuration.Modding.Scripting;
using Carbon.Configuration.Modding.Scripting.Model;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Scenes;

namespace Carbon.Desktop.Menu;

/// <summary>
/// Finds why the local server did not start. It refuses bad mods and only stops, so the reason is looked for here, by
/// loading the mods the way the server does.
/// </summary>
internal static class LocalStartFailure
{
    /// <summary>The words for a start that failed with no reason of its own, with the mods in <paramref name="modsDirectory"/>.</summary>
    public static string Describe(string? modsDirectory)
    {
        List<ModLeftOut> leftOut = [];
        IReadOnlyList<ModPack> packs = ModDiscovery.DiscoverAvailable(modsDirectory, leftOut);
        if (leftOut.Count > 0)
        {
            return ModsScene.Describe(leftOut);
        }

        return DescribeSharedCommand(packs) ?? GameText.Get("singleplayer.error.start_failed");
    }

    // Whether the scripts are refused is the engine's rule; only the names of the two mods are looked for here.
    private static string? DescribeSharedCommand(IReadOnlyList<ModPack> packs)
    {
        try
        {
            _ = ScriptRuntime.LoadFromMods(packs);
            return null;
        }
        catch (InvalidDataException)
        {
            Dictionary<string, string> owners = new(StringComparer.OrdinalIgnoreCase);
            foreach (ModPack pack in packs)
            {
                foreach (ScriptCommandDefinition command in CommandsOf(pack))
                {
                    if (!owners.TryAdd(command.Command, command.ModId))
                    {
                        return GameText.Format(
                            "singleplayer.error.shared_command",
                            new TextArg("first", owners[command.Command]),
                            new TextArg("second", command.ModId),
                            new TextArg("command", command.Command));
                    }
                }
            }

            return null;
        }
    }

    // A pack whose own scripts are refused owns nothing; the refusal then has another reason.
    private static IReadOnlyList<ScriptCommandDefinition> CommandsOf(ModPack pack)
    {
        try
        {
            return ScriptRuntime.LoadFromMods([pack]).RegisteredCommands;
        }
        catch (InvalidDataException)
        {
            return [];
        }
    }
}
