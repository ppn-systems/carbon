// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Input;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Hud.Settings;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Scenes.Director;
using Carbon.Graphics.Windowing.Input;
using Silk.NET.Input;
using Carbon.Desktop.Abstractions.Configuration;

namespace Carbon.Desktop.Scenes;

/// <summary>
/// Full-width Minecraft-inspired Options Hub (ADR-064): spacious 2-column category grid inside the 3-band frame
/// (Zoom, Graphics, Display &amp; Interface, Music &amp; Sounds, Controls, Language, UI Scale, Pixel Art), delegating
/// detailed pages to <see cref="SettingsModalWidget"/> and dedicated <see cref="LanguageScene"/>.
/// </summary>
internal sealed class MenuSettingsScene : MenuScene, IKeyCaptureHost
{
    private const float GridWidth = 660f;

    internal enum SettingsHubPage
    {
        Hub,
        Display,
        Audio,
        Controls,
    }

    private readonly SettingsModalWidget _widget = new();
    private readonly UiSettings _settings;
    private readonly MenuButton[] _hubButtons;
    private readonly MenuButton _doneButton = new(GameText.Get("settings.done"), MenuButtonStyle.Primary);

    private SettingsHubPage _view = SettingsHubPage.Hub;
    private int _hubFocus = -1;
    private int _pageFocus = -1;
    private string _activeLanguage;
    private int _draggedAudioSlider = -1;
    private bool _audioDragDirty;
    private Vector2? _hoverPos;

    bool IKeyCaptureHost.IsCapturingKey => _widget.IsCapturingKey;

    public MenuSettingsScene(MenuFlow flow, UiSettings? settings = null)
        : base(nameof(MenuSettingsScene), flow, "options")
    {
        _settings = settings ?? UiSettings.LoadOrDefault();
        _activeLanguage = GameText.Current.Language;
        _hubButtons =
        [
            new(string.Empty, MenuButtonStyle.Secondary),
            new(string.Empty, MenuButtonStyle.Secondary),
            new(GameText.Get("options.display_interface"), MenuButtonStyle.Secondary),
            new(GameText.Get("options.music_sounds"), MenuButtonStyle.Secondary),
            new(GameText.Get("options.controls"), MenuButtonStyle.Secondary),
            new(GameText.Get("options.language"), MenuButtonStyle.Secondary),
            new(string.Empty, MenuButtonStyle.Secondary),
            new(string.Empty, MenuButtonStyle.Secondary),
            new(GameText.Get("options.mods"), MenuButtonStyle.Secondary),
        ];

        if (flow.Audio is { } audio)
        {
            _widget.AudioDevices = audio.OutputDevices;
        }

        this.RefreshHubLabels();
    }

    private SettingsModalContext ModalContext => new(Window: this.Flow.Window);

    /// <summary>Gets the active hub or sub-page view (tests).</summary>
    internal SettingsHubPage ActiveView => _view;

    /// <summary>Gets the active <see cref="SettingsPage"/> on the embedded widget (tests).</summary>
    internal SettingsPage CurrentPage => _widget.CurrentPage;

    /// <summary>Gets the focused hub button, the button count for Done, or -1 before any key (tests).</summary>
    internal int HubFocus => _hubFocus;

    /// <summary>Gets the focused row of a sub-page, or -1 before any key (tests).</summary>
    internal int PageFocus => _pageFocus;

    /// <summary>Gets bounds of hub button <paramref name="index"/> (0..7) for testing.</summary>
    internal RectangleF HubButtonBounds(int index) => _hubButtons[index].Bounds;

    /// <inheritdoc/>
    protected override bool UseFullWidthBandLayout => true;

    /// <inheritdoc/>
    protected override float BandTop => 76f;

    /// <inheritdoc/>
    protected override float BandBottom(int canvasHeight) => canvasHeight - 98f;

    /// <inheritdoc/>
    protected override string? Header => GameText.Get(_view switch
    {
        SettingsHubPage.Display => "options.display_interface",
        SettingsHubPage.Audio => "settings.audio_title",
        SettingsHubPage.Controls => "settings.controls_title",
        SettingsHubPage.Hub or _ => "settings.title",
    });

    /// <inheritdoc/>
    protected override string? FooterHint => null;

    /// <inheritdoc/>
    public override void Enter(SceneContext context)
    {
        base.Enter(context);
        this.AttachSounds(_doneButton);
        for (int i = 0; i < _hubButtons.Length; i++)
        {
            this.AttachSounds(_hubButtons[i]);
        }

        this.RefreshHubLabels();
    }

