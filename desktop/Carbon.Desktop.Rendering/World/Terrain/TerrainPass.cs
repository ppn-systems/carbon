// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.World.Weathering;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.States;
using GlShader = Carbon.Graphics.OpenGL.Shaders.Shader;

namespace Carbon.Desktop.Rendering.World.Terrain;

/// <summary>The shader state of the terrain pass: its program, the camera and the wind.</summary>
internal sealed class TerrainPass : IDisposable
{
    private const float DefaultArtPixel = 1.5f;

    private readonly GlStateCache _stateCache;
    private readonly GlShader _shader;
    private readonly int _uViewProjLocation;
    private readonly int _uWindLocation;
    private readonly int _uWeatherLocation;
    private readonly int _uSkyLocation;
    private Vector3 _weather;
    private Vector3 _sky = SkyShine.Of(Vector3.One);
    private Vector3 _wind = new(0f, 0f, DefaultArtPixel);
    private bool _hasBegun;

    /// <summary>Initializes a new instance of the <see cref="TerrainPass"/> class.</summary>
    public TerrainPass(IGraphicsDevice device)
    {
        ArgumentNullException.ThrowIfNull(device);
        _stateCache = device.StateCache;
        _shader = TerrainShader.Create(device.Gl, _stateCache);
        _uViewProjLocation = _shader.GetUniformLocation("uViewProjection");
        _uWindLocation = _shader.GetUniformLocation(TerrainShader.WindUniform);
        _uWeatherLocation = _shader.GetUniformLocation(TerrainShader.WeatherUniform);
        _uSkyLocation = _shader.GetUniformLocation(TerrainShader.SkyUniform);
    }

    /// <summary>Gets whether <see cref="Begin"/> has run and <see cref="End"/> has not.</summary>
    public bool HasBegun => _hasBegun;

    /// <summary>Sets the wind that bends the baked plants from the next <see cref="Begin"/> on.</summary>
    public void SetWind(float time, float strength, float artPixel) =>
        _wind = new Vector3(time, strength, artPixel > 0f ? artPixel : DefaultArtPixel);

    /// <summary>
    /// Sets what the weather has left on the baked ground, and the light of the sky whose hue wet paving gives back, from
    /// the next <see cref="Begin"/> on; nothing bakes.
    /// </summary>
    public void SetWeather(in GroundWeather ground, Vector3 ambient, bool shines = true)
    {
        _weather = new Vector3(ground.Wet, ground.Sand, ground.Snow);
        _sky = shines ? SkyShine.Of(ambient) : default; // no tint: wet stone only darkens
    }

    /// <summary>Binds the shader and the camera.</summary>
    public void Begin(in Matrix4x4 viewProjection)
    {
        if (_hasBegun)
        {
            throw new InvalidOperationException("The terrain pass cannot begin again before it ends.");
        }

        _shader.Bind();
        _shader.SetUniform(_uViewProjLocation, in viewProjection);
        _shader.SetUniform(_uWindLocation, in _wind);
        _shader.SetUniform(_uWeatherLocation, in _weather);
        _shader.SetUniform(_uSkyLocation, in _sky);

        _stateCache.SetBlendState(BlendState.NonPremultiplied);
        _hasBegun = true;
    }

    /// <summary>Ends the pass.</summary>
    public void End()
    {
        if (!_hasBegun)
        {
            throw new InvalidOperationException("The terrain pass ended without beginning.");
        }

        _hasBegun = false;
    }

    /// <inheritdoc/>
    public void Dispose() => _shader.Dispose();
}
