// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Scenes.Browsing;
using Carbon.Desktop.Scenes.Language;
using Carbon.Graphics.Scenes.Base;

namespace Carbon.Desktop.Scenes;

/// <summary>
/// The screen of the languages, reached from the title and the options and shown at the first start (ADR-064).
/// </summary>
internal sealed class LanguageScene : MenuPageScene
{
    private readonly LanguagePage _page;

    public LanguageScene(MenuFlow flow, Func<GameScene>? returnFactory = null, bool isFirstStart = false)
        : base(nameof(LanguageScene), flow, "language")
    {
        ArgumentNullException.ThrowIfNull(flow);
        _page = new LanguagePage(
            new LanguageSelection(flow.Files.Settings, isFirstStart),
            flow.Stage.Audio,
            returnFactory ?? (() => new StartScene(this.Flow)));
    }

    /// <inheritdoc/>
    internal override LanguagePage Page => _page;
}
