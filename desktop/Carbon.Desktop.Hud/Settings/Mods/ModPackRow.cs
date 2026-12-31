// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Menu.Widgets.Emblems;

namespace Carbon.Desktop.Hud.Settings.Mods;

/// <summary>
/// One pack as a mod list shows it, with its texts already built: a local pack, one the server sent, or the built-in one.
/// </summary>
/// <param name="Id">The pack's id.</param>
/// <param name="Name">The pack's name.</param>
/// <param name="VersionText">The version line, empty when the pack has none.</param>
/// <param name="Description">What the second line says: the description, or why the pack cannot be used.</param>
/// <param name="WarnBadge">The warning's short label, or <see langword="null"/> when nothing is wrong.</param>
/// <param name="Kind">Where the pack comes from.</param>
/// <param name="IsChosen">Whether it is in the Selected column.</param>
/// <param name="HasAssets">Whether it brings art.</param>
/// <param name="HasConfig">Whether it brings settings.</param>
/// <param name="HasScripts">Whether it brings scripts.</param>
/// <param name="IconPath">Its own icon, when it has one.</param>
internal sealed record ModPackRow(
    string Id,
    string Name,
    string VersionText,
    string Description,
    string? WarnBadge,
    ModPackEmblemKind Kind,
    bool IsChosen,
    bool HasAssets = false,
    bool HasConfig = false,
    bool HasScripts = false,
    string? IconPath = null)
{
    /// <summary>Gets what tells the pack from every other: a server's pack and a local one can share an id.</summary>
    public (string Id, ModPackEmblemKind Kind) Identity => (this.Id, this.Kind);

    /// <summary>Gets whether something keeps the pack from being used as it is.</summary>
    public bool IsWarning => this.WarnBadge is not null;

    /// <summary>Gets whether the player cannot move or order the pack.</summary>
    public bool IsLocked => this.Kind != ModPackEmblemKind.Local;
}
