// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Ui.Fonts;

/// <summary>
/// Holds the number faces of the world, baked again only when the UI scale or the language changes. The menus never ask,
/// so they never bake them.
/// </summary>
public sealed class NumberFontCache : IDisposable
{
    private readonly Func<float, NumberFontSet> _bake;
    private NumberFontSet? _set;
    private float _scale;

    /// <summary>Initializes a new instance of the <see cref="NumberFontCache"/> class.</summary>
    /// <param name="bake">Bakes the faces for a UI scale.</param>
    public NumberFontCache(Func<float, NumberFontSet> bake) => _bake = bake ?? throw new ArgumentNullException(nameof(bake));

    /// <summary>Gets the faces for <paramref name="scale"/>.</summary>
    public NumberFontSet Get(float scale)
    {
        if (_set is { } current && scale == _scale)
        {
            return current;
        }

        NumberFontSet baked = _bake(scale);
        _set?.Dispose();
        _set = baked;
        _scale = scale;
        return baked;
    }

    /// <summary>Drops the faces so the next <see cref="Get"/> bakes afresh.</summary>
    public void Invalidate()
    {
        _set?.Dispose();
        _set = null;
    }

    /// <inheritdoc/>
    public void Dispose() => this.Invalidate();
}
