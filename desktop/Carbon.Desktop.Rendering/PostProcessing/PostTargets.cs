// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.Textures;

namespace Carbon.Desktop.Rendering.PostProcessing;

/// <summary>
/// The offscreen targets of the world (ADR-041): the scene, the light map and, for pixel art (ADR-051), the graded
/// picture. They are made on first use and again only when their size or filter changes.
/// </summary>
internal sealed class PostTargets(IGraphicsDevice device) : IDisposable
{
    private RenderTarget2D? _scene;
    private RenderTarget2D? _graded;
    private RenderTarget2D? _light;

    /// <summary>Gets the target the world renders into.</summary>
    public RenderTarget2D Scene => _scene!;

    /// <summary>Gets the target the lights render into.</summary>
    public RenderTarget2D Light => _light!;

    /// <summary>Gets the target of a graded low-resolution picture, or <see langword="null"/> before the first one.</summary>
    public RenderTarget2D? Graded => _graded;

    /// <summary>
    /// Makes the targets fit the viewport divided by <paramref name="pixelScale"/>. With a scale above 1 the scene and
    /// the graded picture sample nearest (ADR-051).
    /// </summary>
    /// <param name="plan">The active pass plan.</param>
    /// <param name="viewportWidth">Viewport width in pixels.</param>
    /// <param name="viewportHeight">Viewport height in pixels.</param>
    /// <param name="pixelScale">Integer down-scale of the world (1 = full resolution).</param>
    public void Fit(in PostPassPlan plan, int viewportWidth, int viewportHeight, int pixelScale)
    {
        (int width, int height) = PixelArtPolicy.SceneSize(viewportWidth, viewportHeight, pixelScale);
        bool lowResolution = pixelScale > 1;
        this.Ensure(ref _scene, (uint)width, (uint)height, lowResolution ? TextureFilter.Nearest : TextureFilter.Linear);
        if (lowResolution)
        {
            this.Ensure(ref _graded, (uint)width, (uint)height, TextureFilter.Nearest);
        }

        (uint lightWidth, uint lightHeight) = plan.LightMapSize(width, height);
        this.Ensure(ref _light, lightWidth, lightHeight, TextureFilter.Linear);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _scene?.Dispose();
        _graded?.Dispose();
        _light?.Dispose();
    }

    private void Ensure(ref RenderTarget2D? target, uint width, uint height, TextureFilter filter)
    {
        if (width == 0 || height == 0 || (target is not null && target.Width == width && target.Height == height && target.Texture.Filter == filter))
        {
            return;
        }

        target?.Dispose();
        target = new RenderTarget2D(device.Gl, device.StateCache, width, height, filter);
    }
}
