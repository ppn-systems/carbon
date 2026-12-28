// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Menu.Browsing;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.Textures;

namespace Carbon.Desktop.Scenes.Browsing;

/// <summary>The one texture the land picture is shown from: written when the picture changes, freed with the page.</summary>
internal sealed class LandTexture : IDisposable
{
    private IGraphicsDevice? _device;
    private Texture2D? _texture;
    private LandPicture? _written;

    /// <summary>Gets the texture, once a picture was written.</summary>
    public ITexture? Value => _written is null ? null : _texture;

    /// <summary>Takes the device the texture is made on.</summary>
    public void Load(IGraphicsDevice device) => _device = device;

    /// <summary>Writes <paramref name="picture"/> unless the texture holds it already.</summary>
    public void Show(LandPicture? picture)
    {
        if (ReferenceEquals(picture, _written) || _device is not { Gl: { } gl, StateCache: { } state })
        {
            return;
        }

        if (picture is not null)
        {
            if (_texture is null || _texture.Width != (uint)picture.Side)
            {
                _texture?.Dispose();
                _texture = new Texture2D(gl, state, (uint)picture.Side, (uint)picture.Side, TextureFormat.Rgba8, TextureFilter.Linear);
            }

            _texture.SetData(picture.Pixels);
        }

        _written = picture;
    }

    public void Dispose()
    {
        _texture?.Dispose();
        _texture = null;
        _written = null;
    }
}
