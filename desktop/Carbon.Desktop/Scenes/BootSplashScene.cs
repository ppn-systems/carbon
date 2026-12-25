// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Menu;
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
using Carbon.Graphics.Windowing.Input;
using Silk.NET.Input;
using Silk.NET.OpenGL;

namespace Carbon.Desktop.Scenes;

/// <summary>
/// Full-screen studio boot splash screen (ADR-064) shown briefly on normal launch while fonts and backdrop warm up,
/// then smoothly transitioning to <see cref="StartScene"/>. Auto-skips immediately for automated login or captures.
/// A player who has never saved a language picks one on <see cref="LanguageScene"/> first.
/// </summary>
internal sealed class BootSplashScene : GameScene
{
    public const float SplashSeconds = 0.85f;

    private static readonly ColorRgba s_splashBg = new(24, 28, 42, 255);
    private static readonly ColorRgba s_accentFill = new(218, 174, 86, 255);
    private static readonly ColorRgba s_barTrack = new(14, 18, 28, 255);

    private readonly MenuFlow _flow;
    private readonly Func<string, string?> _readEnv;
    private GeometryBatch? _geometry;
    private float _elapsed;
    private bool _finished;
    private bool _shown;

    public BootSplashScene(MenuFlow flow, Func<string, string?>? readEnv = null)
        : base(nameof(BootSplashScene))
    {
        _flow = flow ?? throw new ArgumentNullException(nameof(flow));
        _readEnv = readEnv ?? Environment.GetEnvironmentVariable;
    }

    /// <summary>Gets current fill progress from 0 to 1 (tests).</summary>
    internal float Progress => Math.Clamp(_elapsed / SplashSeconds, 0f, 1f);

    /// <inheritdoc/>
    public override void Load(SceneContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        base.Load(context);
        _geometry = new GeometryBatch(context.Device);
        IGraphicsDevice device = context.Device;
        _flow.Ui.EnsureFonts(() => new ScaledFontCache(scale => GameFontLoader.LoadFontSet(device, locale: null, scale)));
        _flow.Ui.ReloadChoice();
        _flow.Ui.Resize(context.WindowWidth, context.WindowHeight);
    }

    /// <inheritdoc/>
    public override void Update(SceneContext context, double dt)
    {
        ArgumentNullException.ThrowIfNull(context);
        base.Update(context, dt);
        if (_finished)
        {
            return;
        }

        if (_flow.Options.AutoLogin || _flow.Capture?.SkipSplash == true)
        {
            this.Finish(context);
            return;
        }

        KeyboardSnapshot kb = context.Input.Keyboard;
        MouseSnapshot mouse = context.Input.Mouse;
        if (kb.IsKeyPressed(Key.Escape) || kb.IsKeyPressed(Key.Space) || kb.IsKeyPressed(Key.Enter) || mouse.IsButtonPressed(MouseButton.Left))
        {
            this.Finish(context);
            return;
        }

        _elapsed += (float)dt;
        _flow.Backdrop.Advance((float)dt);
        if (_elapsed >= SplashSeconds)
        {
            this.Finish(context);
        }
    }

    /// <inheritdoc/>
    public override void Render(SceneContext context, SpriteBatch spriteBatch, double dt)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(spriteBatch);
        if (_geometry is null || _flow.Ui.Fonts is null)
        {
            return;
        }

        int width = context.WindowWidth;
        int height = context.WindowHeight;
        if (width <= 0 || height <= 0)
        {
            return;
        }

        _flow.Ui.Resize(width, height);
        BitmapFont? font = _flow.Ui.Font;
        if (font is null)
        {
            return;
        }

        // The title's pictures are painted behind the splash, after its first frame, so the title appears on time.
        if (_shown && _flow.Backdrop.CanPrepare)
        {
            _flow.Backdrop.Render(context.Device, _geometry, width, height);
        }

        _shown = true;
        context.Device.SetClearColor(new Vector4(s_splashBg.R / 255f, s_splashBg.G / 255f, s_splashBg.B / 255f, 1f));
        context.Device.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);

        int cw = _flow.Ui.CanvasWidth;
        int ch = _flow.Ui.CanvasHeight;
        Matrix4x4 proj = ScreenProjection.TopLeft(width / _flow.Ui.Scale, height / _flow.Ui.Scale);

        const float barW = 460f;
        const float barH = 14f;
        float barX = MathF.Floor((cw - barW) * 0.5f);
        float barY = MathF.Floor(ch * 0.68f);
        float fillW = MathF.Round((barW - 4f) * this.Progress);

        _geometry.Begin(proj);
        _geometry.FillRectangle(new RectangleF(barX - 2f, barY - 2f, barW + 4f, barH + 4f), UiPalette.BorderActive);
        _geometry.FillRectangle(new RectangleF(barX, barY, barW, barH), s_barTrack);
        if (fillW > 0f)
        {
            _geometry.FillRectangle(new RectangleF(barX + 2f, barY + 2f, fillW, barH - 4f), s_accentFill);
        }

        _geometry.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: proj);
        ColorRgba black = UiPalette.TextOutline;
        BitmapFont displayFont = _flow.Ui.FontSet?.DisplayTitle ?? _flow.Ui.GetFont(GameFontRole.Display) ?? font;
        string title = GameText.Get("login.title");
        TextMeasureOutcome titleMeasure = displayFont.MeasureString(title, TextLayoutOptions.Default, 3.2f);
        Vector2 titlePos = new(MathF.Floor((cw - titleMeasure.Width) * 0.5f), MathF.Floor((ch * 0.36f) - (titleMeasure.Height * 0.5f)));
        spriteBatch.DrawOutlinedString(displayFont, title, titlePos + new Vector2(0f, 3f), new ColorRgba(50, 34, 14, 210), black, 2, 3.2f);
        spriteBatch.DrawOutlinedString(displayFont, title, titlePos, UiPalette.TextWarm, black, 2, 3.2f);

        string studio = GameText.Get("menu.splash.studio");
        TextMeasureOutcome studioMeasure = font.MeasureString(studio, TextLayoutOptions.Default, 1.1f);
        spriteBatch.DrawOutlinedString(font, studio, new Vector2(MathF.Floor((cw - studioMeasure.Width) * 0.5f), titlePos.Y + titleMeasure.Height + 14f), UiPalette.TextPrimary, black, 1, 1.1f);
        spriteBatch.End();

        base.Render(context, spriteBatch, dt);
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _geometry?.Dispose();
            _geometry = null;
        }

        base.Dispose(disposing);
    }

    private void Finish(SceneContext context)
    {
        _finished = true;
        GameScene? next = null;
        try
        {
            next = this.CreateNext();
            context.Scenes.ChangeScene(next, transitionDuration: _flow.Options.AutoLogin || _flow.Capture?.SkipSplash == true ? 0f : 0.18f);
            next = null;
        }
        finally
        {
            next?.Dispose();
        }
    }

    // Automatic sign-in, captures and CARBON_LANG already decided how the game starts, so none of them is asked.
    private GameScene CreateNext()
    {
        if (!_flow.Options.AutoLogin && _flow.Capture is null && string.IsNullOrEmpty(_readEnv(GameText.LanguageEnvironmentVariable)))
        {
            UiSettings settings = _flow.LoadProfileSettings();
            if (settings.Language.Length == 0)
            {
                return new LanguageScene(_flow, settings: settings, isFirstStart: true);
            }
        }

        return new StartScene(_flow);
    }
}
