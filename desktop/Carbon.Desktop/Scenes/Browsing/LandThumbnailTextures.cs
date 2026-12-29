// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using Carbon.Desktop.Menu.Browsing;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.Textures;

namespace Carbon.Desktop.Scenes.Browsing;

/// <summary>The textures of the <see cref="LandThumbnails"/>: one per seed, freed with the page.</summary>
internal sealed class LandThumbnailTextures(Func<ulong, CancellationToken, LandPicture?> draw) : IDisposable
{
    private readonly LandThumbnails _thumbnails = new(draw);
    private readonly Dictionary<ulong, Texture2D> _textures = [];
    private IGraphicsDevice? _device;

    /// <summary>Gets the pictures behind the textures.</summary>
    public LandThumbnails Pictures => _thumbnails;

    /// <summary>Takes the device the textures are made on.</summary>
    public void Load(IGraphicsDevice device) => _device = device;

    /// <summary>Gets the texture of <paramref name="seed"/>; <see langword="null"/> until its picture is drawn.</summary>
    public ITexture? Of(ulong seed)
    {
        if (_textures.TryGetValue(seed, out Texture2D? made))
        {
            return made;
        }

        if (_device is not { Gl: { } gl, StateCache: { } state } || _thumbnails.Of(seed) is not { } pixels)
        {
            return null;
        }

        made = new Texture2D(gl, state, LandThumbnails.Side, LandThumbnails.Side, TextureFormat.Rgba8, TextureFilter.Linear);
        made.SetData(pixels);
        _textures.Add(seed, made);
        return made;
    }

    public void Dispose()
    {
        foreach (Texture2D texture in _textures.Values)
        {
            texture.Dispose();
        }

        _textures.Clear();
        _thumbnails.Dispose();
    }
}
