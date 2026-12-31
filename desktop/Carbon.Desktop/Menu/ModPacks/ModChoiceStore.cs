// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using Carbon.Configuration.Modding;
using Carbon.Configuration.Modding.Assets;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.Connection;
using Carbon.Desktop.Hud.Settings.Mods;
using Carbon.Desktop.VectorArt;

namespace Carbon.Desktop.Menu.ModPacks;

/// <summary>
/// Reads the packs of the folder and the server into a <see cref="ModChoice"/> and writes the choice back (ADR-071).
/// </summary>
/// <param name="options">Names the mods folder.</param>
/// <param name="connection">Tells whether a server is joined.</param>
/// <param name="server">Tells the server's packs.</param>
/// <param name="reload">Loads again what a written choice dresses.</param>
internal sealed class ModChoiceStore(PathOptions options, IConnectionStatus connection, IServerModAssetSource server, Action reload)
{
    /// <summary>Reads the packs with the choice saved.</summary>
    public void Load(ModChoice choice) => choice.Load(this.Scan());

    /// <summary>Reads the packs again, keeping the choice made.</summary>
    public void Refresh(ModChoice choice) => choice.Refresh(this.Scan());

    /// <summary>
    /// Saves a changed choice and reloads what it dresses. A choice that cannot be written is logged, the packs are read
    /// again as really saved, and the result is <see langword="false"/>.
    /// </summary>
    public bool TrySave(ModChoice choice)
    {
        if (!choice.IsDirty)
        {
            return true;
        }

        if (options.ResolveEffectiveModsDirectory() is { Length: > 0 } modsDir)
        {
            try
            {
                ModToggleStore.Save(modsDir, choice.ToggleDocument());
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine($"[Mods] Could not write the pack choices: {ex.Message}");
                this.Load(choice);
                return false;
            }
        }

        choice.MarkSaved();
        reload();
        return true;
    }

    /// <summary>Reads the packs of <paramref name="modsDirectory"/>, those this client cannot use left out.</summary>
    internal static ModPackScan Scan(string? modsDirectory, IReadOnlyList<ServerModSummary> serverMods, bool isConnected)
    {
        List<ModLeftOut> leftOut = [];
        DiscoveredModEntry[] packs = ModDiscovery.DiscoverAll(modsDirectory, leftOut: leftOut, check: ClientModPacks.Check);
        return new ModPackScan(packs, leftOut, serverMods, isConnected);
    }

    private ModPackScan Scan() =>
        Scan(options.ResolveEffectiveModsDirectory(), server.ServerModAssets?.ServerMods ?? [], connection.IsConnected);
}
