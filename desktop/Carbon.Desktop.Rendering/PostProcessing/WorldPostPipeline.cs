// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.States;
using Carbon.Graphics.OpenGL.Textures;
using Silk.NET.OpenGL;
using GlShader = Carbon.Graphics.OpenGL.Shaders.Shader;
using VertexArray = Carbon.Graphics.OpenGL.Buffers.VertexArray;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Rendering.Atmospherics;

namespace Carbon.Desktop.Rendering.PostProcessing;

/// <summary>
/// The world's offscreen targets and its single composite pass (ADR-041). The world renders into a full-resolution
/// scene target; lights render additively into a half-resolution light map cleared to the ambient colour; one
/// full-screen triangle then writes <c>grade(scene × light) + bloom</c>, vignetted and dithered, to the back buffer.
/// The light map stores half the light so torches can push the scene up to 2× (warm, overbright pools at night).
/// Targets are created on first use and again only when the viewport size changes; frames allocate nothing.
/// </summary>
internal sealed class WorldPostPipeline : IDisposable
{
    private const string VertexSource = """
        #version 330 core
        void main()
        {
            vec2 p = vec2(float((gl_VertexID << 1) & 2), float(gl_VertexID & 2));
            gl_Position = vec4((p * 2.0) - 1.0, 0.0, 1.0);
        }
        """;

    private const string FragmentTemplate = """
        #version 330 core
        uniform sampler2D uScene;
        uniform sampler2D uLight;
        uniform vec2 uViewport;
        uniform vec2 uLightTexel;
        uniform vec3 uLift;
        uniform vec3 uGain;
        uniform vec3 uAmbient;
        uniform float uContrast;
        uniform float uSaturation;
        uniform float uVignette;
        uniform float uBloom;
        uniform float uAmbientLuma;
        uniform float uPixelSize;
        uniform int uHasLightMap;
        out vec4 FragColor;

        const vec3 kFlame[4] = vec3[](FLAME_COLORS);

        const vec2 kBloomDirs[6] = vec2[](
            vec2(1.0, 0.0),
            vec2(0.5, 0.8660254),
            vec2(-0.5, 0.8660254),
            vec2(-1.0, 0.0),
            vec2(-0.5, -0.8660254),
            vec2(0.5, -0.8660254)
        );

        vec3 overbright(vec2 uv)
        {
            return max((texture(uLight, uv).rgb * 2.0) - 1.0, 0.0);
        }

        void main()
        {
            vec2 uv = gl_FragCoord.xy / uViewport;
            vec3 scene = texture(uScene, uv).rgb;
            // A flame is its own light: its colours reach the screen as drawn, at every hour and in every weather.
            for (int i = 0; i < 4; i++)
            {
                if (all(lessThan(abs(scene - kFlame[i]), vec3(0.5 / 255.0))))
                {
                    FragColor = vec4(scene, 1.0);
                    return;
                }
            }

            vec3 light = uHasLightMap != 0 ? texture(uLight, uv).rgb * 2.0 : uAmbient;
            vec3 c = scene * light;
            // How much a point light (not the ambient) lights this pixel: lit pools keep their colour at night.
            float lit = uHasLightMap != 0 ? clamp((dot(light, vec3(0.2126, 0.7152, 0.0722)) - uAmbientLuma) * 2.5, 0.0, 1.0) : 0.0;

            if (uBloom > 0.0)
            {
                // Light bloom: 12 bilinear taps on two rings of the half-res light map (a wide, soft halo).
                vec3 b = vec3(0.0);
                for (int i = 0; i < 6; i++)
                {
                    vec2 d = kBloomDirs[i] * uLightTexel;
                    b += overbright(uv + (d * 6.0));
                    b += overbright(uv + (vec2(-d.y, d.x) * 14.0)) * 0.6;
                }

                c += b * (uBloom / 9.6);
            }

            // Soft shoulder on luminance (hue kept): lit snow rolls off toward white instead of clipping flat.
            float lum = dot(c, vec3(0.2126, 0.7152, 0.0722));
            if (lum > 0.7)
            {
                float d = lum - 0.7;
                float rolled = 0.7 + ((0.3 * d) / (d + 0.3));
                c *= rolled / lum;
            }

            // Where a lamp lights a pixel the grade of the hour steps back, so that firelight stays warm at dusk and night.
            vec3 lift = uLift * (1.0 - (0.6 * lit));
            vec3 gain = mix(uGain, vec3(1.0), 0.6 * lit);
            c = lift + (c * (gain - lift));
            c = ((c - 0.5) * uContrast) + 0.5;
            float luma = dot(c, vec3(0.2126, 0.7152, 0.0722));
            c = mix(vec3(luma), c, mix(uSaturation, max(uSaturation, 1.04), lit));

            vec2 q = (uv - 0.5) * vec2(uViewport.x / uViewport.y, 1.0);
            float v = smoothstep(0.42, 1.05, length(q));
            c *= 1.0 - (uVignette * v);

            // Half-LSB interleaved gradient dither so dark night gradients do not band in 8-bit without SFU trig.
            vec2 cell = uPixelSize > 1.0 ? floor(gl_FragCoord.xy / uPixelSize) : gl_FragCoord.xy;
            float n = fract(52.9829189 * fract(dot(cell, vec2(0.06711056, 0.00583715))));
            c += (n - 0.5) / 255.0;
            FragColor = vec4(clamp(c, 0.0, 1.0), 1.0);
        }
        """;
    /// <summary>Gets the fragment shader, with the colours of <see cref="FlamePalette"/> written into it.</summary>
    internal static string FragmentSource { get; } =
        FragmentTemplate.Replace("FLAME_COLORS", FlameConstants(), StringComparison.Ordinal);


