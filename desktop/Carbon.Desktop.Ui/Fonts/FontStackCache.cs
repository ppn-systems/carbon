// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Ui.Fonts;

/// <summary>
/// Bakes one font per distinct face stack: every role that names the same files at the same sizes gets the same atlas.
/// Owns what it baked until <see cref="Release"/> hands it on, so a failed load frees it.
/// </summary>
internal sealed class FontStackCache : IDisposable
{
    private readonly List<(IReadOnlyList<LocaleFontFace> Stack, BitmapFont Font)> _baked = [];

    /// <summary>Returns the font of <paramref name="stack"/>, calling <paramref name="bake"/> only for a stack not seen yet.</summary>
    public BitmapFont Get(IReadOnlyList<LocaleFontFace> stack, Func<BitmapFont> bake) =>
        this.Find(stack, bake) ?? throw new InvalidOperationException("A role font must bake.");

    /// <summary>As <see cref="Get"/>, for a font that may not exist: a <see langword="null"/> bake is not remembered.</summary>
    public BitmapFont? Find(IReadOnlyList<LocaleFontFace> stack, Func<BitmapFont?> bake)
    {
        ArgumentNullException.ThrowIfNull(stack);
        ArgumentNullException.ThrowIfNull(bake);
        foreach ((IReadOnlyList<LocaleFontFace> known, BitmapFont font) in _baked)
        {
            if (Same(known, stack))
            {
                return font;
            }
        }

        BitmapFont? baked = bake();
        if (baked is not null)
        {
            _baked.Add((stack, baked));
        }

        return baked;
    }

    /// <summary>Gives up ownership: the fonts now belong to whoever holds them.</summary>
    public void Release() => _baked.Clear();

    /// <inheritdoc/>
    public void Dispose()
    {
        foreach ((_, BitmapFont font) in _baked)
        {
            font.Dispose();
        }

        _baked.Clear();
    }

    private static bool Same(IReadOnlyList<LocaleFontFace> a, IReadOnlyList<LocaleFontFace> b)
    {
        if (a.Count != b.Count)
        {
            return false;
        }

        for (int i = 0; i < a.Count; i++)
        {
            if (!string.Equals(a[i].File, b[i].File, StringComparison.Ordinal) || a[i].PixelSize != b[i].PixelSize)
            {
                return false;
            }
        }

        return true;
    }
}
