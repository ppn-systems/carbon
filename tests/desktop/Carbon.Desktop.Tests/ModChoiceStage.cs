// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using System.Text;
using Carbon.Configuration.Modding;
using Carbon.Configuration.Modding.Assets;
using Carbon.Desktop.Hud.Settings;

namespace Carbon.Desktop.Tests;

/// <summary>
/// The only part of <see cref="ModChoiceRecordTests"/> that knows how the choice of packs is built. What the test expects
/// does not depend on it.
/// </summary>
internal sealed class ModChoiceStage(string mods)
{
    private readonly SettingsModState _state = new();
    private ModPackList? _packs;
    private ServerModSummary[] _server = [];

    public void Serve(string? id) => _server = id is null ? [] : [new ServerModSummary(id, "Realm Pack", "2.0.0")];

    public void Load() => _state.Load(mods, _server, _server.Length > 0);

    public void Refresh() => _state.Refresh(mods, _server, _server.Length > 0);

    public void On(string id) => _ = _state.EnableLocalById(id);

    public void Off(string id) => _ = _state.DisableLocalById(id);

    public void Up(string id) => _ = _state.MovePriorityUpById(id);

    public void Down(string id) => _ = _state.MovePriorityDownById(id);

    public void Save()
    {
        ModToggleStore.Save(mods, _state.BuildToggleDocument());
        _state.MarkSaved();
    }

    /// <summary>The two columns, what was left out and the document a save would write.</summary>
    public string Describe()
    {
        _packs ??= new ModPackList(_state);
        _packs.Sync(string.Empty);
        ModToggleDocument document = _state.BuildToggleDocument();
        StringBuilder text = new();
        foreach (ModPackRow row in _packs.Available)
        {
            _ = text.Append("available ").Append(Row(row)).Append('\n');
        }

        foreach (ModPackRow row in _packs.Chosen)
        {
            _ = text.Append("chosen ").Append(Row(row)).Append('\n');
        }

        return text
            .Append("left out ").Append(string.Join(',', _state.LeftOut.Select(one => $"{one.Pack}:{one.Reason}"))).Append('\n')
            .Append("dirty ").Append(_state.IsDirty).Append('\n')
            .Append("order ").Append(string.Join(',', document.LoadOrder)).Append('\n')
            .Append("disabled ").Append(string.Join(',', document.DisabledMods)).Append('\n')
            .ToString();
    }

    private static string Row(ModPackRow row) => $"{row.Id}{(row.IsLocked ? "!" : string.Empty)} '{row.Description}' [{row.WarnBadge}]";
}
