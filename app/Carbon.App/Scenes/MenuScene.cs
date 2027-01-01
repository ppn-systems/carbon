// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.Configuration.Settings;
using Carbon.App.Ui.Menu;
using Carbon.App.Ui.Menu.Widgets;
using Carbon.App.Ui.Skin;
using Carbon.App.CaptureHooks;
using Carbon.App.Diagnostics;
using Carbon.App.Menu;
using Carbon.App.Scenes.Frame;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Scenes.Abstractions;
using Carbon.Graphics.Scenes.Base;
using Carbon.Graphics.Windowing.Input;
using Silk.NET.OpenGL;

namespace Carbon.App.Scenes;

/// <summary>
/// The life of a menu screen (ADR-037) and the order it draws in. The backdrop, the frame of its <see cref="MenuShape"/>,
/// the status line and what is typed are each a part of their own.
/// </summary>
internal abstract class MenuScene : GameScene
{
    private readonly IMenuSceneCapture? _capture;
    private readonly MenuTransition _transition;
    private readonly ModDownloadPill _download = new();
    private readonly MenuSurfaces _surfaces = new();
    private readonly MenuScenery _scenery;

    protected MenuScene(string name, MenuFlow flow, string captureName)
        : base(name)
    {
        this.Flow = flow ?? throw new ArgumentNullException(nameof(flow));
        _capture = flow.Stage.Capture?.CreateMenuCapture(captureName);
        _transition = new MenuTransition(flow.Options.View.MenuMotion);
        this.Typing = new MenuTypedInput(this.OnCharacter, this.OnEditingKey, this.OnBackspace);
        this.Screen = new MenuScreenScale(flow.Stage.Ui, flow.Options.Resources);
        _scenery = new MenuScenery(flow.Backdrop, flow.RefreshBackdrop, flow.Stage.PlayMenuMusic);
    }

    protected MenuFlow Flow { get; }

    /// <summary>Gets how the screen maps onto the window.</summary>
    internal MenuScreenScale Screen { get; }

    /// <summary>Gets the menu window rectangle from the last layout, in canvas units (tests check it fits).</summary>
    internal RectangleF PanelBounds { get; private set; }

    protected NineSliceUiSkin? Skin => _surfaces.Skin;

    protected float Elapsed { get; private set; }

    /// <summary>Gets the player's ReduceMotion setting, read when the screen is entered.</summary>
    protected bool ReducedMotion { get; private set; }

    /// <summary>Puts the panel in its place at once, for a screen that has an entrance of its own.</summary>
    protected void SettlePanel() => _transition.Settle();

    /// <summary>Gets the line the screen says how things went on.</summary>
    internal MenuStatusLine Status { get; } = new();

    /// <summary>Gets how the screen is framed.</summary>
    protected abstract MenuShape Shape { get; }

    /// <summary>Gets what the screen is typed.</summary>
    protected MenuTypedInput Typing { get; }

    /// <summary>Gets or sets whether this scene is handing over to the world (its <c>Leave</c> frees the backdrop's meshes).</summary>
    protected bool EnteringWorld { get; set; }

    /// <summary>Gets the panel heading drawn centred over a divider, or <see langword="null"/> for none.</summary>
    protected virtual string? Header => null;

    /// <summary>Gets a value indicating whether the screen shows its final content (for screenshot capture).</summary>
    protected virtual bool ReadyForCapture => true;

    /// <inheritdoc/>
    public override void Load(SceneContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        base.Load(context);
        _surfaces.Load(context.Device, this.Flow.Options.Resources);
        this.Screen.LoadFonts(context);
    }

    /// <inheritdoc/>
    public override void Enter(SceneContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        base.Enter(context);
        this.Typing.Bind(context.Input);
        _transition.Restart();
        DisplaySettings display = this.Flow.Files.Settings.Settings.Display;
        this.ReducedMotion = display.ReduceMotion;
        _transition.ReduceMotion = display.ReduceMotion;
        this.Skin?.Requests.SoftShadows = this.Flow.Stage.QualityInUse != GraphicsQuality.Low;
        if (this.Flow.Entrance.Notice.Take() is { } notice)
        {
            this.Status.Set(notice, isError: true);
        }

        _scenery.Enter();
    }

    /// <summary>Gives <paramref name="buttons"/> the hover/click sounds (ADR-057).</summary>
    protected void AttachSounds(params ReadOnlySpan<MenuButton?> buttons)
    {
        foreach (MenuButton? button in buttons)
        {
            button?.Sounds = this.Flow.Stage.Audio;
        }
    }

    /// <inheritdoc/>
    public override void Leave(SceneContext context)
    {
        this.Typing.Release();
        _scenery.Leave(forTheWorld: this.EnteringWorld);
        base.Leave(context);
    }

