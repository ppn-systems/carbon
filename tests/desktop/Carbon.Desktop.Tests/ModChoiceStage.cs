// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using System.Text;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Abstractions.Session;
using Carbon.App.Hud.Settings.Mods;
using Carbon.Configuration.Modding;
using Carbon.Configuration.Modding.Assets;
using Carbon.App.Menu.ModPacks;
using NSubstitute;

namespace Carbon.Desktop.Tests;

/// <summary>
/// The only part of <see cref="ModChoiceRecordTests"/> that knows how the choice of packs is built. What the test expects
/// does not depend on it.
/// </summary>
internal sealed class ModChoiceStage
{
    private readonly ModChoice _choice = new();
    private readonly IWorldSession _session = Substitute.For<IWorldSession>();
    private readonly ModChoiceStore _store;
    private ModPackList? _packs;

    public ModChoiceStage(string mods) => _store = new ModChoiceStore(new PathOptions(TestMachine.NewPlayerFolder(), TestMachine.FindModsFolder) { ModsDirectory = mods }, _session, _session, static () => { });

    public void Serve(string? id)
    {
        _session.IsConnected.Returns(id is not null);
        _session.ServerModAssets.Returns(
            id is null ? null : new SyncedServerModAssets(1, [new ServerModSummary(id, "Realm Pack", "2.0.0")], null, [], [], [], []));
    }

    public void Load() => _store.Load(_choice);

    public void Refresh() => _store.Refresh(_choice);

    public void On(string id) => _ = _choice.Enable(id);

    public void Off(string id) => _ = _choice.Disable(id);

    public void Up(string id) => _ = _choice.MoveUp(id);

    public void Down(string id) => _ = _choice.MoveDown(id);

    public void Save() => _ = _store.TrySave(_choice);

    /// <summary>The two columns, what was left out and the document a save would write.</summary>
    public string Describe()
    {
        _packs ??= new ModPackList(_choice);
        _packs.Sync(string.Empty);
        ModToggleDocument document = _choice.ToggleDocument();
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
            .Append("left out ").Append(string.Join(',', _choice.LeftOut.Select(one => $"{one.Pack}:{one.Reason}"))).Append('\n')
            .Append("dirty ").Append(_choice.IsDirty).Append('\n')
            .Append("order ").Append(string.Join(',', document.LoadOrder)).Append('\n')
            .Append("disabled ").Append(string.Join(',', document.DisabledMods)).Append('\n')
            .ToString();
    }

    private static string Row(ModPackRow row) => $"{row.Id}{(row.IsLocked ? "!" : string.Empty)} '{row.Description}' [{row.WarnBadge}]";
}