    /// <summary>Switches directly to a view or sub-page (tests).</summary>
    internal void SelectHubView(SettingsHubPage view)
    {
        _view = view;
        _pageFocus = -1;
        switch (view)
        {
            case SettingsHubPage.Display:
                _widget.SelectTab(SettingsPage.Options);
                break;
            case SettingsHubPage.Audio:
                _widget.SelectTab(SettingsPage.Audio);
                break;
            case SettingsHubPage.Controls:
                _widget.SelectTab(SettingsPage.Controls);
                break;
            case SettingsHubPage.Hub:
            default:
                _widget.SelectTab(SettingsPage.Options);
                break;
        }
    }

    /// <inheritdoc/>
    protected override RectangleF Layout(int width, int height)
    {
        float bandTop = this.BandTop;
        float bandBottom = this.BandBottom(height);
        if (_view != SettingsHubPage.Hub)
        {
            (float ox, float oy, float w, float h) = SettingsModalLayout.Frame(_widget.CurrentPage, width, height);
            return new RectangleF(ox, oy, w, h);
        }

        float gx = MathF.Floor((width - GridWidth) * 0.5f);
        const float colGap = 20f;
        float colW = MathF.Floor((GridWidth - colGap) * 0.5f);
        const float btnH = 44f;
        const float rowGap = 14f;

        float y = bandTop + 56f;
        _hubButtons[0].Bounds = new RectangleF(gx, y, colW, btnH);
        _hubButtons[1].Bounds = new RectangleF(gx + colW + colGap, y, GridWidth - colW - colGap, btnH);

        y += btnH + 34f;
        for (int row = 0; row < 3; row++)
        {
            float rowY = y + (row * (btnH + rowGap));
            int leftIdx = 2 + (row * 2);
            _hubButtons[leftIdx].Bounds = new RectangleF(gx, rowY, colW, btnH);
            _hubButtons[leftIdx + 1].Bounds = new RectangleF(gx + colW + colGap, rowY, GridWidth - colW - colGap, btnH);
        }

        _hubButtons[8].Bounds = new RectangleF(gx, y + (3 * (btnH + rowGap)), GridWidth, btnH);

        float doneW = 260f;
        _doneButton.Bounds = new RectangleF(MathF.Floor((width - doneW) * 0.5f), bandBottom + 18f, doneW, 40f);
        return new RectangleF(gx, bandTop, GridWidth, _doneButton.Bounds.Bottom - bandTop);
    }

    /// <inheritdoc/>
    protected override void UpdateMenu(SceneContext context, float dt)
    {
        KeyboardSnapshot kb = context.Input.Keyboard;
        MouseSnapshot mouse = context.Input.Mouse;
        bool leftDown = mouse.IsButtonDown(MouseButton.Left);
        bool leftPressed = mouse.IsButtonPressed(MouseButton.Left);
        Vector2 mousePos = this.PointerPosition(in mouse);
        _hoverPos = mousePos;

        if (_view == SettingsHubPage.Hub)
        {
            this.UpdateHub(context, kb, mousePos, leftDown, leftPressed, dt);
            return;
        }

        // A row waiting for a key takes the whole frame: Escape cancels it, Tab and Enter can be bound.
        if (_widget.PollKeyCapture(in kb, in mouse, _settings, mousePos, this.CanvasWidth, this.CanvasHeight, inWorld: false))
        {
            return;
        }

        if (kb.IsKeyPressed(Key.Escape))
        {
            this.SelectHubView(SettingsHubPage.Hub);
            return;
        }

        if (this.UpdatePageFocus(kb))
        {
            return;
        }

        if (!leftDown)
        {
            if (_draggedAudioSlider >= 0)
            {
                if (_audioDragDirty)
                {
                    _settings.Save();
                    _audioDragDirty = false;
                }

                _draggedAudioSlider = -1;
            }
        }

        if (leftPressed)
        {
            if (_widget.CurrentPage == SettingsPage.Audio)
            {
                int slider = _widget.HitAudioSlider(mousePos, this.CanvasWidth, this.CanvasHeight);
                if (slider >= 0)
                {
                    _draggedAudioSlider = slider;
                    if (_widget.UpdateAudioSlider(slider, mousePos, _settings, this.CanvasWidth, this.CanvasHeight))
                    {
                        _audioDragDirty = true;
                        this.ApplyChangedSettings();
                    }

                    return;
                }
            }

            this.ClickPage(mousePos);
            return;
        }

        if (_draggedAudioSlider >= 0 && leftDown && _widget.CurrentPage == SettingsPage.Audio &&
            _widget.UpdateAudioSlider(_draggedAudioSlider, mousePos, _settings, this.CanvasWidth, this.CanvasHeight))
        {
            _audioDragDirty = true;
            this.ApplyChangedSettings();
        }
    }

