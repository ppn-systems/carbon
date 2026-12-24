// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Carbon.Configuration.Modding;
using Carbon.Configuration.Modding.Assets;
using Carbon.Desktop.VectorArt;

namespace Carbon.Desktop.Hud.Settings;

/// <summary>
/// Editable view-model backing both the Pause Menu <see cref="SettingsModsPage"/> and full-screen
/// <c>ModsScene</c> mod/resource-pack management UI (ADR-071).
/// </summary>
public sealed class SettingsModState
{
    private readonly List<LocalModListItem> _localMods = [];
    private readonly ReadOnlyCollection<LocalModListItem> _readOnlyLocalMods;
    private readonly HashSet<string> _enabledIds = new(StringComparer.Ordinal);
    private readonly HashSet<string> _availableOrServerIds = new(StringComparer.Ordinal);
    private readonly List<ModLeftOut> _leftOut = [];
    private ServerModSummary[] _serverMods = [];

    /// <summary>Initializes an empty <see cref="SettingsModState"/>.</summary>
    public SettingsModState() => _readOnlyLocalMods = _localMods.AsReadOnly();

    /// <summary>Gets the active server mod packs announced during session login or <c>/reload</c>.</summary>
    public IReadOnlyList<ServerModSummary> ServerMods => _serverMods;

    /// <summary>Gets whether the client currently holds a live server mod/asset session.</summary>
    public bool IsConnectedToServer { get; private set; }

    /// <summary>Gets what the last <see cref="Load"/> could not use, and why.</summary>
    public IReadOnlyList<ModLeftOut> LeftOut => _leftOut;

    /// <summary>Gets the resolved local <c>mods/</c> directory path, or <c>null</c> when unavailable.</summary>
    public string? ModsDirectory { get; private set; }

    /// <summary>
    /// Gets local packs ordered highest-priority-first for enabled packs, followed by disabled packs.
    /// </summary>
    public ReadOnlyCollection<LocalModListItem> LocalMods => _readOnlyLocalMods;

