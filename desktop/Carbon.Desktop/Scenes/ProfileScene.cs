// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Scenes.Browsing;
using Carbon.Desktop.Scenes.Profile;
using Carbon.Graphics.Scenes.Abstractions;
using Carbon.Graphics.Scenes.Base;
using Carbon.Progression.Races;

namespace Carbon.Desktop.Scenes;

/// <summary>The screen of the local hero (ADR-074), reached from <see cref="StartScene"/> before any world.</summary>
internal sealed class ProfileScene : MenuPageScene
{
    private readonly ProfilePage _page;

    public ProfileScene(MenuFlow flow, Func<GameScene>? returnFactory = null, RaceCatalog? races = null)
        : base(nameof(ProfileScene), flow, "profile")
    {
        ArgumentNullException.ThrowIfNull(flow);
        _page = new ProfilePage(
            flow.Files.Heroes,
            races ?? flow.Races,
            flow.Stage.Mods.VectorArt,
            flow.Options.View.MenuMotion,
            flow.Stage.Audio,
            returnFactory ?? (() => new StartScene(this.Flow)));
    }

    /// <inheritdoc/>
    internal override ProfilePage Page => _page;

    /// <inheritdoc/>
    public override void Enter(SceneContext context)
    {
        base.Enter(context);
        _page.Open();
    }
}
