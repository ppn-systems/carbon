// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.States;
using Carbon.Graphics.OpenGL.Textures;
using Silk.NET.OpenGL;

namespace Carbon.Graphics.Batching.ArtPixels;

/// <summary>
/// The low-resolution transparent picture a geometry pass paints its art pixels into, and the one quad that lays it over
/// the window with hard edges. The picture keeps its colours multiplied by their alpha, so an edge carries no fringe.
/// </summary>
internal sealed class ArtPixelSurface : IDisposable
{
    /// <summary>Gets the blend of everything painted into the picture.</summary>
    public static readonly BlendState PaintBlend = new(
        BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha, BlendingFactor.One, BlendingFactor.OneMinusSrcAlpha);

    private static readonly BlendState s_lay = new(
        BlendingFactor.One, BlendingFactor.OneMinusSrcAlpha, BlendingFactor.One, BlendingFactor.OneMinusSrcAlpha);

    private readonly IGraphicsDevice _device;
    private SpriteBatch? _sprites;
    private RenderTarget2D? _picture;
    private uint _window;
    private (int X, int Y, uint Width, uint Height) _viewport;

    public ArtPixelSurface(IGraphicsDevice device) => _device = device;

    /// <summary>Turns painting to the picture of <paramref name="grid"/>, cleared when <paramref name="fresh"/>.</summary>
    public void Bind(in ArtPixelGrid grid, bool fresh)
    {
        GlStateCache state = _device.StateCache;
        _window = state.Framebuffer;
        _viewport = state.Viewport;
        if (_picture is null || _picture.Width != grid.Columns || _picture.Height != grid.Rows)
        {
            _picture?.Dispose();
            _picture = new RenderTarget2D(_device.Gl, state, (uint)grid.Columns, (uint)grid.Rows, TextureFilter.Nearest);
        }

        _picture.Bind();
        if (fresh)
        {
            _device.SetClearColor(Vector4.Zero);
            _device.Clear(ClearBufferMask.ColorBufferBit);
        }
    }

    /// <summary>Turns painting back to where it was before <see cref="Bind"/>.</summary>
    public void Unbind()
    {
        _device.StateCache.BindFramebuffer(_window);
        _device.StateCache.SetViewport(_viewport.X, _viewport.Y, _viewport.Width, _viewport.Height);
    }

    /// <summary>Lays the squares from <paramref name="first"/> up to <paramref name="end"/> of the picture over the window.</summary>
    public void Lay(in ArtPixelGrid grid, (int Column, int Row) first, (int Column, int Row) end)
    {
        if (_picture is null || end.Column <= first.Column || end.Row <= first.Row)
        {
            return;
        }

        _sprites ??= new SpriteBatch(_device);
        _sprites.Begin(blendState: s_lay, transformMatrix: Camera.ScreenProjection.TopLeft(grid.Width, grid.Height));
        _sprites.Draw(
            _picture.Texture,
            new Vector2(first.Column * grid.Cell, first.Row * grid.Cell),
            new RectangleF(first.Column, first.Row, end.Column - first.Column, end.Row - first.Row),
            ColorRgba.White,
            0f,
            Vector2.Zero,
            new Vector2(grid.Cell, grid.Cell));
        _sprites.End();
    }

    public void Dispose()
    {
        _picture?.Dispose();
        _picture = null;
        _sprites?.Dispose();
        _sprites = null;
    }
}