    /// <summary>Gets the number of currently enabled local packs at the front of <see cref="LocalMods"/>.</summary>
    public int EnabledLocalCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < _localMods.Count; i++)
            {
                if (_localMods[i].IsEnabled)
                {
                    count++;
                }
                else
                {
                    break;
                }
            }

            return count;
        }
    }

    /// <summary>Gets whether the user toggled or reordered any local pack since the last load or save.</summary>
    public bool IsDirty { get; private set; }

    /// <summary>Gets or sets the vertical scroll offset for the legacy server column.</summary>
    public int ServerScroll { get; set; }

    /// <summary>Gets or sets the vertical scroll offset for the legacy local column.</summary>
    public int LocalScroll { get; set; }

    /// <summary>Gets or sets the vertical scroll offset for the Minecraft-style Available column.</summary>
    public int AvailableScroll { get; set; }

    /// <summary>Gets or sets the vertical scroll offset for the Minecraft-style Selected column.</summary>
    public int SelectedScroll { get; set; }

    /// <summary>Refreshes local packs from <paramref name="modsDirectory"/> and binds server mod metadata.</summary>
    public void Load(string? modsDirectory, IReadOnlyList<ServerModSummary>? serverMods, bool isConnected)
    {
        this.ModsDirectory = modsDirectory;
        this.IsConnectedToServer = isConnected;
        _serverMods = serverMods is { Count: > 0 } ? [.. serverMods] : [];
        _localMods.Clear();
        _leftOut.Clear();

        if (!string.IsNullOrWhiteSpace(modsDirectory))
        {
            DiscoveredModEntry[] discovered = ModDiscovery.DiscoverAll(modsDirectory, leftOut: _leftOut, check: ClientModPacks.Check);
            int enabledCount = 0;
            for (int i = 0; i < discovered.Length; i++)
            {
                if (discovered[i].IsEnabled)
                {
                    enabledCount++;
                }
                else
                {
                    break;
                }
            }

            // UI lists highest-priority first; engine DiscoverAll returns base-first (highest last).
            for (int i = enabledCount - 1; i >= 0; i--)
            {
                _localMods.Add(ToListItem(discovered[i]));
            }

            for (int i = enabledCount; i < discovered.Length; i++)
            {
                _localMods.Add(ToListItem(discovered[i]));
            }
        }

        this.RecomputeWarnings();
        this.IsDirty = false;
        this.ServerScroll = 0;
        this.LocalScroll = 0;
        this.AvailableScroll = 0;
        this.SelectedScroll = 0;
    }

    /// <summary>
    /// <see cref="Load"/> that keeps the unsaved choices: a pack that is still there stays enabled or disabled, and in
    /// its place, as the player left it.
    /// </summary>
    public void Refresh(string? modsDirectory, IReadOnlyList<ServerModSummary>? serverMods, bool isConnected)
    {
        if (!this.IsDirty)
        {
            this.Load(modsDirectory, serverMods, isConnected);
            return;
        }

        LocalModListItem[] chosen = [.. _localMods];
        this.Load(modsDirectory, serverMods, isConnected);
        List<LocalModListItem> found = [.. _localMods];
        _localMods.Clear();
        this.Restore(chosen, found, enabled: true);

        // A pack that was not there before keeps what the files say about it.
        bool isNewAndEnabled(LocalModListItem item) =>
            item.IsEnabled && !Array.Exists(chosen, known => string.Equals(known.Id, item.Id, StringComparison.Ordinal));
        _localMods.AddRange(found.FindAll(isNewAndEnabled));
        _ = found.RemoveAll(isNewAndEnabled);
        this.Restore(chosen, found, enabled: false);
        _localMods.AddRange(found);
        this.RecomputeWarnings();
        this.IsDirty = true;
    }

    private void Restore(LocalModListItem[] chosen, List<LocalModListItem> found, bool enabled)
    {
        for (int i = 0; i < chosen.Length; i++)
        {
            if (chosen[i].IsEnabled != enabled)
            {
                continue;
            }

            int index = found.FindIndex(item => string.Equals(item.Id, chosen[i].Id, StringComparison.Ordinal));
            if (index >= 0)
            {
                found[index].IsEnabled = enabled;
                _localMods.Add(found[index]);
                found.RemoveAt(index);
            }
        }
    }

    /// <summary>Populates deterministic server and local mod lists for headless unit tests.</summary>
    internal void SetForTesting(
        string? modsDirectory,
        IReadOnlyList<ServerModSummary> serverMods,
        IReadOnlyList<LocalModListItem> localMods,
        bool isConnected)
    {
        this.ModsDirectory = modsDirectory;
        this.IsConnectedToServer = isConnected;
        _serverMods = serverMods is { Count: > 0 } ? [.. serverMods] : [];
        _localMods.Clear();
        for (int i = 0; i < localMods.Count; i++)
        {
            _localMods.Add(localMods[i]);
        }

        this.RecomputeWarnings();
        this.IsDirty = false;
        this.ServerScroll = 0;
        this.LocalScroll = 0;
        this.AvailableScroll = 0;
        this.SelectedScroll = 0;
    }

    /// <summary>Finds the index in <see cref="LocalMods"/> matching <paramref name="modId"/>, or <c>-1</c>.</summary>
    public int IndexOfLocal(string modId)
    {
        for (int i = 0; i < _localMods.Count; i++)
        {
            if (string.Equals(_localMods[i].Id, modId, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Toggles the enabled state of local mod at <paramref name="index"/> and keeps enabled mods grouped first.</summary>
    internal bool ToggleLocal(int index)
    {
        if (index < 0 || index >= _localMods.Count)
        {
            return false;
        }

        return _localMods[index].IsEnabled
            ? this.DisableLocalAt(index)
            : this.EnableLocalAt(index);
    }

    /// <summary>Enables the disabled local mod with <paramref name="modId"/>, moving it into the Selected list.</summary>
    public bool EnableLocalById(string modId)
    {
        int index = this.IndexOfLocal(modId);
        return index >= 0 && !_localMods[index].IsEnabled && this.EnableLocalAt(index);
    }

    /// <summary>Disables the enabled local mod with <paramref name="modId"/>, moving it to Available.</summary>
    public bool DisableLocalById(string modId)
    {
        int index = this.IndexOfLocal(modId);
        return index >= 0 && _localMods[index].IsEnabled && this.DisableLocalAt(index);
    }

    /// <summary>Raises priority (moves earlier in <see cref="LocalMods"/>) of an enabled mod by <paramref name="index"/>.</summary>
    public bool MovePriorityUp(int index)
    {
        if (index <= 0 || index >= _localMods.Count || !_localMods[index].IsEnabled || !_localMods[index - 1].IsEnabled)
        {
            return false;
        }

        (_localMods[index - 1], _localMods[index]) = (_localMods[index], _localMods[index - 1]);
        this.IsDirty = true;
        return true;
    }

    /// <summary>Lowers priority (moves later in <see cref="LocalMods"/>) of an enabled mod by <paramref name="index"/>.</summary>
    public bool MovePriorityDown(int index)
    {
        if (index < 0 || index >= _localMods.Count - 1 || !_localMods[index].IsEnabled || !_localMods[index + 1].IsEnabled)
        {
            return false;
        }

        (_localMods[index], _localMods[index + 1]) = (_localMods[index + 1], _localMods[index]);
        this.IsDirty = true;
        return true;
    }

    /// <summary>Raises priority (moves up in Selected) of an enabled mod identified by <paramref name="modId"/>.</summary>
    public bool MovePriorityUpById(string modId)
    {
        int index = this.IndexOfLocal(modId);
        return this.MovePriorityUp(index);
    }

    /// <summary>Lowers priority (moves down in Selected) of an enabled mod identified by <paramref name="modId"/>.</summary>
    public bool MovePriorityDownById(string modId)
    {
        int index = this.IndexOfLocal(modId);
        return this.MovePriorityDown(index);
    }

    /// <summary>
    /// Builds the persisted <c>mods.json</c> document mapping UI top-is-highest order to engine load order
    /// (lowest priority first, highest priority last).
    /// </summary>
    public ModToggleDocument BuildToggleDocument()
    {
        List<string> loadOrder = [];
        List<string> disabledMods = [];

        for (int i = _localMods.Count - 1; i >= 0; i--)
        {
            LocalModListItem item = _localMods[i];
            if (item.IsEnabled)
            {
                loadOrder.Add(item.Id);
            }
        }

        for (int i = 0; i < _localMods.Count; i++)
        {
            LocalModListItem item = _localMods[i];
            if (!item.IsEnabled)
            {
                disabledMods.Add(item.Id);
            }
        }

        return new ModToggleDocument
        {
            LoadOrder = loadOrder,
            DisabledMods = disabledMods,
        };
    }

    /// <summary>Marks changes as persisted after writing <c>mods.json</c> and triggering asset reload.</summary>
    public void MarkSaved() => this.IsDirty = false;

    private bool EnableLocalAt(int index)
    {
        LocalModListItem item = _localMods[index];
        item.IsEnabled = true;

        int enabledEnd = this.CountEnabledExcluding(index);
        _localMods.RemoveAt(index);
        _localMods.Insert(enabledEnd, item);

        this.RecomputeWarnings();
        this.IsDirty = true;
        return true;
    }

    private bool DisableLocalAt(int index)
    {
        LocalModListItem item = _localMods[index];
        item.IsEnabled = false;

        int enabledEnd = this.CountEnabledExcluding(index);
        _localMods.RemoveAt(index);
        _localMods.Insert(enabledEnd, item);

        this.RecomputeWarnings();
        this.IsDirty = true;
        return true;
    }

    private void RecomputeWarnings()
    {
        _enabledIds.Clear();
        _availableOrServerIds.Clear();

        for (int i = 0; i < _localMods.Count; i++)
        {
            LocalModListItem item = _localMods[i];
            _ = _availableOrServerIds.Add(item.Id);
            if (item.IsEnabled)
            {
                _ = _enabledIds.Add(item.Id);
            }
        }

        if (this.IsConnectedToServer)
        {
            for (int i = 0; i < _serverMods.Length; i++)
            {
                _ = _enabledIds.Add(_serverMods[i].Id);
                _ = _availableOrServerIds.Add(_serverMods[i].Id);
            }
        }

        for (int i = 0; i < _localMods.Count; i++)
        {
            _localMods[i].MissingDependencies = [];
        }

        // A pack with a missing dependency satisfies nobody, so this runs until nothing more drops out.
        for (bool dropped = true; dropped;)
        {
            dropped = this.FindMissingDependencies();
        }
    }

    private bool FindMissingDependencies()
    {
        bool dropped = false;
        for (int i = 0; i < _localMods.Count; i++)
        {
            LocalModListItem item = _localMods[i];
            item.IsApiCompatible = ModManifest.IsSupportedApiVersion(item.CarbonApiVersion);

            if (item.Dependencies.Count == 0)
            {
                continue;
            }

            HashSet<string> satisfied = item.IsEnabled ? _enabledIds : _availableOrServerIds;
            List<string>? missing = null;
            for (int d = 0; d < item.Dependencies.Count; d++)
            {
                string dep = item.Dependencies[d];
                if (!satisfied.Contains(dep))
                {
                    missing ??= [];
                    missing.Add(dep);
                }
            }

            if (missing is null || missing.Count == item.MissingDependencies.Count)
            {
                continue;
            }

            item.MissingDependencies = [.. missing];
            _ = _enabledIds.Remove(item.Id);
            _ = _availableOrServerIds.Remove(item.Id);
            dropped = true;
        }

        return dropped;
    }

    private int CountEnabledExcluding(int skipIndex)
    {
        int count = 0;
        for (int i = 0; i < _localMods.Count; i++)
        {
            if (i != skipIndex && _localMods[i].IsEnabled)
            {
                count++;
            }
        }

        return count;
    }

    private static LocalModListItem ToListItem(DiscoveredModEntry entry)
        => new(
            entry.Manifest.Id,
            entry.Manifest.Name,
            entry.Manifest.Version,
            entry.IsEnabled,
            entry.Manifest.Enabled,
            entry.HasAssets,
            entry.HasConfig,
            entry.HasScripts,
            entry.Manifest.Description,
            entry.PackIconPath,
            entry.Manifest.CarbonApiVersion,
            entry.Manifest.Dependencies);
}
