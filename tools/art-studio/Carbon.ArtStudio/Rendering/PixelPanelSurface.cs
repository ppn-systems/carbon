// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.Textures;
using Silk.NET.OpenGL;

namespace Carbon.ArtStudio.Rendering;

/// <summary>
/// Renders a world panel into a low-resolution <see cref="RenderTarget2D"/> with <see cref="TextureFilter.Nearest"/>
/// and blits it with <see cref="BlitFramebufferFilter.Nearest"/> onto the main back buffer (ADR-051).
/// </summary>
internal sealed class PixelPanelSurface(IGraphicsDevice device) : IDisposable
{
    private RenderTarget2D? _target;
    private int _panelX;
    private int _panelY;
    private int _panelW;
    private int _panelH;
    private int _windowHeight;

    public Matrix4x4 Projection { get; private set; }

    public int LowWidth { get; private set; }

    public int LowHeight { get; private set; }

    public void Begin(int panelX, int panelY, int panelW, int panelH, int windowHeight, int pixelScale, ColorRgba clear)
    {
        int scale = Math.Max(1, pixelScale);
        int lowW = Math.Max(1, panelW / scale);
        int lowH = Math.Max(1, panelH / scale);

        _panelX = panelX;
        _panelY = panelY;
        _panelW = panelW;
        _panelH = panelH;
        _windowHeight = windowHeight;
        this.LowWidth = lowW;
        this.LowHeight = lowH;
        this.Projection = Matrix4x4.CreateOrthographicOffCenter(0f, lowW, lowH, 0f, -1f, 1f);

        if (_target is null || _target.Width != (uint)lowW || _target.Height != (uint)lowH)
        {
            _target?.Dispose();
            _target = new RenderTarget2D(device.Gl, device.StateCache, (uint)lowW, (uint)lowH, TextureFilter.Nearest);
        }

        _target.Bind();
        device.SetClearColor(new Vector4(clear.R / 255f, clear.G / 255f, clear.B / 255f, 1f));
        device.Clear(ClearBufferMask.ColorBufferBit);
    }

    public void BlitToScreen(int windowWidth, int windowHeight)
    {
        if (_target is null)
        {
            return;
        }

        GL gl = device.Gl;
        int dstY0 = _windowHeight - (_panelY + _panelH);
        int dstY1 = _windowHeight - _panelY;

        gl.BindFramebuffer(FramebufferTarget.ReadFramebuffer, _target.Handle);
        gl.BindFramebuffer(FramebufferTarget.DrawFramebuffer, 0);
        gl.BlitFramebuffer(
            0,
            0,
            (int)_target.Width,
            (int)_target.Height,
            _panelX,
            dstY0,
            _panelX + _panelW,
            dstY1,
            ClearBufferMask.ColorBufferBit,
            BlitFramebufferFilter.Nearest);

        gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
        device.StateCache.InvalidateFramebuffer(_target.Handle);
        device.StateCache.BindFramebuffer(0);
        device.SetViewport(0, 0, (uint)windowWidth, (uint)windowHeight);
    }

    public void Dispose() => _target?.Dispose();
}
