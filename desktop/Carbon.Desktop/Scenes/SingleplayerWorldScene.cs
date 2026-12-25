// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Menu.Browsing;
using Carbon.Desktop.Scenes.Browsing;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Scenes.Director;
using Carbon.Graphics.Windowing.Input;
using Silk.NET.Input;

namespace Carbon.Desktop.Scenes;

/// <summary>
/// Full-width Minecraft-inspired Select World browser (ADR-064): the world list page and the form page, one of them
/// at a time.
/// </summary>
internal sealed class SingleplayerWorldScene : MenuScene
{
    private readonly WorldListPage _list;
    private readonly WorldFormPage _form;
    private IMenuPage _page;

    public SingleplayerWorldScene(MenuFlow flow)
        : base(nameof(SingleplayerWorldScene), flow, "singleplayer")
    {
        WorldDraft draft = new();
        _list = new WorldListPage(flow, new LocalWorldList(flow.Worlds), draft, this.Show);
        _form = new WorldFormPage(flow, draft, _list, this.Show);
        _page = _list;
    }

    /// <summary>Gets the page that shows.</summary>
    internal IMenuPage Page => _page;

    internal WorldListPage List => _list;

    internal WorldFormPage Form => _form;

    /// <inheritdoc/>
    protected override bool UseFullWidthBandLayout => true;

    /// <inheritdoc/>
    protected override float BandTop => _page.BandTop;

    /// <inheritdoc/>
    protected override float BandBottom(int canvasHeight) => canvasHeight - 124f;

    /// <inheritdoc/>
    protected override string? Header => _page.Title;

    /// <inheritdoc/>
    public override void Enter(SceneContext context)
    {
        base.Enter(context);
        _list.Reload();
    }

    /// <inheritdoc/>
    protected override RectangleF Layout(int width, int height) => _page.Layout(width, this.BandTop, this.BandBottom(height));

    /// <inheritdoc/>
    protected override void UpdateMenu(SceneContext context, float dt)
    {
        KeyboardSnapshot kb = context.Input.Keyboard;
        MouseSnapshot mouse = context.Input.Mouse;
        MenuFrame frame = new(
            kb,
            this.PointerPosition(in mouse),
            mouse.IsButtonDown(MouseButton.Left),
            mouse.IsButtonPressed(MouseButton.Left),
            mouse.ScrollDelta.Y,
            dt,
            this.Elapsed);
        MenuStep step = _page.Update(in frame);
        this.Take(context, step);
    }

    /// <summary>Goes where <paramref name="step"/> leads.</summary>
    internal void Take(SceneContext? context, MenuStep step)
    {
        if (step.Page == MenuPageChange.Form)
        {
            _form.Load();
            _page = _form;
        }
        else if (step.Page == MenuPageChange.List)
        {
            _page = _list;
        }

        if (step.Scene is { } create)
        {
            ArgumentNullException.ThrowIfNull(context);
            ChangeTo(context, create);
        }
    }

    /// <inheritdoc/>
    protected override void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin) => _page.DrawSkins(spriteBatch, skin);

    /// <inheritdoc/>
    protected override void DrawGeometry(GeometryBatch geometry, BitmapFont font) => _page.DrawGeometry(geometry, font, this.Canvas());

    /// <inheritdoc/>
    protected override void DrawTexts(SpriteBatch spriteBatch, BitmapFont font) => _page.DrawTexts(spriteBatch, font, this.Canvas());

    /// <inheritdoc/>
    protected override void OnCharacter(char ch) => _page.AppendChar(ch);

    /// <inheritdoc/>
    protected override void OnBackspace() => _page.Backspace();

    private MenuCanvas Canvas() => new(this.Skin, this.CanvasWidth, this.CanvasHeight, this.Elapsed);

    private void Show(MenuStatus status) => this.SetStatus(status.Message, status.IsError);
}
