// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Settings;
using Carbon.Desktop.Input;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Scenes.Base;
using Carbon.Graphics.Scenes.Director;
using Carbon.Graphics.Windowing.Input;
using Silk.NET.Input;

namespace Carbon.Desktop.Scenes;

/// <summary>
/// The menu's settings screen (ADR-064): the hub of tiles (<see cref="SettingsHub"/>), and over it the Options, Audio and
/// Controls pages of <see cref="SettingsModalWidget"/>. <see cref="SettingsPage.Menu"/> stands for the hub.
/// </summary>
internal sealed class MenuSettingsScene : MenuScene, IKeyCaptureHost
{
    private readonly SettingsModalWidget _widget;
    private readonly SettingsHub _hub;
    private readonly SettingsPageKeys _keys;
    private SceneContext? _context;
    private Vector2? _hoverPos;

    public MenuSettingsScene(MenuFlow flow)
        : base(nameof(MenuSettingsScene), flow, "options")
    {
        _widget = new SettingsModalWidget(flow.Files.Settings);
        _widget.Display.Context = this.ModalContext;
        if (flow.Audio is { } audio)
        {
            _widget.Audio.Devices = audio.OutputDevices;
        }

        _keys = new SettingsPageKeys(_widget);
        _hub = new SettingsHub(
            _widget.Display,
            this.SelectHubView,
            () => this.Show(() => new LanguageScene(this.Flow, () => new MenuSettingsScene(this.Flow))),
            () => this.Show(() => new ModsScene(this.Flow, () => new MenuSettingsScene(this.Flow))));
        _hub.Refresh();
    }

    bool IKeyCaptureHost.IsCapturingKey => _widget.Controls.Capturing is not null;

    /// <summary>Gets the open page; <see cref="SettingsPage.Menu"/> for the hub.</summary>
    internal SettingsPage CurrentPage => _widget.CurrentPage;

    /// <summary>Gets the focused hub tile, the tile count for Done, or -1 before any key (tests).</summary>
    internal int HubFocus => _hub.Focus;

    /// <summary>Gets the focused row of a page, or -1 before any key (tests).</summary>
    internal int PageFocus => _keys.Focus;

    /// <summary>Gets bounds of hub tile <paramref name="index"/> (tests).</summary>
    internal RectangleF HubButtonBounds(int index) => _hub.Bounds(index);

    /// <inheritdoc/>
    protected override void OnEditingKey(EditingKeyPress press)
    {
        if (!this.OnHub)
        {
            _keys.Press(press.Key);
        }

        base.OnEditingKey(press);
    }

    /// <inheritdoc/>
    protected override bool UseFullWidthBandLayout => true;

    /// <inheritdoc/>
    protected override float BandTop => 76f;

    /// <inheritdoc/>
    protected override float BandBottom(int canvasHeight) => canvasHeight - 98f;

    /// <inheritdoc/>
    protected override string? Header => GameText.Get(this.OnHub ? "settings.title"
        : _widget.CurrentPage == SettingsPage.Options ? "options.display_interface"
        : _widget.Open.HeadingKey);

    /// <inheritdoc/>
    protected override string? FooterHint => null;

    private SettingsModalContext ModalContext => new(Window: this.Flow.Window);

    private bool OnHub => _widget.CurrentPage == SettingsPage.Menu;

    /// <inheritdoc/>
    public override void Enter(SceneContext context)
    {
        base.Enter(context);
        _hub.AttachSounds(button => this.AttachSounds(button));
        _hub.Refresh();
    }

    /// <inheritdoc/>
    public override void Leave(SceneContext context)
    {
        _widget.Audio.Release();
        base.Leave(context);
    }

    /// <summary>Opens a page, or the hub.</summary>
    internal void SelectHubView(SettingsPage page)
    {
        _keys.Clear();
        _widget.SelectTab(page);
        _hub.Refresh();
    }

    /// <inheritdoc/>
    protected override RectangleF Layout(int width, int height) => this.OnHub
        ? _hub.Layout(width, this.BandTop, this.BandBottom(height))
        : _widget.Open.Panel(width, height);

    /// <inheritdoc/>
    protected override void UpdateMenu(SceneContext context, float dt)
    {
        _context = context;
        KeyboardSnapshot kb = context.Input.Keyboard;
        MouseSnapshot mouse = context.Input.Mouse;
        bool leftDown = mouse.IsButtonDown(MouseButton.Left);
        bool leftPressed = mouse.IsButtonPressed(MouseButton.Left);
        Vector2 mousePos = this.PointerPosition(in mouse);
        _hoverPos = mousePos;
        _widget.Display.Context = this.ModalContext;

        if (this.OnHub)
        {
            bool done = _hub.Update(mousePos, leftDown, leftPressed, SettingsPageKeys.Step(kb), SettingsPageKeys.IsActivate(kb), dt);
            if (done || (this.OnHub && kb.IsKeyPressed(Key.Escape)))
            {
                this.Show(() => new StartScene(this.Flow));
            }

            return;
        }

        // A row waiting for a key takes the whole frame: Escape cancels it, Tab and Enter can be bound.
        if (_widget.Controls.Poll(in kb, in mouse, mousePos, this.CanvasWidth, this.CanvasHeight, inWorld: false))
        {
            return;
        }

        if (kb.IsKeyPressed(Key.Escape))
        {
            this.SelectHubView(SettingsPage.Menu);
            return;
        }

        if (_keys.Take(kb, out int activated))
        {
            if (activated >= 0)
            {
                RectangleF row = _widget.FocusRect(activated, this.CanvasWidth, this.CanvasHeight);
                this.ClickPage(new Vector2(row.X + (row.Width * 0.5f), row.Y + (row.Height * 0.5f)));
            }

            return;
        }

        if (leftPressed)
        {
            this.ClickPage(mousePos);
        }
        else
        {
            _widget.Audio.Hold(mousePos, leftDown, this.CanvasWidth, this.CanvasHeight);
        }
    }

    /// <inheritdoc/>
    protected override void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        if (this.OnHub)
        {
            _hub.DrawSkin(spriteBatch, skin);
        }
        else
        {
            _widget.DrawSkin(spriteBatch, skin, this.CanvasWidth, this.CanvasHeight, _hoverPos, this.ModalContext);
        }
    }

    /// <inheritdoc/>
    protected override void DrawGeometry(GeometryBatch geometry, BitmapFont font)
    {
        if (this.OnHub)
        {
            _hub.DrawGeometry(geometry);
        }
        else if (_keys.Focus >= 0)
        {
            RectangleF row = _widget.FocusRect(_keys.Focus, this.CanvasWidth, this.CanvasHeight);
            MenuButton.DrawFocusRing(geometry, in row, this.Elapsed);
        }
    }

    /// <inheritdoc/>
    protected override void DrawTexts(SpriteBatch spriteBatch, BitmapFont font)
    {
        if (this.OnHub)
        {
            _hub.DrawText(spriteBatch, font);
        }
        else
        {
            _widget.DrawText(spriteBatch, font, this.CanvasWidth, this.CanvasHeight, this.ModalContext, showTitle: false);
        }
    }

    // Done, or the cross, leaves the page for the hub.
    private void ClickPage(Vector2 mousePos)
    {
        _ = _widget.HandleClick(mousePos, this.CanvasWidth, this.CanvasHeight, this.ModalContext);
        if (this.OnHub)
        {
            this.SelectHubView(SettingsPage.Menu);
        }
    }

    private void Show(System.Func<GameScene> scene)
    {
        if (_context is { } context)
        {
            ChangeTo(context, scene);
        }
    }
}
