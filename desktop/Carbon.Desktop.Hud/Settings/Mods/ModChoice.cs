// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Carbon.Configuration.Modding;
using Carbon.Configuration.Modding.Assets;

namespace Carbon.Desktop.Hud.Settings.Mods;

/// <summary>
/// The player's choice of packs (ADR-071): which are on and in what order, kept over a refresh until it is saved. Both
/// mod windows read it; it is handed what was found and touches no disk.
/// </summary>
public sealed class ModChoice
{
    private readonly List<ModChoiceEntry> _packs = [];
    private ServerModSummary[] _serverMods = [];

    /// <summary>Initializes a choice with no packs.</summary>
    public ModChoice() => this.Packs = _packs.AsReadOnly();

    /// <summary>Gets the local packs: the chosen ones, highest priority first, then the others.</summary>
    public ReadOnlyCollection<ModChoiceEntry> Packs { get; }

    /// <summary>Gets the packs the server announced.</summary>
    public IReadOnlyList<ServerModSummary> ServerMods => _serverMods;

    /// <summary>Gets whether a server is connected.</summary>
    public bool IsConnectedToServer { get; private set; }

    /// <summary>Gets what could not be used, and why.</summary>
    public IReadOnlyList<ModLeftOut> LeftOut { get; private set; } = [];

    /// <summary>Gets how many chosen packs are at the front of <see cref="Packs"/>.</summary>
    public int EnabledCount
    {
        get
        {
            int count = 0;
            while (count < _packs.Count && _packs[count].IsEnabled)
            {
                count++;
            }

            return count;
        }
    }

    /// <summary>Gets whether the player changed the choice since it was last loaded or saved.</summary>
    public bool IsDirty { get; private set; }

    /// <summary>Gets a number that moves whenever the packs, their order or their warnings change.</summary>
    public int Version { get; private set; }

    /// <summary>Takes the packs as found, with the choice they were found with.</summary>
    public void Load(ModPackScan scan)
    {
        ArgumentNullException.ThrowIfNull(scan);
        this.Take(scan);
        int enabled = 0;
        while (enabled < scan.Packs.Count && scan.Packs[enabled].IsEnabled)
        {
            enabled++;
        }

        // The windows list the highest priority first; discovery lists it last.
        for (int i = enabled - 1; i >= 0; i--)
        {
            _packs.Add(new ModChoiceEntry(scan.Packs[i]));
        }

        for (int i = enabled; i < scan.Packs.Count; i++)
        {
            _packs.Add(new ModChoiceEntry(scan.Packs[i]));
        }

        this.Judge();
        this.IsDirty = false;
    }

    /// <summary>
    /// <see cref="Load"/> that keeps an unsaved choice: a pack that is still there stays on or off, and in its place, as
    /// the player left it.
    /// </summary>
    public void Refresh(ModPackScan scan)
    {
        if (!this.IsDirty)
        {
            this.Load(scan);
            return;
        }

        ModChoiceEntry[] chosen = [.. _packs];
        this.Load(scan);
        List<ModChoiceEntry> found = [.. _packs];
        _packs.Clear();
        this.Restore(chosen, found, enabled: true);

        // A pack that was not there before keeps what the files say about it.
        bool isNewAndEnabled(ModChoiceEntry pack) =>
            pack.IsEnabled && !Array.Exists(chosen, known => string.Equals(known.Id, pack.Id, StringComparison.Ordinal));
        _packs.AddRange(found.FindAll(isNewAndEnabled));
        _ = found.RemoveAll(isNewAndEnabled);
        this.Restore(chosen, found, enabled: false);
        _packs.AddRange(found);
        this.Judge();
        this.IsDirty = true;
    }

    /// <summary>Finds the place of the pack <paramref name="id"/> in <see cref="Packs"/>, or <c>-1</c>.</summary>
    public int IndexOf(string id)
    {
        for (int i = 0; i < _packs.Count; i++)
        {
            if (string.Equals(_packs[i].Id, id, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Chooses the pack <paramref name="id"/>, below the ones chosen; returns whether it moved.</summary>
    public bool Enable(string id) => this.Switch(id, enabled: true);

    /// <summary>Takes the pack <paramref name="id"/> off, above the others that are off; returns whether it moved.</summary>
    public bool Disable(string id) => this.Switch(id, enabled: false);

    /// <summary>Raises the priority of the chosen pack <paramref name="id"/>; returns whether it moved.</summary>
    public bool MoveUp(string id)
    {
        int index = this.IndexOf(id);
        return this.Swap(index - 1, index);
    }

    /// <summary>Lowers the priority of the chosen pack <paramref name="id"/>; returns whether it moved.</summary>
    public bool MoveDown(string id)
    {
        int index = this.IndexOf(id);
        return index >= 0 && this.Swap(index, index + 1);
    }

    /// <summary>Gets the document for <c>mods.json</c>, whose load order lists the lowest priority first.</summary>
    public ModToggleDocument ToggleDocument()
    {
        List<string> loadOrder = [];
        List<string> disabledMods = [];
        for (int i = _packs.Count - 1; i >= 0; i--)
        {
            if (_packs[i].IsEnabled)
            {
                loadOrder.Add(_packs[i].Id);
            }
        }

        for (int i = 0; i < _packs.Count; i++)
        {
            if (!_packs[i].IsEnabled)
            {
                disabledMods.Add(_packs[i].Id);
            }
        }

        return new ModToggleDocument { LoadOrder = loadOrder, DisabledMods = disabledMods };
    }

    /// <summary>Takes the choice as written.</summary>
    public void MarkSaved() => this.IsDirty = false;

    private void Take(ModPackScan scan)
    {
        this.IsConnectedToServer = scan.IsConnected;
        this.LeftOut = [.. scan.LeftOut];
        _serverMods = [.. scan.ServerMods];
        _packs.Clear();
    }

    private void Restore(ModChoiceEntry[] chosen, List<ModChoiceEntry> found, bool enabled)
    {
        for (int i = 0; i < chosen.Length; i++)
        {
            if (chosen[i].IsEnabled != enabled)
            {
                continue;
            }

            int index = found.FindIndex(pack => string.Equals(pack.Id, chosen[i].Id, StringComparison.Ordinal));
            if (index >= 0)
            {
                found[index].IsEnabled = enabled;
                _packs.Add(found[index]);
                found.RemoveAt(index);
            }
        }
    }

    private bool Switch(string id, bool enabled)
    {
        int index = this.IndexOf(id);
        if (index < 0 || _packs[index].IsEnabled == enabled)
        {
            return false;
        }

        ModChoiceEntry pack = _packs[index];
        _packs.RemoveAt(index);
        int end = this.EnabledCount;
        pack.IsEnabled = enabled;
        _packs.Insert(end, pack);
        this.Judge();
        this.IsDirty = true;
        return true;
    }

    // Only two chosen packs trade places.
    private bool Swap(int upper, int lower)
    {
        if (upper < 0 || lower >= _packs.Count || !_packs[upper].IsEnabled || !_packs[lower].IsEnabled)
        {
            return false;
        }

        (_packs[upper], _packs[lower]) = (_packs[lower], _packs[upper]);
        this.Version++;
        this.IsDirty = true;
        return true;
    }

    private void Judge()
    {
        this.Version++;
        ModDependencyWarnings.Judge(_packs, this.IsConnectedToServer ? _serverMods : []);
    }
}
