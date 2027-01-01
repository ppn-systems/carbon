// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.Configuration;
using System;
using System.Numerics;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Ui.Fonts;
using Carbon.App.Ui.Skin;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.Textures;

namespace Carbon.App.Hud.Common;

/// <summary>
/// Owns the HUD's lazy-initialized OpenGL resources, font sets, UI skin, and window-to-canvas coordinate scaling.
/// GPU resources are created on first render so HUD state can be constructed without an active GL context.
/// </summary>
internal sealed class HudResourceSet : IDisposable
{
    private readonly IGraphicsDevice _device;
    private readonly UiScaleState _ui;
    private readonly bool _ownsUi;
    private readonly ResourceRoots _resources;

    private GeometryBatch _geometryBatch = null!;
    private ScaleCache<NumberFontSet> _numbers = null!;
    private Texture2D _whitePixel = null!;
    private NineSliceUiSkin _uiSkin = null!;
    private int _fontLanguageVersion;
    private bool _gpuReady;
    private bool _disposed;

    public HudResourceSet(IGraphicsDevice device, UiScaleState uiScale, bool ownsUi)
        : this(device, uiScale, ownsUi, ResourcePathLocator.Machine())
    {
    }

    public HudResourceSet(IGraphicsDevice device, UiScaleState uiScale, bool ownsUi, ResourceRoots resources)
    {
        _resources = resources;
        _device = device ?? throw new ArgumentNullException(nameof(device));
        _ui = uiScale ?? throw new ArgumentNullException(nameof(uiScale));
        _ownsUi = ownsUi;
    }

    public UiScaleState UiScale => _ui;

    /// <summary>Gets the underlying OpenGL graphics device for auxiliary cached UI textures.</summary>
    public IGraphicsDevice Device => _device;

    public GeometryBatch GeometryBatch
    {
        get
        {
            this.EnsureReady();
            return _geometryBatch;
        }
    }

    public NineSliceUiSkin UiSkin
    {
        get
        {
            this.EnsureReady();
            return _uiSkin;
        }
    }

    public GameFontSet ActiveHudFontSet
    {
        get
        {
            this.EnsureReady();
            return _ui.FontSet!;
        }
    }

    /// <summary>Gets the faces of the numbers over the world at the UI scale.</summary>
    public NumberFontSet NumberFonts
    {
        get
        {
            this.EnsureReady();
            return _numbers.Get(_ui.Scale);
        }
    }

    public (Vector2 Point, int Width, int Height) ToCanvas(Vector2 windowPoint, int windowWidth, int windowHeight)
    {
        _ui.Resize(windowWidth, windowHeight);
        return (_ui.ToCanvas(windowPoint), _ui.CanvasWidth, _ui.CanvasHeight);
    }

    public (Vector2 Point, int Width) ToCanvas(Vector2 windowPoint, int windowWidth)
    {
        _ui.Resize(windowWidth, _ui.WindowHeight);
        return (_ui.ToCanvas(windowPoint), _ui.CanvasWidth);
    }

    public void EnsureReady()
    {
        if (!_gpuReady)
        {
            this.Load();
        }
    }

    // Apart from EnsureReady: the font factory's closure is allocated on entry to the method that declares it, and every
    // font and skin getter calls EnsureReady each frame.
    private void Load()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _geometryBatch = new GeometryBatch(_device);
        _fontLanguageVersion = GameText.Current.Version;
        _whitePixel = GameFontLoader.LoadWhitePixel(_device);
        IGraphicsDevice device = _device;
        ResourceRoots resources = _resources;
        _numbers = new ScaleCache<NumberFontSet>(scale => GameFontLoader.LoadNumberFonts(device, resources, locale: null, scale));
        _ui.EnsureFonts(() => new ScaledFontCache(scale => GameFontLoader.LoadFontSet(device, resources, locale: null, scale)));
        _uiSkin = NineSliceUiSkin.Load(_device, resources);
        _gpuReady = true;
    }

    public void ReloadFontIfLanguageChanged()
    {
        int version = GameText.Current.Version;
        if (version == _fontLanguageVersion)
        {
            return;
        }

        _fontLanguageVersion = version;
        _ui.Fonts?.Invalidate();
        _numbers?.Invalidate();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        if (_gpuReady)
        {
            _uiSkin.Dispose();
            _geometryBatch.Dispose();
            _numbers.Dispose();
            _whitePixel.Dispose();
        }

        if (_ownsUi)
        {
            _ui.Dispose();
        }

        _disposed = true;
    }
}
