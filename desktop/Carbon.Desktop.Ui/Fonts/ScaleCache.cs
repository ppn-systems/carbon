// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Ui.Fonts;

/// <summary>Holds what was baked for one UI scale and bakes it again only when the scale changes, never per frame.</summary>
/// <param name="bake">Bakes for a UI scale (screen pixels per layout unit).</param>
public sealed class ScaleCache<T>(Func<float, T> bake) : IDisposable
    where T : class, IDisposable
{
    private readonly Func<float, T> _bake = bake ?? throw new ArgumentNullException(nameof(bake));

    /// <summary>Gets what was baked last, or <see langword="null"/> before the first <see cref="Get"/>.</summary>
    public T? Current { get; private set; }

    /// <summary>Gets the scale it was baked for.</summary>
    public float Scale { get; private set; }

    /// <summary>Gets how many times it has been baked.</summary>
    public int BakeCount { get; private set; }

    /// <summary>Gets what belongs to <paramref name="scale"/>.</summary>
    public T Get(float scale)
    {
        if (this.Current is { } current && scale == this.Scale)
        {
            return current;
        }

        T baked = _bake(scale);
        this.Current?.Dispose();
        this.Current = baked;
        this.Scale = scale;
        this.BakeCount++;
        return baked;
    }

    /// <summary>Drops what was baked so the next <see cref="Get"/> bakes afresh (the language changed).</summary>
    public void Invalidate()
    {
        this.Current?.Dispose();
        this.Current = null;
    }

    /// <inheritdoc/>
    public void Dispose() => this.Invalidate();
}
