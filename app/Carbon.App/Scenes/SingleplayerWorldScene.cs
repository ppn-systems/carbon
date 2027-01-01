// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.VectorArt;
using Carbon.App.Menu;
using Carbon.App.Menu.Browsing;
using Carbon.App.Menu.Browsing.Worlds;
using Carbon.App.Scenes.Browsing;
using Carbon.App.Scenes.Browsing.Worlds;
using Carbon.App.Scenes.Frame;
using Carbon.Graphics.Scenes.Abstractions;

namespace Carbon.App.Scenes;

/// <summary>
/// Full-width Minecraft-inspired Select World browser (ADR-064): the world list page, the form page and the page of the
/// world's rules.
/// </summary>
internal sealed class SingleplayerWorldScene : PagedMenuScene
{
    private readonly WorldListPage _list;
    private readonly LandPicturePanel _land;
    private readonly LandThumbnailTextures _lands;
    private readonly WorldFormPage _form;
    private readonly WorldRulesPage _rules;

    public SingleplayerWorldScene(MenuFlow flow)
        : base(nameof(SingleplayerWorldScene), flow, "singleplayer")
    {
        WorldDraft draft = new();
        LocalWorldList worlds = new(flow.Worlds.Store);
        _list = new WorldListPage(flow, worlds, draft, this.Show);
        LandPictureArtist artist = new(flow.Worlds.Host?.Land, () => flow.Stage.Mods.VectorArt.Value);
        _land = NewLandPanel(flow, artist);
        _lands = new LandThumbnailTextures(artist.Draw);
        _list.Lands = _lands;
        _form = new WorldFormPage(flow.Stage, worlds, draft, _list, _land, this.Show);
        _rules = new WorldRulesPage(flow.Stage, draft);
    }

    internal WorldListPage List => _list;

    internal WorldFormPage Form => _form;

    internal WorldRulesPage Rules => _rules;

    /// <inheritdoc/>
    protected override IMenuPage ListPage => _list;

    /// <inheritdoc/>
    protected override bool ReadyForCapture =>
        this.Page == _form ? !_land.Preview.IsBehind : this.Page != _list || _lands.Pictures.IsIdle;

    /// <inheritdoc/>
    public override void Load(SceneContext context)
    {
        base.Load(context);
        _land.Load(context.Device);
        _lands.Load(context.Device);
    }

    /// <inheritdoc/>
    public override void Leave(SceneContext context)
    {
        _land.Close();
        _lands.Dispose();
        base.Leave(context);
    }

    /// <inheritdoc/>
    public override void Enter(SceneContext context)
    {
        base.Enter(context);
        // A machine without a local world offers no singleplayer (ADR-221 D4).
        if (this.Flow.Worlds.Host is null)
        {
            MenuSwitch.To(context, () => new StartScene(this.Flow));
            return;
        }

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

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _land.Dispose();
            _lands.Dispose();
        }

        base.Dispose(disposing);
    }

    private static LandPicturePanel NewLandPanel(MenuFlow flow, LandPictureArtist artist)
    {
        IVectorArtLibrary? Art() => flow.Stage.Mods.VectorArt.Value;
        return new LandPicturePanel(new LandPreview(new LandPictureWorker(artist.Draw)), new LandLegend(Art));
    }
}
