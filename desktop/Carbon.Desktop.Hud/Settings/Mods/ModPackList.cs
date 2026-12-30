// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Configuration.Modding;
using Carbon.Configuration.Modding.Assets;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Menu.Widgets.Emblems;

namespace Carbon.Desktop.Hud.Settings.Mods;

/// <summary>
/// The two columns of a mod picker over a <see cref="ModChoice"/>: the packs that can be chosen, and the chosen
/// ones in priority order followed by those the server and the game lock in. Filtered by a search, and scrolled.
/// </summary>
internal sealed class ModPackList(ModChoice choice)
{
    /// <summary>The rows a column shows at once.</summary>
    public const int VisibleRows = 5;

    private const string DefaultPackId = "carbon_default";

    private readonly List<ModPackRow> _available = [];
    private readonly List<ModPackRow> _chosen = [];
    private string _query = string.Empty;
    private int _stateVersion = -1;
    private int _localeVersion = -1;

    /// <summary>Gets the choices the columns show.</summary>
    public ModChoice Choice => choice;

    /// <summary>Gets the Available column.</summary>
    public IReadOnlyList<ModPackRow> Available => _available;

    /// <summary>Gets the Selected column.</summary>
    public IReadOnlyList<ModPackRow> Chosen => _chosen;

    /// <summary>Gets which rows of <see cref="Available"/> show.</summary>
    public ScrollRange AvailableRows { get; } = new();

    /// <summary>Gets which rows of <see cref="Chosen"/> show.</summary>
    public ScrollRange ChosenRows { get; } = new();

    /// <summary>Gets what an empty Available column says.</summary>
    public string AvailableEmptyText { get; private set; } = string.Empty;

    /// <summary>Gets what an empty Selected column says; only a search can empty it.</summary>
    public string ChosenEmptyText { get; private set; } = string.Empty;

    /// <summary>Lists the packs that match <paramref name="query"/>, rebuilding only when something changed.</summary>
    public void Sync(string query)
    {
        ArgumentNullException.ThrowIfNull(query);
        bool searched = !string.Equals(_query, query, StringComparison.Ordinal);
        if (!searched && _stateVersion == choice.Version && _localeVersion == GameText.Current.Version)
        {
            return;
        }

        _query = query;
        _stateVersion = choice.Version;
        _localeVersion = GameText.Current.Version;
        this.Rebuild();
        if (searched)
        {
            this.Rewind();
        }
    }

    /// <summary>Scrolls both columns to their first row.</summary>
    public void Rewind()
    {
        _ = this.AvailableRows.MoveTo(0);
        _ = this.ChosenRows.MoveTo(0);
    }

    /// <summary>Chooses the pack <paramref name="id"/>; returns whether it moved.</summary>
    public bool Enable(string id) => this.Listing(choice.Enable(id));

    /// <summary>Puts the pack <paramref name="id"/> back to Available; returns whether it moved.</summary>
    public bool Disable(string id) => this.Listing(choice.Disable(id));

    /// <summary>Raises the priority of the chosen pack <paramref name="id"/>; returns whether it moved.</summary>
    public bool MoveUp(string id) => this.Listing(choice.MoveUp(id));

    /// <summary>Lowers the priority of the chosen pack <paramref name="id"/>; returns whether it moved.</summary>
    public bool MoveDown(string id) => this.Listing(choice.MoveDown(id));

    /// <summary>Does what the arrow <paramref name="arrow"/> of the chosen pack <paramref name="id"/> says.</summary>
    public bool Press(string id, SelectedEmblemAction arrow) => arrow switch
    {
        SelectedEmblemAction.MoveLeft => this.Disable(id),
        SelectedEmblemAction.MoveUp => this.MoveUp(id),
        SelectedEmblemAction.MoveDown => this.MoveDown(id),
        SelectedEmblemAction.None or _ => false,
    };

    /// <summary>Gets whether the pack <paramref name="id"/> has one above it to pass.</summary>
    public bool CanMoveUp(string id) => choice.IndexOf(id) > 0;

    /// <summary>Gets whether the pack <paramref name="id"/> has a chosen one below it to pass.</summary>
    public bool CanMoveDown(string id) => choice.IndexOf(id) is >= 0 and int index && index + 1 < choice.EnabledCount;

    private bool Listing(bool changed)
    {
        this.Sync(_query);
        return changed;
    }

    private void Rebuild()
    {
        _available.Clear();
        _chosen.Clear();
        string query = _query.Trim();

        for (int i = 0; i < choice.Packs.Count; i++)
        {
            ModChoiceEntry item = choice.Packs[i];
            if (Matches(query, item.Found.Manifest.Name, item.Id, item.Found.Manifest.Description))
            {
                (item.IsEnabled ? _chosen : _available).Add(Local(item));
            }
        }

        if (choice.IsConnectedToServer)
        {
            string description = GameText.Get("settings.mods_server_desc");
            for (int i = 0; i < choice.ServerMods.Count; i++)
            {
                ServerModSummary server = choice.ServerMods[i];
                if (Matches(query, server.Name, server.Id, description))
                {
                    _chosen.Add(new ModPackRow(
                        server.Id, server.Name, VersionText(server.Version), description, null, ModPackEmblemKind.ServerSynced, IsChosen: true));
                }
            }
        }

        string name = GameText.Get("settings.mods_default_name");
        string about = GameText.Get("settings.mods_default_desc");
        if (Matches(query, name, DefaultPackId, about))
        {
            _chosen.Add(new ModPackRow(DefaultPackId, name, string.Empty, about, null, ModPackEmblemKind.DefaultCarbon, IsChosen: true));
        }

        this.AvailableRows.Resize(_available.Count, VisibleRows);
        this.ChosenRows.Resize(_chosen.Count, VisibleRows);
        this.ChosenEmptyText = GameText.Format("settings.mods_search_empty", new TextArg("query", query));
        this.AvailableEmptyText = query.Length == 0 ? GameText.Get("settings.mods_available_empty") : this.ChosenEmptyText;
    }

    private static ModPackRow Local(ModChoiceEntry item)
    {
        ModManifest manifest = item.Found.Manifest;
        string description;
        string? badge = null;
        if (!item.IsApiCompatible)
        {
            description = GameText.Format(
                "settings.mods_warn_api",
                new TextArg("expected", ModManifest.CurrentCarbonApiVersion),
                new TextArg("actual", manifest.CarbonApiVersion));
            badge = GameText.Get("settings.mods_badge_warn_api");
        }
        else if (item.MissingDependencies.Count > 0)
        {
            description = GameText.Format("settings.mods_warn_deps", new TextArg("deps", string.Join(", ", item.MissingDependencies)));
            badge = GameText.Get("settings.mods_badge_warn_deps");
        }
        else
        {
            description = string.IsNullOrWhiteSpace(manifest.Description) ? item.Id : manifest.Description;
        }

        return new ModPackRow(
            item.Id,
            manifest.Name,
            VersionText(manifest.Version),
            description,
            badge,
            ModPackEmblemKind.Local,
            item.IsEnabled,
            item.Found.HasAssets,
            item.Found.HasConfig,
            item.Found.HasScripts,
            item.Found.PackIconPath);
    }

    private static string VersionText(string version) =>
        string.IsNullOrWhiteSpace(version) ? string.Empty : GameText.Format("settings.mods_version", new TextArg("version", version));

    private static bool Matches(string query, string name, string id, string description) =>
        query.Length == 0 ||
        name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
        id.Contains(query, StringComparison.OrdinalIgnoreCase) ||
        description.Contains(query, StringComparison.OrdinalIgnoreCase);
}
