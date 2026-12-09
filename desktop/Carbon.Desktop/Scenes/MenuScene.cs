// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Configuration.Modding.Assets;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.CaptureHooks;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Ui.Menu.Forms;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.Scenes.Base;
using Carbon.Graphics.Scenes.Director;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Graphics.Windowing.Input;
using Silk.NET.Input;
using Silk.NET.OpenGL;
using Carbon.Desktop.Ui.Menu;

namespace Carbon.Desktop.Scenes;

/// <summary>
/// Shared frame of the account menus (start, login, register, server; ADR-037): animated backdrop, title, one
/// nine-slice window, typed-text routing, backspace repeat and a status line.
/// </summary>
internal abstract class MenuScene : GameScene
{
    /// <summary>
    /// <c>CARBON_UI_PREVIEW</c> value that opens the login or register form with sample input showing inline errors, the
    /// caps-lock warning and the strength meter (screenshots only; nothing is sent).
    /// </summary>
    public const string FormFeedbackPreview = "form-feedback";

    private readonly IMenuSceneCapture? _capture;
    private readonly MenuTransition _transition;
    private readonly CachedText _modSyncText = new();
    private IInputState? _boundInput;
    private float _backspaceHoldTime;
    private float _backspaceRepeatTime;
    private bool _shiftDown;

    protected MenuScene(string name, MenuFlow flow, string captureName)
        : base(name)
    {
        this.Flow = flow ?? throw new ArgumentNullException(nameof(flow));
        _capture = flow.Capture?.CreateMenuCapture(captureName);
        _transition = new MenuTransition(flow.Options.MenuMotion);
    }

    protected MenuFlow Flow { get; }

    protected BitmapFont? Font => this.Flow.Ui.Fonts?.Font;

    /// <summary>
    /// Gets the screen pixels per layout unit (docs/art/menu-ui.md rule 21): layouts work on a canvas of the window size
    /// divided by this, so the 1280×720 design fills a 1080p window at 1.5.
    /// </summary>
    internal float UiScale => this.Flow.Ui.Scale;

    /// <summary>Gets the menu window rectangle from the last layout, in canvas units (tests check it fits).</summary>
    internal RectangleF PanelBounds { get; private set; }

    /// <summary>Gets the font cache (tests check a steady frame never re-bakes).</summary>
    internal ScaledFontCache? Fonts => this.Flow.Ui.Fonts;

    protected NineSliceUiSkin? Skin { get; private set; }

    protected GeometryBatch? Geometry { get; private set; }

    protected float Elapsed { get; private set; }

    protected string StatusMessage { get; set; } = string.Empty;

    /// <summary>Gets the status text shown on the panel banner (tests).</summary>
    internal string CurrentStatusMessage => this.StatusMessage;

    protected bool StatusIsError { get; set; }

    /// <summary>Gets whether the panel draws an opaque 9-slice window behind controls.</summary>
    protected virtual bool ShowCardWindow => !this.UseFullWidthBandLayout;

    /// <summary>Gets whether the top display title block (<c>CARBON</c>) renders behind this screen.</summary>
    protected virtual bool ShowGlobalTitle => !this.UseFullWidthBandLayout;

    /// <summary>Gets whether the title subtitle uses the per-launch randomized Minecraft-style splash text.</summary>
    protected virtual bool UseRandomSplashSubtitle => false;

    /// <summary>Gets an optional full-canvas veil drawn over the animated backdrop when <see cref="UseFullWidthBandLayout"/> is false.</summary>
    protected virtual ColorRgba BackdropScrim => default;

    /// <summary>Gets whether this screen uses the spacious full-viewport-width 3-band layout (header, dark middle band, footer).</summary>
    protected virtual bool UseFullWidthBandLayout => false;

    /// <summary>Gets the top Y coordinate of the middle band when <see cref="UseFullWidthBandLayout"/> is enabled.</summary>
    protected virtual float BandTop => 76f;

    /// <summary>Gets the bottom Y coordinate of the middle band when <see cref="UseFullWidthBandLayout"/> is enabled.</summary>
    protected virtual float BandBottom(int canvasHeight) => canvasHeight - 122f;

