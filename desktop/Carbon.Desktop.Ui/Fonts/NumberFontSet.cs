// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Ui.Fonts;

/// <summary>
/// The faces of the numbers over the world, each baked at the size it is drawn at, for one language and UI scale. Small
/// numbers use <see cref="GameFontSet.Numeric"/>.
/// </summary>
public sealed class NumberFontSet : IDisposable
{
    /// <summary>Initializes a new instance that owns both fonts.</summary>
    public NumberFontSet(BitmapFont medium, BitmapFont large)
    {
        ArgumentNullException.ThrowIfNull(medium);
        ArgumentNullException.ThrowIfNull(large);
        this.Medium = medium;
        this.Large = large;
    }

    /// <summary>Gets the face of damage, heals and words: 24 units.</summary>
    public BitmapFont Medium { get; }

    /// <summary>Gets the face of a critical hit: 40 units, ASCII only.</summary>
    public BitmapFont Large { get; }

    /// <inheritdoc/>
    public void Dispose()
    {
        this.Medium.Dispose();
        if (!ReferenceEquals(this.Large, this.Medium))
        {
            this.Large.Dispose();
        }
    }
}