    // Share of the light map's averaged overbright halo added on High (LearnOpenGL suggests 0.03–0.15 for HDR bloom;
    // this source is already only the overbright light, so it can be stronger).
    private const float BloomStrength = 0.3f;

    private readonly IGraphicsDevice _device;
    private readonly GlShader _shader;
    private readonly VertexArray _emptyVao;
    private readonly int _uViewport;
    private readonly int _uLightTexel;
    private readonly int _uLift;
    private readonly int _uGain;
    private readonly int _uAmbient;
    private readonly int _uContrast;
    private readonly int _uSaturation;
    private readonly int _uVignette;
    private readonly int _uBloom;
    private readonly int _uAmbientLuma;
    private readonly int _uPixelSize;
    private readonly int _uHasLightMap;
    private RenderTarget2D? _scene;
    private RenderTarget2D? _gradedScene;
    private RenderTarget2D? _light;
    private bool _hasUniformCache;
    private Vector2 _lastViewport;
    private Vector2 _lastLightTexel;
    private Vector3 _lastLift;
    private Vector3 _lastGain;
    private Vector3 _lastAmbient;
    private float _lastContrast;
    private float _lastSaturation;
    private float _lastVignette;
    private float _lastBloom;
    private float _lastAmbientLuma;
    private float _lastPixelSize;
    private int _lastHasLightMap;
    private bool _disposed;

