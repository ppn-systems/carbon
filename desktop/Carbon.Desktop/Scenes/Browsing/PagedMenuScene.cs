// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Menu.Browsing;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Scenes.Director;
using Carbon.Graphics.Windowing.Input;
using Silk.NET.Input;

namespace Carbon.Desktop.Scenes.Browsing;

/// <summary>
/// A full-width screen of pages, a list and a form, one of them at a time: the scene hands the frame to the page and
/// goes where the page leads.
/// </summary>
internal abstract class PagedMenuScene : MenuScene
{
    private IMenuPage? _shown;

    protected PagedMenuScene(string name, MenuFlow flow, string captureName)
        : base(name, flow, captureName)
    {
    }

    /// <summary>Gets the page that shows; the list until a step leads to the form.</summary>
    internal IMenuPage Page => _shown ?? this.ListPage;

    /// <summary>Gets the page the screen opens on.</summary>
    protected abstract IMenuPage ListPage { get; }

    /// <inheritdoc/>
    protected override bool UseFullWidthBandLayout => true;

    /// <inheritdoc/>
    protected override float BandTop => this.Page.BandTop;

    /// <inheritdoc/>
    protected override float BandBottom(int canvasHeight) => canvasHeight - 124f;

    /// <inheritdoc/>
    protected override string? Header => this.Page.Title;

    /// <summary>Fills the form with what it is for and returns it.</summary>
    protected abstract IMenuPage LoadForm();

    /// <summary>Goes where <paramref name="step"/> leads.</summary>
    internal void Take(SceneContext? context, MenuStep step)
    {
        if (step.Page == MenuPageChange.Form)
        {
            _shown = this.LoadForm();
        }
        else if (step.Page == MenuPageChange.List)
        {
            _shown = null;
        }

        if (step.Scene is { } create)
        {
            ArgumentNullException.ThrowIfNull(context);
            ChangeTo(context, create);
        }
    }

    /// <summary>Shows the status that follows something a page did.</summary>
    protected void Show(MenuStatus status) => this.SetStatus(status.Message, status.IsError);

    /// <inheritdoc/>
    protected override RectangleF Layout(int width, int height) => this.Page.Layout(width, this.BandTop, this.BandBottom(height));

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
        this.Take(context, this.Page.Update(in frame));
    }

    /// <inheritdoc/>
    protected override void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin) => this.Page.DrawSkins(spriteBatch, skin);

    /// <inheritdoc/>
    protected override void DrawGeometry(GeometryBatch geometry, BitmapFont font) => this.Page.DrawGeometry(geometry, font, this.Canvas());

    /// <inheritdoc/>
    protected override void DrawTexts(SpriteBatch spriteBatch, BitmapFont font) => this.Page.DrawTexts(spriteBatch, font, this.Canvas());

    /// <inheritdoc/>
    protected override void OnCharacter(char ch) => this.Page.AppendChar(ch);

    /// <inheritdoc/>
    protected override void OnBackspace() => this.Page.Backspace();

    private MenuCanvas Canvas() => new(this.Skin, this.CanvasWidth, this.CanvasHeight, this.Elapsed);
}
