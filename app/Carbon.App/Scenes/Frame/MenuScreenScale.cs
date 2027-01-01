// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.Configuration;
using Carbon.App.Ui.Fonts;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.Scenes.Abstractions;
using Carbon.Graphics.Windowing.Input;

namespace Carbon.App.Scenes.Frame;

/// <summary>
/// How a menu screen maps onto the window (docs/art/menu-ui.md rule 21): layouts work on a canvas of the window size
/// divided by the scale, so the 1280×720 design fills a 1080p window at 1.5.
/// </summary>
internal sealed class MenuScreenScale(UiScaleState ui, ResourceRoots resources)
{
    /// <summary>Gets the screen pixels per canvas unit.</summary>
    public float Scale => ui.Scale;

    /// <summary>Gets the canvas width.</summary>
    public int CanvasWidth => ui.CanvasWidth;

    /// <summary>Gets the canvas height.</summary>
    public int CanvasHeight => ui.CanvasHeight;

    /// <summary>Gets the menu font, once a screen has supplied the fonts.</summary>
    public BitmapFont? Font => ui.Fonts?.Font;

    /// <summary>Supplies the game's fonts from the device of <paramref name="context"/> if no screen has yet.</summary>
    public void LoadFonts(SceneContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        IGraphicsDevice device = context.Device;
        this.UseFonts(() => new ScaledFontCache(scale => GameFontLoader.LoadFontSet(device, resources, locale: null, scale)), context.WindowWidth, context.WindowHeight);
    }

    /// <summary>Loads the fonts again when the language or the faces changed.</summary>
    public void ReloadFonts(SceneContext context)
    {
        if (ui.NeedsFontReload)
        {
            this.LoadFonts(context);
        }
    }

    /// <summary>
    /// Supplies the shared font cache if no screen has yet and re-reads the player's UI scale choice: once per screen,
    /// never per frame. <see cref="LoadFonts"/> hands in the real font loader; tests hand in a fake one.
    /// </summary>
    public void UseFonts(Func<ScaledFontCache> createFonts, int windowWidth, int windowHeight)
    {
        ui.EnsureFonts(createFonts);
        ui.ReloadChoice();
        this.Fit(windowWidth, windowHeight);
    }

    /// <summary>
    /// Resolves the scale for the window (re-baking the font only when it changes) and the canvas it leaves.
    /// </summary>
    public void Fit(int windowWidth, int windowHeight)
    {
        ui.Resize(windowWidth, windowHeight);
        _ = ui.Font; // re-bakes only when the scale changed
    }

    /// <summary>Maps the mouse from window pixels to canvas units, where every hit rectangle lives.</summary>
    public Vector2 PointerPosition(in MouseSnapshot mouse) => mouse.Position / this.Scale;
}