    /// <summary>Initializes a new instance of the <see cref="WorldPostPipeline"/> class (compiles the composite shader).</summary>
    /// <param name="device">The graphics device.</param>
    public WorldPostPipeline(IGraphicsDevice device)
    {
        _device = device ?? throw new ArgumentNullException(nameof(device));
        _shader = new GlShader(device.Gl, device.StateCache, VertexSource, FragmentSource);
        _emptyVao = new VertexArray(device.Gl, device.StateCache);
        _shader.Bind();
        _shader.SetUniform(_shader.GetUniformLocation("uScene"), 0);
        _shader.SetUniform(_shader.GetUniformLocation("uLight"), 1);
        _uViewport = _shader.GetUniformLocation("uViewport");
        _uLightTexel = _shader.GetUniformLocation("uLightTexel");
        _uLift = _shader.GetUniformLocation("uLift");
        _uGain = _shader.GetUniformLocation("uGain");
        _uAmbient = _shader.GetUniformLocation("uAmbient");
        _uContrast = _shader.GetUniformLocation("uContrast");
        _uSaturation = _shader.GetUniformLocation("uSaturation");
        _uVignette = _shader.GetUniformLocation("uVignette");
        _uBloom = _shader.GetUniformLocation("uBloom");
        _uAmbientLuma = _shader.GetUniformLocation("uAmbientLuma");
        _uPixelSize = _shader.GetUniformLocation("uPixelSize");
        _uHasLightMap = _shader.GetUniformLocation("uHasLightMap");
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
        (int sceneWidth, int sceneHeight) = PixelArtPolicy.SceneSize(viewportWidth, viewportHeight, pixelScale);
        int scale = Math.Max(1, pixelScale);
        TextureFilter sceneFilter = scale > 1 ? TextureFilter.Nearest : TextureFilter.Linear;
        this.Ensure(ref _scene, (uint)sceneWidth, (uint)sceneHeight, sceneFilter);
        if (scale > 1)
        {
            this.Ensure(ref _gradedScene, (uint)sceneWidth, (uint)sceneHeight, TextureFilter.Nearest);
        }

        (uint lw, uint lh) = plan.LightMapSize(sceneWidth, sceneHeight);
        this.Ensure(ref _light, lw, lh, TextureFilter.Linear);
        _scene!.Bind();
        _device.SetClearColor(in clear);
        _device.Clear(ClearBufferMask.ColorBufferBit);
    }

