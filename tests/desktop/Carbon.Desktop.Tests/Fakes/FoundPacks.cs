// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Carbon.Configuration.Modding;
using Carbon.Configuration.Modding.Assets;
using Carbon.Desktop.Hud.Settings.Mods;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>Packs as discovery would list them, for a <see cref="ModChoice"/> without a folder.</summary>
internal static class FoundPacks
{
    public static DiscoveredModEntry Pack(
        string id,
        bool enabled = true,
        string? name = null,
        string description = "",
        string api = ModManifest.CurrentCarbonApiVersion,
        params string[] needs)
    {
        string dependencies = string.Join(',', needs.Select(need => $"\"{need}\""));
        ModManifest manifest = ModManifest.LoadFromJson(
            $$"""{"id":"{{id}}","name":"{{name ?? id}}","version":"1.0.0","description":"{{description}}","carbonApiVersion":"{{api}}","dependencies":[{{dependencies}}]}""");
        return new DiscoveredModEntry(manifest, enabled, HasConfig: false, HasAssets: true, HasScripts: false, IsArchive: false, RootDirectory: id);
    }

    /// <summary>Loads <paramref name="packs"/>, the chosen ones base first as discovery lists them.</summary>
    public static void Take(this ModChoice choice, ServerModSummary[] serverMods, bool isConnected, params DiscoveredModEntry[] packs) =>
        choice.Load(new ModPackScan(packs, Array.Empty<Carbon.Configuration.Modding.ModLeftOut>(), serverMods, isConnected));
}
