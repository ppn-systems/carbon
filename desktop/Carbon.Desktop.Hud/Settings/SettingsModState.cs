// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Configuration.Modding;
using Carbon.Configuration.Modding.Assets;

namespace Carbon.Desktop.Hud.Settings;

/// <summary>
/// UI view-model holding active server-synced mods and reorderable/toggleable local mods for
/// <see cref="SettingsModsPage"/> (ADR-071). Enabled local items are ordered top-to-bottom from highest override
/// priority to lowest (reversed relative to engine load order), matching Minecraft resource packs.
/// </summary>
public sealed class SettingsModState
{
    /// <summary>Gets active server mods advertised for the current session in server load order.</summary>
    public IReadOnlyList<ServerModSummary> ServerMods { get; private set; } = [];

    /// <summary>Gets whether the client is currently connected to a server or local host.</summary>
    public bool IsConnectedToServer { get; private set; }

    /// <summary>Gets the resolved local <c>mods/</c> directory path, when present or configured.</summary>
    public string? ModsDirectory { get; private set; }

    /// <summary>Gets discovered local mods (enabled packs highest-priority-first, followed by disabled packs).</summary>
    public List<LocalModListItem> LocalMods { get; } = [];

    /// <summary>Gets whether local toggle/order edits are awaiting save &amp; reload.</summary>
    public bool IsDirty { get; private set; }

    /// <summary>Gets or sets the server list scroll offset.</summary>
    public int ServerScroll { get; set; }

    /// <summary>Gets or sets the local list scroll offset.</summary>
    public int LocalScroll { get; set; }

    /// <summary>Loads current server mods and discovers local packs under <paramref name="modsDirectory"/>.</summary>
    public void Load(string? modsDirectory, IReadOnlyList<ServerModSummary>? serverMods, bool isConnected)
    {
        this.ModsDirectory = modsDirectory;
        this.ServerMods = serverMods ?? [];
        this.IsConnectedToServer = isConnected;
        this.LocalMods.Clear();
        this.IsDirty = false;
        this.ServerScroll = 0;
        this.LocalScroll = 0;

        DiscoveredModEntry[] discovered = ModDiscovery.DiscoverAll(modsDirectory);
        List<LocalModListItem> enabled = [];
        List<LocalModListItem> disabled = [];

        for (int i = 0; i < discovered.Length; i++)
        {
            DiscoveredModEntry d = discovered[i];
            LocalModListItem item = new(
                d.Manifest.Id,
                d.Manifest.Name,
                d.Manifest.Version,
                d.IsEnabled,
                d.Manifest.Enabled,
                d.HasAssets,
                d.HasConfig,
                d.HasScripts);
            if (item.IsEnabled)
            {
                enabled.Add(item);
            }
            else
            {
                disabled.Add(item);
            }
        }

        // Highest priority on top in UI: reverse engine load order for enabled packs.
        for (int i = enabled.Count - 1; i >= 0; i--)
        {
            this.LocalMods.Add(enabled[i]);
        }

        for (int i = 0; i < disabled.Count; i++)
        {
            this.LocalMods.Add(disabled[i]);
        }
    }

    /// <summary>Populates from explicit lists (unit tests).</summary>
    internal void SetForTesting(
        string? modsDirectory,
        IReadOnlyList<ServerModSummary> serverMods,
        IReadOnlyList<LocalModListItem> localMods,
        bool isConnected = false)
    {
        this.ModsDirectory = modsDirectory;
        this.ServerMods = serverMods;
        this.IsConnectedToServer = isConnected;
        this.LocalMods.Clear();
        this.LocalMods.AddRange(localMods);
        this.IsDirty = false;
        this.ServerScroll = 0;
        this.LocalScroll = 0;
    }

    /// <summary>Toggles enabled state for local item at <paramref name="index"/>, grouping enabled items above disabled.</summary>
    public bool ToggleLocal(int index)
    {
        if ((uint)index >= (uint)this.LocalMods.Count)
        {
            return false;
        }

        LocalModListItem item = this.LocalMods[index];
        item.IsEnabled = !item.IsEnabled;
        this.LocalMods.RemoveAt(index);

        int enabledEnd = 0;
        while (enabledEnd < this.LocalMods.Count && this.LocalMods[enabledEnd].IsEnabled)
        {
            enabledEnd++;
        }

        // Enabled items sit before disabled items; toggling preserves top-enabled priority order and groups disabled below.
        this.LocalMods.Insert(enabledEnd, item);
        this.IsDirty = true;
        return true;
    }

    /// <summary>Raises priority of the enabled mod at <paramref name="index"/> (moves up one slot).</summary>
    public bool MovePriorityUp(int index)
    {
        if (index <= 0 || index >= this.LocalMods.Count)
        {
            return false;
        }

        if (!this.LocalMods[index].IsEnabled || !this.LocalMods[index - 1].IsEnabled)
        {
            return false;
        }

        (this.LocalMods[index - 1], this.LocalMods[index]) = (this.LocalMods[index], this.LocalMods[index - 1]);
        this.IsDirty = true;
        return true;
    }

    /// <summary>Lowers priority of the enabled mod at <paramref name="index"/> (moves down one slot).</summary>
    public bool MovePriorityDown(int index)
    {
        if (index < 0 || index + 1 >= this.LocalMods.Count)
        {
            return false;
        }

        if (!this.LocalMods[index].IsEnabled || !this.LocalMods[index + 1].IsEnabled)
        {
            return false;
        }

        (this.LocalMods[index], this.LocalMods[index + 1]) = (this.LocalMods[index + 1], this.LocalMods[index]);
        this.IsDirty = true;
        return true;
    }

    /// <summary>Builds a normalized <see cref="ModToggleDocument"/> representing the edited UI state.</summary>
    public ModToggleDocument BuildToggleDocument()
    {
        ModToggleDocument doc = new();
        List<string> enabledUiOrder = [];

        for (int i = 0; i < this.LocalMods.Count; i++)
        {
            LocalModListItem item = this.LocalMods[i];
            if (item.IsEnabled)
            {
                enabledUiOrder.Add(item.Id);
            }
            else
            {
                doc.DisabledMods.Add(item.Id);
            }
        }

        // Convert top-is-highest UI order back into engine load order (earlier loads first, later overrides earlier).
        for (int i = enabledUiOrder.Count - 1; i >= 0; i--)
        {
            doc.LoadOrder.Add(enabledUiOrder[i]);
        }

        return doc;
    }

    /// <summary>Clears dirty state after persisting <c>mods/mods.json</c>.</summary>
    public void MarkSaved() => this.IsDirty = false;
}
