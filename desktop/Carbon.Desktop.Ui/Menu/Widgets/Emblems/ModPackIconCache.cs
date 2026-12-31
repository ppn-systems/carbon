// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using Carbon.Graphics.Assets.Decoders;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.Textures;

namespace Carbon.Desktop.Ui.Menu.Widgets.Emblems;

/// <summary>
/// Lazy, cached <c>pack.png</c> icon texture loader with negative caching and size/dimension safety guards
/// (zero per-frame I/O or GPU uploads; safely falls back to procedural emblems on missing or invalid PNGs).
/// </summary>
internal sealed class ModPackIconCache : IDisposable
{
    internal const int MaxIconBytes = 256 * 1024;
    private const int MinDimension = 8;
    private const int MaxDimension = 256;

    private readonly Dictionary<string, Texture2D?> _entries = new(StringComparer.Ordinal);
    private bool _disposed;

    /// <summary>
    /// Returns a cached <see cref="Texture2D"/> for <paramref name="iconPath"/> or <see langword="null"/> when the
    /// path is absent, no graphics device is available, or decoding fails.
    /// </summary>
    public Texture2D? GetOrLoad(IGraphicsDevice? device, string? iconPath)
    {
        if (_disposed || device is null || string.IsNullOrWhiteSpace(iconPath))
        {
            return null;
        }

        string normalized = Path.GetFullPath(iconPath);
        if (_entries.TryGetValue(normalized, out Texture2D? cached))
        {
            return cached;
        }

        Texture2D? loaded = TryLoadTexture(device, normalized);
        _entries[normalized] = loaded;
        return loaded;
    }

    /// <summary>Disposes all cached GPU textures so a subsequent <see cref="GetOrLoad"/> picks up updated files.</summary>
    public void Clear()
    {
        foreach (Texture2D? tex in _entries.Values)
        {
            tex?.Dispose();
        }

        _entries.Clear();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (!_disposed)
        {
            this.Clear();
            _disposed = true;
        }
    }

    internal static Texture2D? TryLoadTexture(IGraphicsDevice device, string fullPath)
    {
        try
        {
            FileInfo info = new(fullPath);
            if (!info.Exists || info.Length <= 0 || info.Length > MaxIconBytes)
            {
                return null;
            }

            using FileStream stream = new(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            DecodedImage image = ImageDecoder.Decode(stream);
            if (!image.IsValid
                || image.Width < MinDimension
                || image.Height < MinDimension
                || image.Width > MaxDimension
                || image.Height > MaxDimension)
            {
                return null;
            }

            if (device.Gl is null || device.StateCache is null)
            {
                return null;
            }

            Texture2D? texture = null;
            try
            {
                texture = new Texture2D(
                    device.Gl,
                    device.StateCache,
                    (uint)image.Width,
                    (uint)image.Height,
                    TextureFormat.Rgba8,
                    TextureFilter.Nearest,
                    TextureWrap.ClampToEdge);
                texture.SetData(image.Pixels);
                Texture2D owned = texture;
                texture = null;
                return owned;
            }
            finally
            {
                texture?.Dispose();
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or InvalidOperationException or ArgumentException)
        {
            return null;
        }
    }
}
