// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Scenes.Browsing;
using Carbon.Desktop.Scenes.Mods;
using Carbon.Graphics.Scenes.Abstractions;
using Carbon.Graphics.Scenes.Base;

namespace Carbon.Desktop.Scenes;

/// <summary>
/// The screen of the resource packs, reached from the options (<see cref="MenuSettingsScene"/>) (ADR-071).
/// </summary>
internal sealed class ModsScene : MenuPageScene
{
    private readonly ModsPage _page;

    public ModsScene(MenuFlow flow, Func<GameScene>? back = null)
        : base(nameof(ModsScene), flow, "mods")
    {
        ArgumentNullException.ThrowIfNull(flow);
        _page = new ModsPage(
            flow.Options.Paths,
            flow.Connection,
            flow.ServerMods,
            flow.Stage.Mods,
            flow.Stage.Audio,
            this.Show,
            back ?? (() => new MenuSettingsScene(this.Flow)))
        {
            OpenFolder = flow.Stage.OpenModsFolder,
        };
    }

    /// <inheritdoc/>
    internal override ModsPage Page => _page;

    /// <inheritdoc/>
    public override void Load(SceneContext context)
    {
        base.Load(context);
        _page.Device = context.Device;
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _page.Dispose();
        }

        base.Dispose(disposing);
    }
}