    /// <summary>Gets the caps-lock state inferred from typed letters (password fields warn with it).</summary>
    protected CapsLockTracker CapsLock { get; } = new();

    /// <summary>Gets or sets whether this scene is handing over to the world (its <c>Leave</c> frees the backdrop's meshes).</summary>
    protected bool EnteringWorld { get; set; }

    /// <summary>Gets whether the form-feedback screenshot preview is on.</summary>
    protected bool IsFormFeedbackPreview => string.Equals(this.Flow.Options.UiPreview, FormFeedbackPreview, StringComparison.Ordinal);

    /// <summary>Gets the keyboard hint shown in the footer bar, or <see langword="null"/> for none.</summary>
    protected virtual string? FooterHint => null;

    /// <summary>Gets the panel's entrance (tests read its progress).</summary>
    internal MenuTransition Transition => _transition;

    /// <summary>Gets the panel heading drawn centred over a divider, or <see langword="null"/> for none.</summary>
    protected virtual string? Header => null;

    /// <summary>Gets a value indicating whether the screen shows its final content (for screenshot capture).</summary>
    protected virtual bool ReadyForCapture => true;

    /// <inheritdoc/>
    public override void Load(SceneContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        base.Load(context);
        this.Geometry = new GeometryBatch(context.Device);
        this.Skin = NineSliceUiSkin.Load(context.Device);
        IGraphicsDevice device = context.Device;
        this.UseFonts(() => new ScaledFontCache(scale => GameFontLoader.LoadFontSet(device, locale: null, scale)), context.WindowWidth, context.WindowHeight);
    }

    /// <inheritdoc/>
    public override void Enter(SceneContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        base.Enter(context);
        this.DetachInput();
        _boundInput = context.Input;
        _boundInput.CharacterReceived += this.ReceiveCharacter;
        _transition.Restart();
        this.Flow.Backdrop.Resume();
        this.Flow.PlayMenuMusic();
    }

    /// <summary>Gives <paramref name="buttons"/> the hover/click sounds (ADR-057).</summary>
    /// <param name="buttons">Buttons of this screen.</param>
    protected void AttachSounds(params ReadOnlySpan<MenuButton?> buttons)
    {
        foreach (MenuButton? button in buttons)
        {
            button?.Sounds = this.Flow.Audio;
        }
    }

    /// <inheritdoc/>
    public override void Leave(SceneContext context)
    {
        this.DetachInput();
        this.Flow.Backdrop.Pause();
        if (this.EnteringWorld)
        {
            // No menu draws the backdrop again until the player comes back; free its meshes for the world.
            this.Flow.Backdrop.ReleaseGpu();
        }

        base.Leave(context);
    }

    /// <inheritdoc/>
    public override void Update(SceneContext context, double dt)
    {
        ArgumentNullException.ThrowIfNull(context);
        base.Update(context, dt);
        _ = this.Flow.PollModAssetRefresh();
        this.Elapsed += (float)dt;
        _transition.Advance((float)dt);
        this.Flow.Backdrop.Advance((float)dt);
        if (this.Flow.Ui.NeedsFontReload)
        {
            IGraphicsDevice device = context.Device;
            this.UseFonts(() => new ScaledFontCache(scale => GameFontLoader.LoadFontSet(device, locale: null, scale)), context.WindowWidth, context.WindowHeight);
        }

        this.ApplyScale(context.WindowWidth, context.WindowHeight);
        this.PanelBounds = this.Layout(this.CanvasWidth, this.CanvasHeight);
        KeyboardSnapshot kb = context.Input.Keyboard;
        _shiftDown = kb.IsKeyDown(Key.ShiftLeft) || kb.IsKeyDown(Key.ShiftRight);
        if (kb.IsKeyPressed(Key.CapsLock))
        {
            this.CapsLock.ObserveCapsLockKey();
        }

        this.HandleBackspaceRepeat(kb, (float)dt);
        this.UpdateMenu(context, (float)dt);
    }

    /// <inheritdoc/>
    public override void Render(SceneContext context, SpriteBatch spriteBatch, double dt)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(spriteBatch);
        int width = context.WindowWidth;
        int height = context.WindowHeight;
        if (width <= 0 || height <= 0 || this.Geometry is not { } geometry || this.Skin is not { } skin)
        {
            return;
        }