    private void ClickPage(Vector2 mousePos)
    {
        SettingsModalAction act = _widget.HandleClick(mousePos, _settings, this.CanvasWidth, this.CanvasHeight, this.ModalContext);
        if (_widget.CurrentPage == SettingsPage.Menu)
        {
            this.SelectHubView(SettingsHubPage.Hub);
            return;
        }

        if (act != SettingsModalAction.None)
        {
            this.ApplyChangedSettings();
        }
    }

    // Tab and the arrows walk the rows of a sub-page; Enter or Space clicks the focused one, Left and Right move a slider.
    private bool UpdatePageFocus(KeyboardSnapshot kb)
    {
        int step = FocusStep(kb);
        if (step != 0)
        {
            int count = _widget.FocusCount;
            _pageFocus = _pageFocus < 0 ? (step > 0 ? 0 : count - 1) : (_pageFocus + step + count) % count;
            return true;
        }

        if (_pageFocus < 0)
        {
            return false;
        }

        if (_widget.IsSliderStop(_pageFocus))
        {
            int notch = kb.IsKeyPressed(Key.Left) ? -1 : kb.IsKeyPressed(Key.Right) ? 1 : 0;
            if (notch == 0 || !_widget.StepAudioSlider(_pageFocus, notch, _settings))
            {
                return false;
            }

            _settings.Save();
            this.ApplyChangedSettings();
            return true;
        }

        if (!IsActivate(kb))
        {
            return false;
        }

        RectangleF row = _widget.FocusRect(_pageFocus, this.CanvasWidth, this.CanvasHeight);
        this.ClickPage(new Vector2(row.X + (row.Width * 0.5f), row.Y + (row.Height * 0.5f)));
        return true;
    }

    private static int FocusStep(KeyboardSnapshot kb)
    {
        bool shift = kb.IsKeyDown(Key.ShiftLeft) || kb.IsKeyDown(Key.ShiftRight);
        if (kb.IsKeyPressed(Key.Tab))
        {
            return shift ? -1 : 1;
        }

        return kb.IsKeyPressed(Key.Down) ? 1 : kb.IsKeyPressed(Key.Up) ? -1 : 0;
    }

    private static bool IsActivate(KeyboardSnapshot kb) =>
        kb.IsKeyPressed(Key.Enter) || kb.IsKeyPressed(Key.KeypadEnter) || kb.IsKeyPressed(Key.Space);

    private void UpdateHub(SceneContext context, KeyboardSnapshot kb, Vector2 mousePos, bool leftDown, bool leftPressed, float dt)
    {
        int step = FocusStep(kb);
        if (step != 0)
        {
            int count = _hubButtons.Length + 1;
            _hubFocus = _hubFocus < 0 ? (step > 0 ? 0 : count - 1) : (_hubFocus + step + count) % count;
        }

        bool activate = IsActivate(kb);
        _doneButton.IsFocused = _hubFocus == _hubButtons.Length;
        for (int i = 0; i < _hubButtons.Length; i++)
        {
            _hubButtons[i].IsFocused = _hubFocus == i;
        }

        bool done = _doneButton.Update(mousePos, leftDown, leftPressed, dt);
        if (kb.IsKeyPressed(Key.Escape) || done || (activate && _doneButton.IsFocused))
        {
            ChangeTo(context, () => new StartScene(this.Flow));
            return;
        }

        for (int i = 0; i < _hubButtons.Length; i++)
        {
            bool clicked = _hubButtons[i].Update(mousePos, leftDown, leftPressed, dt);
            if (!clicked && !(activate && _hubFocus == i))
            {
                continue;
            }

            switch (i)
            {
                case 0:
                    _settings.CycleCameraZoom();
                    _settings.Save();
                    this.ApplyChangedSettings();
                    return;
                case 1:
                    _settings.CycleGraphicsQuality();
                    _settings.Save();
                    this.ApplyChangedSettings();
                    return;
                case 2:
                    this.SelectHubView(SettingsHubPage.Display);
                    return;
                case 3:
                    this.SelectHubView(SettingsHubPage.Audio);
                    return;
                case 4:
                    this.SelectHubView(SettingsHubPage.Controls);
                    return;
                case 5:
                    ChangeTo(context, () => new LanguageScene(this.Flow, () => new MenuSettingsScene(this.Flow, _settings), _settings));
                    return;
                case 6:
                    _settings.CycleUiScale();
                    _settings.Save();
                    this.ApplyChangedSettings();
                    return;
                case 7:
                    _settings.TogglePixelArt();
                    _settings.Save();
                    this.ApplyChangedSettings();
                    return;
                case 8:
                    ChangeTo(context, () => new ModsScene(this.Flow, () => new MenuSettingsScene(this.Flow, _settings), _settings));
                    return;
                default:
                    break;
            }
        }
    }

