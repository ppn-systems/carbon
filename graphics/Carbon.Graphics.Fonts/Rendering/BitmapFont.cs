// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Fonts.Atlases;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Model;
using Carbon.Graphics.OpenGL.Abstractions;

namespace Carbon.Graphics.Fonts.Rendering;

/// <summary>
/// Represents a high-performance bitmap font asset ready for rendering.
/// Encapsulates texture atlas, character metrics, and kerning pairs.
/// </summary>
public sealed class BitmapFont : IDisposable
{
    private bool _disposed;

    /// <summary>
    /// Gets the friendly identifier or family name of this font.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets the primary texture atlas containing all glyph bitmaps for this font.
    /// </summary>
    public ITexture Texture => this.Atlas.Texture;

    /// <summary>
    /// Gets the glyph lookup atlas.
    /// </summary>
    public IFontAtlas Atlas { get; }

    /// <summary>
    /// Gets font-wide metric dimensions (line height, baseline, font size).
    /// </summary>
    public FontMetrics Metrics { get; }

    /// <summary>
    /// Gets the vertical line height in pixels.
    /// </summary>
    public float LineHeight => this.Metrics.LineHeight;

    /// <summary>
    /// Gets the design font size in points or pixels.
    /// </summary>
    public float FontSize => this.Metrics.FontSize;

    /// <summary>
    /// Gets the atlas texels per layout unit (<see cref="IFontAtlas.TexelsPerUnit"/>; 1 unless re-baked for a UI scale).
    /// </summary>
    public float TexelsPerUnit => this.Atlas.TexelsPerUnit;

    /// <summary>
    /// Initializes a new instance of the <see cref="BitmapFont"/> class.
    /// </summary>
    /// <param name="name">The font name.</param>
    /// <param name="atlas">The font atlas.</param>
    /// <param name="metrics">The font metrics.</param>
    public BitmapFont(string name, IFontAtlas atlas, in FontMetrics metrics)
    {
        ArgumentException.ThrowIfNullOrEmpty(name, nameof(name));
        this.Name = name;
        this.Atlas = atlas ?? throw new ArgumentNullException(nameof(atlas));
        this.Metrics = metrics;
    }

    /// <summary>
    /// Measures the dimensions of the given text when rendered with this font.
    /// Zero heap allocation.
    /// </summary>
    /// <param name="text">The text characters to measure.</param>
    /// <param name="options">Layout constraints and spacing options.</param>
    /// <param name="scale">Scale multiplier (default 1.0).</param>
    /// <returns>The measured bounds and line count.</returns>
    public TextMeasureOutcome MeasureString(ReadOnlySpan<char> text, in TextLayoutOptions options, float scale = 1.0f)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return TextLayoutEngine.Measure(this.Atlas, this.Metrics, text, options, scale);
    }

    /// <summary>
    /// Measures the dimensions of the given text with optional max width and word wrapping.
    /// </summary>
    /// <param name="text">The text characters to measure.</param>
    /// <param name="maxWidth">Maximum line width before wrapping.</param>
    /// <param name="wordWrap">Whether word wrapping is enabled.</param>
    /// <param name="scale">Scale multiplier (default 1.0).</param>
    /// <returns>The measured bounds and line count.</returns>
    public TextMeasureOutcome MeasureString(ReadOnlySpan<char> text, float maxWidth = 0f, bool wordWrap = false, float scale = 1.0f)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return TextLayoutEngine.Measure(this.Atlas, this.Metrics, text, new TextLayoutOptions(maxWidth, wordWrap), scale);
    }

    /// <summary>
    /// Disposes the underlying font atlas texture.
    /// </summary>
    public void Dispose()
    {
        if (!_disposed)
        {
            this.Texture.Dispose();
            _disposed = true;
            GC.SuppressFinalize(this);
        }
    }
}