        this.ApplyScale(width, height);
        if (this.Font is not { } font)
        {
            return;
        }

        context.Device.SetClearColor(new Vector4(0.04f, 0.06f, 0.11f, 1f));
        context.Device.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);

        RectangleF card = this.Layout(this.CanvasWidth, this.CanvasHeight);
        this.PanelBounds = card;
        float uiScale = this.UiScale;
        Matrix4x4 proj = ScreenProjection.TopLeft(width / uiScale, height / uiScale);
        int canvasWidth = this.CanvasWidth;
        int canvasHeight = this.CanvasHeight;

        // The panel slides in while the backdrop, title and footer stay put (docs/art/menu-ui.md rule 16).
        Matrix4x4 panel = Matrix4x4.CreateTranslation(0f, _transition.Offset, 0f) * proj;
        float bandTop = this.BandTop;
        float bandBottom = this.BandBottom(canvasHeight);
        RectangleF statusPill = this.UseFullWidthBandLayout
            ? new RectangleF(MathF.Floor((canvasWidth - 620f) * 0.5f), bandBottom - 36f, 620f, 28f)
            : new RectangleF(card.X + 28f, card.Bottom - 46f, card.Width - 56f, 30f);
        bool showStatus = this.StatusMessage.Length > 0;

        bool mergeOverlay = this.UseFullWidthBandLayout || this.BackdropScrim.A > 0;
        this.Flow.Backdrop.Render(context.Device, geometry, width, height, endBatch: !mergeOverlay);

        if (this.UseFullWidthBandLayout)
        {
            float pxBandTop = bandTop * uiScale;
            float pxBandBottom = bandBottom * uiScale;
            float dividerPx = MathF.Max(1f, uiScale);
            geometry.FillRectangle(new RectangleF(0f, 0f, width, pxBandTop), new ColorRgba(6, 10, 18, 128));
            geometry.FillRectangle(new RectangleF(0f, pxBandTop, width, MathF.Max(0f, pxBandBottom - pxBandTop)), new ColorRgba(8, 12, 20, 192));
            geometry.FillRectangle(new RectangleF(0f, pxBandBottom, width, MathF.Max(0f, height - pxBandBottom)), new ColorRgba(6, 10, 18, 138));
            geometry.FillRectangle(new RectangleF(0f, pxBandTop, width, dividerPx), MenuPalette.Divider);
            geometry.FillRectangle(new RectangleF(0f, pxBandBottom - dividerPx, width, dividerPx), MenuPalette.Divider);
            geometry.End();
        }
        else if (this.BackdropScrim.A > 0)
        {
            geometry.FillRectangle(new RectangleF(0f, 0f, width, height), this.BackdropScrim);
            geometry.End();
        }

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: panel);
        if (this.ShowCardWindow)
        {
            skin.DrawWindow(spriteBatch, in card, UiPalette.BorderOuter, bodyAlpha: 242);
        }

        this.DrawSkins(spriteBatch, skin);
        if (showStatus)
        {
            skin.DrawInset(spriteBatch, in statusPill, UiPalette.SlotFill, this.StatusIsError ? UiPalette.DangerBorder : UiPalette.BorderSubtle);
        }

        spriteBatch.End();

        geometry.Begin(panel);
        if (!this.UseFullWidthBandLayout && this.Header is not null)
        {
            float cx = card.X + (card.Width * 0.5f);
            float dividerY = card.Y + 54f;
            geometry.FillRectangle(new RectangleF(card.X + 28f, dividerY, card.Width - 56f, 1f), MenuPalette.Divider);
            MenuIcons.DrawDiamond(geometry, new Vector2(cx, dividerY + 0.5f), 4f, UiPalette.BorderActive);
        }

        this.DrawGeometry(geometry, font);
        geometry.End();

        bool sameTextTransform = MathF.Abs(_transition.Offset) < 0.001f;
        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: proj);
        ColorRgba black = UiPalette.TextOutline;
        if (this.ShowGlobalTitle)
        {
            BitmapFont displayFont = this.Flow.Ui.FontSet?.DisplayTitle ?? this.Flow.Ui.GetFont(GameFontRole.Display) ?? font;
            this.DrawTitle(spriteBatch, displayFont, font, canvasWidth, this.GetTitleTop(canvasHeight));
        }

        this.DrawFooter(spriteBatch, font, canvasWidth, canvasHeight);
        this.DrawBackdropText(spriteBatch, font, canvasWidth, canvasHeight);
        if (!sameTextTransform)
        {
            spriteBatch.End();
            spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: panel);
        }

        if (this.Header is { } header)
        {
            if (this.UseFullWidthBandLayout)
            {
                RectangleF headerRect = new(0f, 14f, canvasWidth, 34f);
                NineSliceUiSkin.DrawCenteredText(spriteBatch, font, header, in headerRect, UiPalette.TextWarm, black, 1.15f);
            }
            else
            {
                TextMeasureOutcome headerMeasure = font.MeasureString(header, TextLayoutOptions.Default, 1f);
                spriteBatch.DrawOutlinedString(font, header, new Vector2(MathF.Floor(card.X + ((card.Width - headerMeasure.Width) * 0.5f)), card.Y + 26f), UiPalette.TextWarm, black, 1, 1f);
            }
        }

        this.DrawTexts(spriteBatch, font);
        if (showStatus)
        {
            ColorRgba statusColor = this.StatusIsError ? MenuPalette.ErrorText : UiPalette.TextPrimary;
            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, font, this.StatusMessage, new Vector2(statusPill.X + 10f, statusPill.Y + 7f), statusPill.Width - 20f, statusColor, black, 1f);
        }

        spriteBatch.End();

        if (this.ShowCardWindow && _transition.Veil > 0.01f)
        {
            // The contents rise out of the panel body: a body-coloured veil over them fades away.
            geometry.Begin(panel);
            RectangleF inner = new(card.X + 8f, card.Y + 8f, card.Width - 16f, card.Height - 16f);
            geometry.FillRectangle(in inner, UiPalette.WindowFill.WithAlpha(255).WithAlphaFactor(_transition.Veil));
            geometry.End();
        }

        if (this.Flow.Session.ServerModAssetSyncProgress is { IsSyncing: true } syncProgress)
        {
            this.DrawModSyncPill(spriteBatch, skin, geometry, font, in proj, canvasWidth, in syncProgress);
        }

        base.Render(context, spriteBatch, dt);
        _capture?.AfterRender(context, this.ReadyForCapture && _transition.IsDone && this.Flow.Backdrop.IsSettled(expectWorld: this.Flow.Session.GameConfig is not null));
    }

    /// <summary>Gets the canvas width in layout units (the window width divided by <see cref="UiScale"/>).</summary>
    protected int CanvasWidth => this.Flow.Ui.CanvasWidth;

    /// <summary>Gets the canvas height in layout units (the window height divided by <see cref="UiScale"/>).</summary>
    protected int CanvasHeight => this.Flow.Ui.CanvasHeight;

    /// <summary>
    /// Supplies the shared font cache if no screen has yet and re-reads the player's UI scale choice: once per screen,
    /// never per frame. Load calls it with the real font loader; tests hand in a fake one.
    /// </summary>
    internal void UseFonts(Func<ScaledFontCache> createFonts, int windowWidth, int windowHeight)
    {
        this.Flow.Ui.EnsureFonts(createFonts);
        this.Flow.Ui.ReloadChoice();
        this.ApplyScale(windowWidth, windowHeight);
    }

    /// <summary>Maps the mouse from window pixels to canvas units, where every hit rectangle lives.</summary>
    protected Vector2 PointerPosition(in MouseSnapshot mouse) => mouse.Position / this.UiScale;

    /// <summary>Places the controls for the canvas size and returns the menu window rectangle.</summary>
    protected abstract RectangleF Layout(int width, int height);

    /// <summary>Handles input and pending work for one frame (layout is already done).</summary>
    protected abstract void UpdateMenu(SceneContext context, float dt);

    /// <summary>Draws nine-slice skins (fields, buttons).</summary>
    protected abstract void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin);

    /// <summary>Draws vector geometry (cursors, check marks).</summary>
    protected virtual void DrawGeometry(GeometryBatch geometry, BitmapFont font)
    {
    }

    /// <summary>Draws text.</summary>
    protected abstract void DrawTexts(SpriteBatch spriteBatch, BitmapFont font);

    /// <summary>Draws screen-space text outside the sliding card (such as version/copyright corners).</summary>
    protected virtual void DrawBackdropText(SpriteBatch spriteBatch, BitmapFont font, int canvasWidth, int canvasHeight)
    {
    }

    /// <summary>Receives a typed character.</summary>
    protected virtual void OnCharacter(char ch)
    {
    }

    /// <summary>Deletes one character from the focused field.</summary>
    protected virtual void OnBackspace()
    {
    }

    /// <summary>Switches to the scene <paramref name="create"/> builds, disposing it if the switch throws.</summary>
    protected static void ChangeTo(SceneContext context, Func<GameScene> create)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(create);
        GameScene? pending = null;
        try
        {
            pending = create();

            // Menu to menu: no fade to black, the shared backdrop and title stay and the new panel slides in.
            context.Scenes.ChangeScene(pending, transitionDuration: pending is MenuScene ? 0f : 0.15f);
            pending = null;
        }
        finally
        {
            pending?.Dispose();
        }
    }

    /// <summary>Shows a status line; <paramref name="isError"/> frames it red.</summary>
    protected void SetStatus(string message, bool isError)
    {
        this.StatusMessage = message;
        this.StatusIsError = isError;
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            this.DetachInput();
            this.Skin?.Dispose();
            this.Skin = null;
            this.Geometry?.Dispose();
            this.Geometry = null;
        }

        base.Dispose(disposing);
    }

    /// <summary>
    /// Resolves the UI scale for the window (re-baking the font only when it changes) and the canvas it leaves.
    /// </summary>
    private void ApplyScale(int windowWidth, int windowHeight)
    {
        UiScaleState ui = this.Flow.Ui;
        ui.Resize(windowWidth, windowHeight);
        _ = ui.Font; // re-bakes only when the scale changed
        if (this.Skin is { } skin)
        {
            skin.PixelScale = ui.Scale;
        }
    }

    private void HandleBackspaceRepeat(in KeyboardSnapshot kb, float dt)
    {
        if (kb.IsKeyPressed(Key.Backspace))
        {
            this.OnBackspace();
            _backspaceHoldTime = 0f;
            _backspaceRepeatTime = 0f;
            return;
        }

        if (!kb.IsKeyDown(Key.Backspace))
        {
            _backspaceHoldTime = 0f;
            _backspaceRepeatTime = 0f;
            return;
        }

        _backspaceHoldTime += dt;
        if (_backspaceHoldTime >= 0.38f)
        {
            _backspaceRepeatTime += dt;
            if (_backspaceRepeatTime >= 0.055f)
            {
                _backspaceRepeatTime = 0f;
                this.OnBackspace();
            }
        }
    }

    /// <summary>Top of the title block on this screen (overridden by frameless title layout).</summary>
    protected virtual float GetTitleTop(int canvasHeight) => TitleTop(canvasHeight);

    /// <summary>Top of the title block: the same on every menu screen, so it never jumps when the screen changes.</summary>
    protected static float TitleTop(int height) => MathF.Max(12f, MathF.Floor((height - 600f) * 0.5f));

    /// <summary>Top of a panel <paramref name="panelHeight"/> tall: centred a little low, never over the title block.</summary>
    protected static float PanelTop(int height, float panelHeight) =>
        MathF.Max(TitleTop(height) + 92f, MathF.Floor((height - panelHeight) * 0.5f) + 40f);

    private void DrawTitle(SpriteBatch spriteBatch, BitmapFont displayFont, BitmapFont uiFont, int width, float top)
    {
        ColorRgba black = UiPalette.TextOutline;
        string title = GameText.Get("login.title");
        TextMeasureOutcome titleMeasure = displayFont.MeasureString(title, TextLayoutOptions.Default, 3f);
        Vector2 titlePos = new(MathF.Floor((width - titleMeasure.Width) * 0.5f), top);
        spriteBatch.DrawOutlinedString(displayFont, title, titlePos + new Vector2(0f, 3f), new ColorRgba(60, 40, 18, 200), black, 2, 3f);
        spriteBatch.DrawOutlinedString(displayFont, title, titlePos, UiPalette.TextWarm, black, 2, 3f);

        bool useSplash = this.UseRandomSplashSubtitle;
        string subtitle = useSplash ? this.Flow.ResolveTitleSplash() : GameText.Get("login.subtitle");
        ColorRgba subtitleColor = useSplash ? new ColorRgba(248, 224, 132, 255) : UiPalette.TextMuted;
        float subtitleScale = useSplash && this.Flow.Options.MenuMotion
            ? 1.0f + (0.032f * MathF.Sin(this.Elapsed * 3.4f))
            : 1.0f;
        TextMeasureOutcome subMeasure = uiFont.MeasureString(subtitle, TextLayoutOptions.Default, subtitleScale);
        float subX = MathF.Floor((width - subMeasure.Width) * 0.5f);
        float subY = MathF.Floor(top + 62f - ((subMeasure.Height - uiFont.LineHeight) * 0.5f));
        spriteBatch.DrawOutlinedString(uiFont, subtitle, new Vector2(subX, subY), subtitleColor, black, 1, subtitleScale);
    }

    private void DrawFooter(SpriteBatch spriteBatch, BitmapFont font, int width, int height)
    {
        if (this.FooterHint is not { Length: > 0 } hint)
        {
            return;
        }

        Span<char> scratch = stackalloc char[256];
        ReadOnlySpan<char> fitted = NineSliceUiSkin.TruncateToWidth(font, hint.AsSpan(), width - 32f, scratch, out TextMeasureOutcome measure, 1f);
        spriteBatch.DrawOutlinedString(font, fitted, new Vector2(MathF.Floor((width - measure.Width) * 0.5f), height - 30f), UiPalette.TextMuted, UiPalette.TextOutline, 1, 1f);
    }

    private void ReceiveCharacter(char ch)
    {
        this.CapsLock.ObserveCharacter(ch, _shiftDown);
        this.OnCharacter(ch);
    }

    private void DrawModSyncPill(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        GeometryBatch geometry,
        BitmapFont font,
        in Matrix4x4 proj,
        int canvasWidth,
        in ModAssetSyncProgress progress)
    {
        int percent = (int)MathF.Round(progress.Fraction * 100f);
        string text = _modSyncText.Format(
            "hud.mod_sync_progress",
            new TextArg("done", progress.CompletedFiles),
            new TextArg("total", progress.TotalFiles),
            new TextArg("percent", percent));
        float textW = font.MeasureString(text, TextLayoutOptions.Default, 0.86f).Width;
        float boxW = MathF.Min(MathF.Max(230f, textW + 28f), canvasWidth - 28f);
        RectangleF box = new(MathF.Floor(canvasWidth - boxW - 14f), 10f, boxW, 32f);

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: proj);
        skin.DrawInset(spriteBatch, in box, UiPalette.WindowFill, UiPalette.BorderActive);
        spriteBatch.End();

        geometry.Begin(proj);
        RectangleF track = new(box.X + 10f, box.Bottom - 7f, box.Width - 20f, 3f);
        geometry.FillRectangle(in track, UiPalette.BarTrack);
        float fillW = track.Width * progress.Fraction;
        if (fillW >= 1f)
        {
            RectangleF fill = new(track.X, track.Y, fillW, track.Height);
            geometry.FillRectangle(in fill, new ColorRgba(82, 188, 134, 255));
        }

        geometry.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: proj);
        RectangleF textBox = new(box.X, box.Y, box.Width, box.Height - 5f);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, text, in textBox, UiPalette.TextWarm, UiPalette.TextOutline, 0.86f);
        spriteBatch.End();
    }

    private void DetachInput()
    {
        if (_boundInput is { } bound)
        {
            bound.CharacterReceived -= this.ReceiveCharacter;
            _boundInput = null;
        }
    }
}
