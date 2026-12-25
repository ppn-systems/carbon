// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.IO;
using Carbon.Configuration.Modding;
using Carbon.Configuration.Modding.Scripting;
using Carbon.Desktop.Abstractions.Localization;

namespace Carbon.Desktop.Menu.Launching;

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
            return LeftOutWording.Describe(leftOut);
        }

        return DescribeSharedCommand(packs) ?? GameText.Get("singleplayer.error.start_failed");
    }

    // The engine refuses the scripts and says who shares what; only the words are the menu's.
    private static string? DescribeSharedCommand(IReadOnlyList<ModPack> packs)
    {
        try
        {
            _ = ScriptRuntime.LoadFromMods(packs);
            return null;
        }
        catch (InvalidDataException ex)
        {
            return SharedScriptCommand.In(ex) is { } shared
                ? GameText.Format(
                    "singleplayer.error.shared_command",
                    new TextArg("first", shared.FirstModId),
                    new TextArg("second", shared.SecondModId),
                    new TextArg("command", shared.Command))
                : null;
        }
    }
}
