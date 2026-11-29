// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Rendering.Fonts;

/// <summary>
/// Holds the UI <see cref="GameFontSet"/> (default UI, Display, Arcane, Numeric) baked for the current UI scale and
/// re-bakes it only when the scale changes (a window resize or a new Settings choice), never per frame.
/// </summary>
public sealed class ScaledFontCache : IDisposable
{
    private readonly Func<float, GameFontSet> _bake;
    private GameFontSet? _fontSet;

    /// <summary>Initializes a new instance of the <see cref="ScaledFontCache"/> class using a single shared UI font.</summary>
    /// <param name="bake">Bakes the UI font for a UI scale (screen pixels per layout unit).</param>
    public ScaledFontCache(Func<float, BitmapFont> bake)
    {
        ArgumentNullException.ThrowIfNull(bake);
        _bake = scale => new GameFontSet(bake(scale));
    }

    /// <summary>Initializes a new instance of the <see cref="ScaledFontCache"/> class with role-specific fonts.</summary>
    /// <param name="bakeSet">Bakes all semantic font roles for a UI scale (screen pixels per layout unit).</param>
    public ScaledFontCache(Func<float, GameFontSet> bakeSet) =>
        _bake = bakeSet ?? throw new ArgumentNullException(nameof(bakeSet));

    /// <summary>Gets the UI font baked last, or <see langword="null"/> before the first <see cref="Get(float)"/>.</summary>
    public BitmapFont? Font => _fontSet?.Ui;

    /// <summary>Gets the full baked font set, or <see langword="null"/> before the first <see cref="Get(float)"/>.</summary>
    public GameFontSet? FontSet => _fontSet;

    /// <summary>Gets the scale the current font was baked for.</summary>
    public float Scale { get; private set; }

    /// <summary>Gets how many times a font set has been baked.</summary>
    public int BakeCount { get; private set; }

    /// <summary>Returns the default UI font for <paramref name="scale"/>, baking only when the scale differs from the last.</summary>
    /// <param name="scale">Screen pixels per layout unit.</param>
    /// <returns>The UI font.</returns>
    public BitmapFont Get(float scale) => this.GetSet(scale).Ui;

    /// <summary>Returns the font for <paramref name="role"/> at <paramref name="scale"/>.</summary>
    public BitmapFont Get(GameFontRole role, float scale) => this.GetSet(scale).Resolve(role);

    /// <summary>Returns all role fonts for <paramref name="scale"/>, baking only when the scale differs from the last.</summary>
    public GameFontSet GetSet(float scale)
    {
        if (_fontSet is { } current && scale == this.Scale)
        {
            return current;
        }

        GameFontSet baked = _bake(scale);
        _fontSet?.Dispose();
        _fontSet = baked;
        this.Scale = scale;
        this.BakeCount++;
        return baked;
    }

    /// <summary>Drops the current fonts so the next <see cref="Get(float)"/> bakes afresh (the language changed).</summary>
    public void Invalidate()
    {
        _fontSet?.Dispose();
        _fontSet = null;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _fontSet?.Dispose();
        _fontSet = null;
    }
}
