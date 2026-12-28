// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Menu;
using Carbon.Desktop.Menu.Browsing;
using Carbon.Desktop.Scenes.Browsing;
using Carbon.Graphics.Scenes.Director;

namespace Carbon.Desktop.Scenes;

/// <summary>
/// Full-width Minecraft-inspired Select World browser (ADR-064): the world list page, the form page and the page of the
/// world's rules.
/// </summary>
internal sealed class SingleplayerWorldScene : PagedMenuScene
{
    private readonly WorldListPage _list;
    private readonly WorldFormPage _form;
    private readonly WorldRulesPage _rules;

    public SingleplayerWorldScene(MenuFlow flow)
        : base(nameof(SingleplayerWorldScene), flow, "singleplayer")
    {
        WorldDraft draft = new();
        LocalWorldList worlds = new(flow.Worlds);
        _list = new WorldListPage(flow, worlds, draft, this.Show);
        _form = new WorldFormPage(flow, worlds, draft, _list, this.Show);
        _rules = new WorldRulesPage(flow, draft);
    }

    internal WorldListPage List => _list;

    internal WorldFormPage Form => _form;

    internal WorldRulesPage Rules => _rules;

    /// <inheritdoc/>
    protected override IMenuPage ListPage => _list;

    /// <inheritdoc/>
    public override void Enter(SceneContext context)
    {
        base.Enter(context);
        _list.Reload();
    }

    /// <inheritdoc/>
    protected override IMenuPage LoadForm()
    {
        _form.Load();
        return _form;
    }

    /// <inheritdoc/>
    protected override IMenuPage LoadDetail()
    {
        _rules.Load();
        return _rules;
    }
}
