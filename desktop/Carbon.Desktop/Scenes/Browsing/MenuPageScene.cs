// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Menu.Browsing;
using Carbon.Desktop.Scenes.Frame;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Scenes.Abstractions;
using Carbon.Graphics.Windowing.Input;
using Silk.NET.Input;

namespace Carbon.Desktop.Scenes.Browsing;

/// <summary>
/// A full-width screen that shows a page: the scene frames the page, hands it each frame of input and goes where the
/// page leads.
/// </summary>
internal abstract class MenuPageScene : MenuScene
{
    protected MenuPageScene(string name, MenuFlow flow, string captureName)
        : base(name, flow, captureName)
    {
    }

    /// <summary>Gets the page that shows.</summary>
    internal abstract IMenuPage Page { get; }

    /// <inheritdoc/>
    protected override MenuShape Shape => MenuShape.Bands(this.Page.BandTop, this.Page.BandInset);

    /// <inheritdoc/>
    protected override string? Header => this.Page.Title;

    /// <summary>Goes where <paramref name="step"/> leads.</summary>
    internal virtual void Take(SceneContext? context, MenuStep step)
    {
        if (step.Scene is { } create)
        {
            ArgumentNullException.ThrowIfNull(context);
            MenuSwitch.To(context, create);
        }
    }

    /// <summary>Shows the status that follows something a page did.</summary>
    protected void Show(MenuStatus status) => this.Status.Set(status.Message, status.IsError);

    /// <inheritdoc/>
    protected override RectangleF Layout(int width, int height) => this.Page.Layout(width, this.Shape.BandTop, this.Shape.BandBottom(height));

    /// <inheritdoc/>
    protected override void UpdateMenu(SceneContext context, float dt)
    {
        KeyboardSnapshot kb = context.Input.Keyboard;
        MouseSnapshot mouse = context.Input.Mouse;
        MenuFrame frame = new(
            kb,
            this.Screen.PointerPosition(in mouse),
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

    private MenuCanvas Canvas() => new(this.Skin, this.Screen.CanvasWidth, this.Screen.CanvasHeight, this.Elapsed);
}