    /// <inheritdoc/>
    public override void Update(SceneContext context, double dt)
    {
        ArgumentNullException.ThrowIfNull(context);
        base.Update(context, dt);
        _ = this.Flow.Stage.Mods.PollModAssetRefresh();
        this.Elapsed += (float)dt;
        _transition.Advance((float)dt);
        _scenery.Advance(context, (float)dt);
        this.Screen.ReloadFonts(context);
        this.Screen.Fit(context.WindowWidth, context.WindowHeight);
        _surfaces.Sharpen(this.Screen.Scale);
        this.PanelBounds = this.Layout(this.Screen.CanvasWidth, this.Screen.CanvasHeight);
        this.Typing.Advance(context.Input.Keyboard, (float)dt);
        this.UpdateMenu(context, (float)dt);
    }

    /// <inheritdoc/>
    public override void Render(SceneContext context, SpriteBatch spriteBatch, double dt)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(spriteBatch);
        int width = context.WindowWidth;
        int height = context.WindowHeight;
        if (width <= 0 || height <= 0 || _surfaces.Geometry is not { } geometry || this.Skin is not { } skin)
        {
            return;
        }

        this.Screen.Fit(width, height);
        _surfaces.Sharpen(this.Screen.Scale);
        if (this.Screen.Font is not { } font)
        {
            return;
        }

        context.Device.SetClearColor(new Vector4(0.04f, 0.06f, 0.11f, 1f));
        context.Device.Clear(ClearBufferMask.ColorBufferBit);

        int canvasWidth = this.Screen.CanvasWidth;
        int canvasHeight = this.Screen.CanvasHeight;
        RectangleF card = this.Layout(canvasWidth, canvasHeight);
        this.PanelBounds = card;
        float uiScale = this.Screen.Scale;
        Matrix4x4 proj = ScreenProjection.TopLeft(width / uiScale, height / uiScale);

        // The panel slides in while the backdrop, title and footer stay put (docs/art/menu-ui.md rule 16).
        Matrix4x4 panel = Matrix4x4.CreateTranslation(0f, _transition.Offset, 0f) * proj;
        MenuShape shape = this.Shape;
        RectangleF plate = MenuStatusLine.Place(in shape, in card, canvasWidth, canvasHeight);
        this.Flow.Backdrop.Render(context.Device, geometry, width, height, endBatch: !shape.HasGround);
        MenuShapePainter.DrawGround(geometry, in shape, width, height, canvasHeight, uiScale);

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: panel);
        MenuShapePainter.DrawWindow(spriteBatch, skin, in shape, in card);
        this.DrawSkins(spriteBatch, skin);
        this.Status.DrawPlate(spriteBatch, skin, in plate);
        spriteBatch.End();

        DisplaySettings display = this.Flow.Files.Settings.Settings.Display;
        geometry.ArtPixelSize = InterfaceArtPixels.For(display, display.GraphicsQuality ?? GraphicsQuality.High, width, height);
        geometry.Begin(panel);
        string? header = this.Header;
        if (header is not null)
        {
            MenuShapePainter.DrawHeadingRule(geometry, in shape, in card, canvasWidth);
        }

        this.DrawGeometry(geometry, font);
        geometry.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: proj);
        this.DrawBackdropText(spriteBatch, font, canvasWidth, canvasHeight);
        if (MathF.Abs(_transition.Offset) >= 0.001f)
        {
            spriteBatch.End();
            spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: panel);
        }

        if (header is not null)
        {
            MenuShapePainter.DrawHeading(spriteBatch, font, this.Flow.Stage.Ui.FontSet?.Heading ?? font, header, in shape, in card, canvasWidth);
        }

        this.DrawTexts(spriteBatch, font);
        this.Status.DrawText(spriteBatch, font, in plate);
        spriteBatch.End();

        // The contents rise out of the panel body.
        MenuShapePainter.DrawRise(geometry, in panel, in shape, in card, _transition.Veil);
        if (this.Flow.ModAssetSyncProgress is { IsSyncing: true } syncProgress)
        {
            _download.Draw(spriteBatch, skin, geometry, font, in proj, canvasWidth, in syncProgress);
        }

        base.Render(context, spriteBatch, dt);
        if (this.Flow.Stage.Overlay is { } overlay && this.Flow.Stage.Ui.FontSet is { } fonts)
        {
            DebugOverlayFrame frame = new(dt, 8f, canvasHeight - 40f, InWorld: false, this.Flow.Stage.QualityInUse);
            overlay.Draw(context.Device, spriteBatch, skin, fonts.Caption, in proj, in frame);
        }

        _capture?.AfterRender(context, this.ReadyForCapture && _transition.IsDone && this.Flow.Backdrop.IsSettled);
    }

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

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            this.Typing.Release();
            _surfaces.Dispose();
        }

        base.Dispose(disposing);
    }

    /// <summary>Takes an editing key, in the order typed. A menu's text fields take Backspace only.</summary>
    protected virtual void OnEditingKey(EditingKeyPress press)
    {
        if (press.Key == EditingKey.Backspace)
        {
            this.OnBackspace();
        }
    }
}
