// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Configuration.Modding;
using Carbon.Desktop.Abstractions.Localization;

namespace Carbon.Desktop.Menu;

/// <summary>The words for the mods that were left out, in the player's language.</summary>
internal static class LeftOutWording
{
    /// <summary>Names the first pack of <paramref name="leftOut"/> and why, and how many more there are.</summary>
    public static string Describe(IReadOnlyList<ModLeftOut> leftOut)
    {
        string key = leftOut[0].Reason switch
        {
            ModLeftOutReason.NoManifest => "settings.mods_left_out_manifest",
            ModLeftOutReason.DuplicateId => "settings.mods_left_out_duplicate",
            ModLeftOutReason.MissingDependency => "settings.mods_left_out_dependency",
            ModLeftOutReason.DependencyCycle => "settings.mods_left_out_cycle",
            ModLeftOutReason.UnreadableSettings => "settings.mods_left_out_settings",
            ModLeftOutReason.Broken or _ => "settings.mods_left_out_broken",
        };
        string line = GameText.Format(key, new TextArg("pack", leftOut[0].Pack), new TextArg("detail", leftOut[0].Detail));
        if (leftOut.Count > 1)
        {
            line = GameText.Format("settings.mods_left_out_more", new TextArg("line", line), new TextArg("count", leftOut.Count - 1));
        }

        return line;
    }
}
