// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Carbon.Desktop.Abstractions.Singleplayer;

namespace Carbon.Desktop.Menu.Browsing;

/// <summary>
/// The saved worlds as the browser lists them: read, filtered, one of them selected, and what deleting it leads to.
/// </summary>
internal sealed class LocalWorldList(ILocalWorldStore store)
{
    private readonly List<LocalWorldEntry> _items = [];
    private IReadOnlyList<LocalWorldEntry> _all = [];
    private string _query = string.Empty;

    /// <summary>Gets the worlds that pass the filter, in the order the store gives them.</summary>
    public IReadOnlyList<LocalWorldEntry> Items => _items;

    /// <summary>Gets a number that changes whenever <see cref="Items"/> are listed again.</summary>
    public int Version { get; private set; }

    /// <summary>Gets the index of the selected world, or -1 when none is listed.</summary>
    public int SelectedIndex { get; private set; } = -1;

    /// <summary>Gets the selected world.</summary>
    public LocalWorldEntry? Selected => this.SelectedIndex >= 0 ? _items[this.SelectedIndex] : null;

    /// <summary>
    /// Reads the worlds again and selects <paramref name="selectId"/>, or keeps the selection. A folder that cannot be
    /// read lists nothing and returns <see langword="false"/>.
    /// </summary>
    public bool Reload(string? selectId = null)
    {
        bool read = true;
        try
        {
            _all = store.List();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"[Worlds] Could not read the worlds folder: {ex.Message}");
            _all = [];
            read = false;
        }

        this.Apply(selectId);
        return read;
    }

    /// <summary>Lists the worlds whose name, id or seed holds <paramref name="query"/>.</summary>
    public void Filter(string query)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (!string.Equals(_query, query, StringComparison.Ordinal))
        {
            _query = query;
            this.Apply(selectId: null);
        }
    }

    /// <summary>Selects world <paramref name="index"/>.</summary>
    public void Select(int index) => this.SelectedIndex = Math.Clamp(index, -1, _items.Count - 1);

    /// <summary>Selects the next or the previous world, going round at the ends.</summary>
    public void MoveSelection(int step)
    {
        if (_items.Count > 0)
        {
            this.Select((this.SelectedIndex + step + _items.Count) % _items.Count);
        }
    }

    /// <summary>Deletes the selected world, reads what is left and says what happened.</summary>
    public MenuStatus DeleteSelected()
    {
        if (this.Selected is not { } world)
        {
            return MenuStatus.None;
        }

        MenuStatus status;
        try
        {
            _ = store.Delete(world.Id);
            status = MenuStatus.Told("singleplayer.status.deleted");
        }
        catch (LocalWorldInUseException)
        {
            status = MenuStatus.Failed("singleplayer.error.world_open");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"[Worlds] Could not delete the world: {ex.Message}");
            status = MenuStatus.Failed("singleplayer.status.delete_failed");
        }

        // Shows what is left, whether or not all of it went.
        return this.Reload() ? status : MenuStatus.Failed("singleplayer.status.read_failed");
    }

    private void Apply(string? selectId)
    {
        string? keep = selectId ?? this.Selected?.Id;
        _items.Clear();
        string query = _query.Trim();
        int selected = -1;
        for (int i = 0; i < _all.Count; i++)
        {
            LocalWorldEntry world = _all[i];
            if (query.Length == 0 ||
                world.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                world.Id.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                world.Seed.ToString(CultureInfo.InvariantCulture).Contains(query, StringComparison.Ordinal))
            {
                if (string.Equals(world.Id, keep, StringComparison.Ordinal))
                {
                    selected = _items.Count;
                }

                _items.Add(world);
            }
        }

        this.Version++;
        this.Select(selected >= 0 || _items.Count == 0 ? selected : 0);
    }
}
