// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Numerics;
using Silk.NET.OpenGL;
using Carbon.Desktop.Rendering.Capture;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Items.Catalog;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>What a sheet draws with: the window, the batches, the label font, the art, the item tables and where it saves.</summary>
internal sealed class SheetSurface : IDisposable
{
    private readonly IGameWindow _window;
    private readonly string _outputDir;
    private SpriteVfxLibrary? _vfx;

    public SheetSurface(
        IGameWindow window, GeometryBatch geometry, SpriteBatch sprites, GameFontSet fonts, VectorArtLibrary art, ItemRules items, string outputDir)
    {
        _window = window;
        _outputDir = outputDir;
        this.Geometry = geometry;
        this.Sprites = sprites;
        this.Fonts = fonts;
        this.Art = art;
        this.Items = items;
        this.Screen = Matrix4x4.CreateOrthographicOffCenter(0f, window.Width, window.Height, 0f, -1f, 1f);
    }

    public GeometryBatch Geometry { get; }

    public SpriteBatch Sprites { get; }

    /// <summary>Gets the game's fonts; whoever loaded them disposes them, never a sheet.</summary>
    public GameFontSet Fonts { get; }

    public BitmapFont Font => this.Fonts.Ui;

    public VectorArtLibrary Art { get; }

    public ItemRules Items { get; }

    /// <summary>Gets the projection that maps one unit to one screen pixel.</summary>
    public Matrix4x4 Screen { get; }

    public int Width => _window.Width;

    public int Height => _window.Height;

    public IGraphicsDevice Device => _window.Device;

    /// <summary>Gets the shipped effect sprites, loaded the first time a sheet asks.</summary>
    public SpriteVfxLibrary Vfx => _vfx ??= SpriteVfxLibrary.Load(_window.Device);

    /// <summary>Fills the window with <paramref name="colour"/>.</summary>
    public void Clear(Vector4 colour)
    {
        _window.Device.SetClearColor(colour);
        _window.Device.Clear(ClearBufferMask.ColorBufferBit);
    }

    /// <summary>Fills the window with <paramref name="colour"/>.</summary>
    public void Clear(ColorRgba colour) => this.Clear(new Vector4(colour.R / 255f, colour.G / 255f, colour.B / 255f, 1f));

    /// <summary>Writes a label with a black outline; the sprite batch is already begun.</summary>
    public void Label(string text, Vector2 at, ColorRgba colour, float scale) =>
        this.Sprites.DrawOutlinedString(this.Font, text, at, colour, SheetColours.Black, scale);

    /// <summary>Writes a label centred on <paramref name="centreX"/>.</summary>
    public void CentredLabel(string text, float centreX, float y, ColorRgba colour, float scale)
    {
        float width = this.Font.MeasureString(text, scale: scale).Width;
        this.Label(text, new Vector2(centreX - (width * 0.5f), y), colour, scale);
    }

    /// <summary>Saves what the window shows as <paramref name="fileName"/> in the output folder.</summary>
    public void Save(string fileName) =>
        ScreenshotCapture.Capture(_window.Device.Gl, _window.Width, _window.Height, Path.Combine(_outputDir, fileName));

    public void Dispose() => _vfx?.Dispose();
}
