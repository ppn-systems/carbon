// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.States;
using Carbon.Graphics.OpenGL.Textures;
using Silk.NET.OpenGL;

namespace Carbon.App.Rendering.PostProcessing;

/// <summary>
/// The order of the world's post pass (ADR-041). The world renders into a full-resolution scene target; lights render
/// additively into a half-resolution light map cleared to black; one composite then adds the ambient and draws the two
/// onto the back buffer. The map holds <see cref="LightMapRange.Held"/> at a full channel, so that fires that overlap keep
/// their colour (warm, overbright pools at night). Pixel art composites at the low resolution and scales the graded
/// picture up (ADR-051). Frames allocate nothing.
/// </summary>
internal sealed class WorldPostPipeline : IDisposable
{
    private readonly IGraphicsDevice _device;
    private readonly CompositeShader _composite;
    private readonly PostTargets _targets;
    private Vector3 _mapAmbient;
    private bool _disposed;

    /// <summary>Initializes a new instance of the <see cref="WorldPostPipeline"/> class (compiles the composite shader).</summary>
    /// <param name="device">The graphics device.</param>
    public WorldPostPipeline(IGraphicsDevice device)
    {
        _device = device ?? throw new ArgumentNullException(nameof(device));
        _composite = new CompositeShader(device);
        _targets = new PostTargets(device);
    }

    /// <summary>
    /// Binds the scene target (created or resized to the viewport divided by <paramref name="pixelScale"/>) and clears it
    /// to <paramref name="clear"/>. With a scale above 1 the targets sample nearest (ADR-051).
    /// </summary>
    /// <param name="plan">The active pass plan.</param>
    /// <param name="viewportWidth">Viewport width in pixels.</param>
    /// <param name="viewportHeight">Viewport height in pixels.</param>
    /// <param name="pixelScale">Integer down-scale of the world (1 = full resolution).</param>
    /// <param name="clear">Clear colour.</param>
    public void BeginScene(in PostPassPlan plan, int viewportWidth, int viewportHeight, int pixelScale, in Vector4 clear)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _targets.Fit(in plan, viewportWidth, viewportHeight, pixelScale);
        _targets.Scene.Bind();
        _device.SetClearColor(in clear);
        _device.Clear(ClearBufferMask.ColorBufferBit);
    }

    /// <summary>
    /// Binds the light map and clears it to black: the map holds the lamps alone. The ambient is kept for
    /// <see cref="Composite"/> to add, as a map with this much headroom would store it too coarsely.
    /// </summary>
    /// <param name="ambient">The ambient light under the lamps, 0..1 per channel.</param>
    public void BeginLightMap(Vector3 ambient)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _mapAmbient = ambient;
        _targets.Light.Bind();
        _device.SetClearColor(new Vector4(0f, 0f, 0f, 1f));
        _device.Clear(ClearBufferMask.ColorBufferBit);
    }

    /// <summary>Composites the scene and light map onto the back buffer with one full-screen triangle.</summary>
    /// <param name="plan">The active pass plan.</param>
    /// <param name="grade">The colour grade (ignored unless the plan grades).</param>
    /// <param name="ambient">The ambient light of a frame without a light map.</param>
    /// <param name="viewportWidth">Viewport width in pixels.</param>
    /// <param name="viewportHeight">Viewport height in pixels.</param>
    /// <param name="pixelScale">The down-scale the scene was rendered at (1 = full resolution).</param>
    /// <param name="hasLightMap">Whether active point lights populated the light map this frame.</param>
    public void Composite(
        in PostPassPlan plan, in ColorGrade grade, Vector3 ambient, int viewportWidth, int viewportHeight, int pixelScale, bool hasLightMap)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        GlStateCache cache = _device.StateCache;

        // Never a 0 (or negative, wrapped to a huge uint) viewport, nor a 0 uViewport the shader divides by.
        viewportWidth = Math.Max(1, viewportWidth);
        viewportHeight = Math.Max(1, viewportHeight);
        int scale = Math.Max(1, pixelScale);
        RenderTarget2D? graded = scale > 1 ? _targets.Graded : null;

        Vector2 target;
        if (graded is not null)
        {
            graded.Bind();
            target = new Vector2(graded.Width, graded.Height);
        }
        else
        {
            cache.BindFramebuffer(0);
            _device.SetViewport(0, 0, (uint)viewportWidth, (uint)viewportHeight);
            target = new Vector2(viewportWidth, viewportHeight);
        }

        RenderTarget2D light = _targets.Light;
        Vector3 under = hasLightMap ? _mapAmbient : ambient;
        _composite.Use(in plan, in grade, under, hasLightMap, target, new Vector2(light.Width, light.Height), graded is not null ? 1f : scale);
        _composite.Draw(_targets.Scene.Texture, hasLightMap ? light.Texture : null);

        if (graded is not null)
        {
            GL gl = _device.Gl;
            gl.BindFramebuffer(FramebufferTarget.ReadFramebuffer, graded.Handle);
            gl.BindFramebuffer(FramebufferTarget.DrawFramebuffer, 0);
            gl.BlitFramebuffer(
                0,
                0,
                (int)graded.Width,
                (int)graded.Height,
                0,
                0,
                viewportWidth,
                viewportHeight,
                ClearBufferMask.ColorBufferBit,
                BlitFramebufferFilter.Nearest);
            cache.BindFramebuffer(0);
            _device.SetViewport(0, 0, (uint)viewportWidth, (uint)viewportHeight);
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (!_disposed)
        {
            _disposed = true;
            _targets.Dispose();
            _composite.Dispose();
        }
    }
}