    /// <inheritdoc/>
    protected override void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        if (_view != SettingsHubPage.Hub)
        {
            _widget.DrawSkin(spriteBatch, skin, _settings, this.CanvasWidth, this.CanvasHeight, _hoverPos, this.ModalContext);
            return;
        }

        for (int i = 0; i < _hubButtons.Length; i++)
        {
            _hubButtons[i].DrawSkin(spriteBatch, skin);
        }

        _doneButton.DrawSkin(spriteBatch, skin);
    }

    /// <inheritdoc/>
    protected override void DrawGeometry(GeometryBatch geometry, BitmapFont font)
    {
        if (_view != SettingsHubPage.Hub)
        {
            if (_pageFocus >= 0)
            {
                RectangleF row = _widget.FocusRect(_pageFocus, this.CanvasWidth, this.CanvasHeight);
                MenuButton.DrawFocusRing(geometry, in row, this.Elapsed);
            }

            return;
        }

        for (int i = 0; i < _hubButtons.Length; i++)
        {
            _hubButtons[i].DrawOverlay(geometry);
        }

        _doneButton.DrawOverlay(geometry);
    }

    /// <inheritdoc/>
    protected override void DrawTexts(SpriteBatch spriteBatch, BitmapFont font)
    {
        if (_view != SettingsHubPage.Hub)
        {
            _widget.DrawText(spriteBatch, font, _settings, this.CanvasWidth, this.CanvasHeight, this.ModalContext, showTitle: false);
            return;
        }

        for (int i = 0; i < _hubButtons.Length; i++)
        {
            _hubButtons[i].DrawText(spriteBatch, font);
        }

        _doneButton.DrawText(spriteBatch, font);
    }

    private void RefreshHubLabels()
    {
        string uiScaleText = GameText.Get(SettingsOptionLabels.UiScaleLabelKey(_settings.UiScaleChoice));
        string pixelArtText = SettingsOptionLabels.ToggleOnOffText(_settings.PixelArtMode);

        GraphicsQuality quality = _settings.GraphicsQuality ?? _settings.EffectiveGraphicsQuality;
        _hubButtons[0].Text = GameText.Format("options.zoom_tile", new TextArg("value", GameText.Get(SettingsOptionLabels.ZoomLabelKey(_settings.CameraZoomPreset))));
        _hubButtons[1].Text = GameText.Format("options.graphics_tile", new TextArg("value", GameText.Get(SettingsOptionLabels.GraphicsQualityLabelKey(quality))));
        _hubButtons[2].Text = GameText.Get("options.display_interface");
        _hubButtons[3].Text = GameText.Get("options.music_sounds");
        _hubButtons[4].Text = GameText.Get("options.controls");
        _hubButtons[5].Text = GameText.Get("options.language");
        _hubButtons[6].Text = GameText.Format("options.ui_scale_tile", new TextArg("value", uiScaleText));
        _hubButtons[7].Text = GameText.Format("options.pixel_art_tile", new TextArg("value", pixelArtText));
        _hubButtons[8].Text = GameText.Get("options.mods");
        _doneButton.Text = GameText.Get("settings.done");
    }

    private void ApplyChangedSettings()
    {
        this.Flow.RefreshBackdrop(_settings);
        this.Flow.Ui.Choice = _settings.UiScaleChoice;
        this.Flow.Audio?.Apply(_settings);
        if (!string.Equals(_activeLanguage, GameText.Current.Language, StringComparison.Ordinal))
        {
            _activeLanguage = GameText.Current.Language;
            this.Flow.Ui.ResetFonts();
        }

        this.RefreshHubLabels();
    }
}