    /// <summary>Binds the light map and clears it to the ambient light (stored halved, see the class remarks).</summary>
    /// <param name="ambient">Ambient light, 0..1 per channel.</param>
    public void BeginLightMap(Vector3 ambient)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _light!.Bind();
        Vector3 half = Vector3.Clamp(ambient, Vector3.Zero, Vector3.One) * 0.5f;
        _device.SetClearColor(new Vector4(half, 1f));
        _device.Clear(ClearBufferMask.ColorBufferBit);
    }

    /// <summary>Composites the scene and light map onto the back buffer with one full-screen triangle.</summary>
    /// <param name="plan">The active pass plan.</param>
    /// <param name="grade">The colour grade (ignored unless the plan grades).</param>
    /// <param name="ambient">The ambient light the light map was cleared to.</param>
    /// <param name="viewportWidth">Viewport width in pixels.</param>
    /// <param name="viewportHeight">Viewport height in pixels.</param>
    /// <param name="pixelScale">The down-scale the scene was rendered at (1 = full resolution).</param>
    /// <param name="hasLightMap">Whether active point lights populated the light map this frame.</param>
    public void Composite(in PostPassPlan plan, in ColorGrade grade, Vector3 ambient, int viewportWidth, int viewportHeight, int pixelScale, bool hasLightMap = true)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        GlStateCache cache = _device.StateCache;

        // Never a 0 (or negative, wrapped to a huge uint) viewport, nor a 0 uViewport the shader divides by.
        viewportWidth = Math.Max(1, viewportWidth);
        viewportHeight = Math.Max(1, viewportHeight);
        int scale = Math.Max(1, pixelScale);
        bool lowResComposite = scale > 1 && _gradedScene is not null;

        int targetWidth;
        int targetHeight;
        if (lowResComposite)
        {
            _gradedScene!.Bind();
            targetWidth = (int)_gradedScene.Width;
            targetHeight = (int)_gradedScene.Height;
        }
        else
        {
            cache.BindFramebuffer(0);
            _device.SetViewport(0, 0, (uint)viewportWidth, (uint)viewportHeight);
            targetWidth = viewportWidth;
            targetHeight = viewportHeight;
        }

        ColorGrade g = plan.ColorGrading ? grade : ColorGrade.Identity;
        Vector3 a = Vector3.Clamp(ambient, Vector3.Zero, Vector3.One);
        Vector2 viewportVec = new(targetWidth, targetHeight);
        Vector2 lightTexelVec = new(1f / _light!.Width, 1f / _light.Height);
        float vignetteVal = plan.Vignette ? g.Vignette : 0f;
        float bloomVal = plan.Bloom && hasLightMap ? BloomStrength : 0f;
        float ambientLuma = Vector3.Dot(a, new Vector3(0.2126f, 0.7152f, 0.0722f));
        float effectivePixelSize = lowResComposite ? 1f : scale;
        int hasLightMapInt = hasLightMap ? 1 : 0;

        _shader.Bind();
        if (!_hasUniformCache || _lastViewport != viewportVec)
        {
            _shader.SetUniform(_uViewport, in viewportVec);
            _lastViewport = viewportVec;
        }

        if (!_hasUniformCache || _lastLightTexel != lightTexelVec)
        {
            _shader.SetUniform(_uLightTexel, in lightTexelVec);
            _lastLightTexel = lightTexelVec;
        }

        if (!_hasUniformCache || _lastLift != g.Lift)
        {
            _shader.SetUniform(_uLift, g.Lift);
            _lastLift = g.Lift;
        }

        if (!_hasUniformCache || _lastGain != g.Gain)
        {
            _shader.SetUniform(_uGain, g.Gain);
            _lastGain = g.Gain;
        }

        if (!_hasUniformCache || _lastAmbient != a)
        {
            _shader.SetUniform(_uAmbient, in a);
            _lastAmbient = a;
        }

        if (!_hasUniformCache || _lastContrast != g.Contrast)
        {
            _shader.SetUniform(_uContrast, g.Contrast);
            _lastContrast = g.Contrast;
        }

        if (!_hasUniformCache || _lastSaturation != g.Saturation)
        {
            _shader.SetUniform(_uSaturation, g.Saturation);
            _lastSaturation = g.Saturation;
        }

        if (!_hasUniformCache || _lastVignette != vignetteVal)
        {
            _shader.SetUniform(_uVignette, vignetteVal);
            _lastVignette = vignetteVal;
        }

        if (!_hasUniformCache || _lastBloom != bloomVal)
        {
            _shader.SetUniform(_uBloom, bloomVal);
            _lastBloom = bloomVal;
        }

        if (!_hasUniformCache || _lastAmbientLuma != ambientLuma)
        {
            _shader.SetUniform(_uAmbientLuma, ambientLuma);
            _lastAmbientLuma = ambientLuma;
        }

        if (!_hasUniformCache || _lastPixelSize != effectivePixelSize)
        {
            _shader.SetUniform(_uPixelSize, effectivePixelSize);
            _lastPixelSize = effectivePixelSize;
        }

        if (!_hasUniformCache || _lastHasLightMap != hasLightMapInt)
        {
            _shader.SetUniform(_uHasLightMap, hasLightMapInt);
            _lastHasLightMap = hasLightMapInt;
        }

        _hasUniformCache = true;

        _scene!.Texture.Bind(0);
        if (hasLightMap)
        {
            _light.Texture.Bind(1);
        }

        cache.SetBlendState(BlendState.Opaque);
        cache.SetDepthStencilState(DepthStencilState.None);
        _emptyVao.Bind();
        _device.DrawArrays(PrimitiveType.Triangles, 0, 3);

        if (lowResComposite)
        {
            GL gl = _device.Gl;
            gl.BindFramebuffer(FramebufferTarget.ReadFramebuffer, _gradedScene!.Handle);
            gl.BindFramebuffer(FramebufferTarget.DrawFramebuffer, 0);
            gl.BlitFramebuffer(
                0,
                0,
                (int)_gradedScene.Width,
                (int)_gradedScene.Height,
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
            _scene?.Dispose();
            _gradedScene?.Dispose();
            _light?.Dispose();
            _emptyVao.Dispose();
            _shader.Dispose();
        }
    }

    private static string FlameConstants()
    {
        ReadOnlySpan<ColorRgba> colors = FlamePalette.Colors;
        string[] vectors = new string[colors.Length];
        for (int i = 0; i < colors.Length; i++)
        {
            vectors[i] = $"vec3({colors[i].R}.0, {colors[i].G}.0, {colors[i].B}.0) / 255.0";
        }

        return string.Join(", ", vectors);
    }

    private void Ensure(ref RenderTarget2D? target, uint width, uint height, TextureFilter filter)
    {
        if (width == 0 || height == 0 || (target is not null && target.Width == width && target.Height == height && target.Texture.Filter == filter))
        {
            return;
        }

        target?.Dispose();
        target = new RenderTarget2D(_device.Gl, _device.StateCache, width, height, filter);
    }
}
