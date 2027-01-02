// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.App.Rendering.Common.LightingAndWeather;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.States;
using Carbon.Graphics.OpenGL.Textures;
using Silk.NET.OpenGL;
using GlShader = Carbon.Graphics.OpenGL.Shaders.Shader;
using VertexArray = Carbon.Graphics.OpenGL.Buffers.VertexArray;

namespace Carbon.App.Rendering.PostProcessing;

/// <summary>
/// The program of the composite pass (ADR-041): its text, its inputs and the full-screen triangle it is drawn with. It
/// writes <c>grade(scene × light) + bloom</c>, vignetted and dithered. The light is the ambient plus the light map, which
/// holds only the lamps, scaled by <see cref="LightMapRange"/>, and is limited by its strongest channel with its hue kept.
/// </summary>
internal sealed class CompositeShader : IDisposable
{
    private const string VertexSource = """
        void main()
        {
            vec2 p = vec2(float((gl_VertexID << 1) & 2), float(gl_VertexID & 2));
            gl_Position = vec4((p * 2.0) - 1.0, 0.0, 1.0);
        }
        """;

    private const string FragmentTemplate = """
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

        // The ambient and the lamps at a pixel of the map, limited by the strongest channel so that the hue stays. The limit
        // begins at the highest light one lamp at full strength reaches over this ambient, so one lamp is never touched.
        vec3 mapLight(vec2 uv, vec3 ambient, float knee)
        {
            vec3 light = ambient + (texture(uLight, uv).rgb * LIGHT_HELD);
            float peak = max(light.r, max(light.g, light.b));
            if (peak <= knee)
            {
                return light;
            }

            float room = LIGHT_CEILING - knee;
            float over = peak - knee;
            return light * ((knee + ((room * over) / (over + room))) / peak);
        }

        vec3 overbright(vec2 uv, vec3 ambient, float knee)
        {
            return max(mapLight(uv, ambient, knee) - 1.0, 0.0);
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

            // The ambient in the steps of 2/255 it had while the map was cleared to it (far from a lamp nothing changed), and
            // where the limit begins over it: the same for every tap of the bloom.
            vec3 ambient = floor((uAmbient * 127.5) + 0.5) / 127.5;
            float knee = min(LIGHT_CEILING, max(ambient.r, max(ambient.g, ambient.b)) + LAMP_PEAK);
            vec3 light = uHasLightMap != 0 ? mapLight(uv, ambient, knee) : uAmbient;
            vec3 c = scene * light;
            // How much a point light (not the ambient) lights this pixel: lit pools keep their colour at night.
            float lit = uHasLightMap != 0 ? clamp((dot(light, LUMA_WEIGHTS) - uAmbientLuma) * 2.5, 0.0, 1.0) : 0.0;

            if (uBloom > 0.0)
            {
                // Light bloom: 12 bilinear taps on two rings of the half-res light map (a wide, soft halo).
                vec3 b = vec3(0.0);
                for (int i = 0; i < 6; i++)
                {
                    vec2 d = kBloomDirs[i] * uLightTexel;
                    b += overbright(uv + (d * 6.0), ambient, knee);
                    b += overbright(uv + (vec2(-d.y, d.x) * 14.0), ambient, knee) * 0.6;
                }

                c += b * (uBloom / 9.6);
            }

            // Soft shoulder on luminance (hue kept): lit snow rolls off toward white instead of clipping flat.
            float lum = dot(c, LUMA_WEIGHTS);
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
            float luma = dot(c, LUMA_WEIGHTS);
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

    /// <summary>
    /// Gets the fragment shader, with the colours of <see cref="FlamePalette"/>, the weights of
    /// <see cref="ColorGrade.LumaWeights"/> and the scale of <see cref="LightMapRange"/> written into it.
    /// </summary>
    internal static string FragmentSource { get; } = FragmentTemplate
        .Replace("FLAME_COLORS", FlameConstants(), StringComparison.Ordinal)
        .Replace("LUMA_WEIGHTS", Constant(ColorGrade.LumaWeights), StringComparison.Ordinal)
        .Replace("LIGHT_HELD", Constant(LightMapRange.Held), StringComparison.Ordinal)
        .Replace("LIGHT_CEILING", Constant(LightMapRange.Ceiling), StringComparison.Ordinal)
        .Replace("LAMP_PEAK", Constant(LightMapRange.LampPeak), StringComparison.Ordinal);

    // Share of the light map's averaged overbright halo added on High (LearnOpenGL suggests 0.03–0.15 for HDR bloom;
    // this source is already only the overbright light, so it can be stronger).
    private const float BloomStrength = 0.3f;

    // The texture units the program reads its two pictures from.
    private const int SceneUnit = 0;
    private const int LightUnit = 1;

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

    /// <summary>Initializes a new instance of the <see cref="CompositeShader"/> class (compiles the program).</summary>
    /// <param name="device">The graphics device.</param>
    public CompositeShader(IGraphicsDevice device)
    {
        _device = device;
        _shader = new GlShader(device, VertexSource, FragmentSource);
        _emptyVao = new VertexArray(device.Gl, device.StateCache);
        _shader.Bind();
        _shader.SetUniform(_shader.GetUniformLocation("uScene"), SceneUnit);
        _shader.SetUniform(_shader.GetUniformLocation("uLight"), LightUnit);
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

    /// <summary>Binds the program and gives it the inputs of one frame.</summary>
    /// <param name="plan">The active pass plan.</param>
    /// <param name="grade">The colour grade (ignored unless the plan grades).</param>
    /// <param name="ambient">The ambient light, which the shader adds to the light map.</param>
    /// <param name="hasLightMap">Whether active point lights populated the light map this frame.</param>
    /// <param name="target">The size of the target drawn into, in pixels.</param>
    /// <param name="lightMap">The size of the light map, in texels.</param>
    /// <param name="pixelSize">The size of one dither cell, in pixels of the target.</param>
    public void Use(in PostPassPlan plan, in ColorGrade grade, Vector3 ambient, bool hasLightMap, Vector2 target, Vector2 lightMap, float pixelSize)
    {
        ColorGrade g = plan.ColorGrading ? grade : ColorGrade.Identity;
        Vector3 a = Vector3.Clamp(ambient, Vector3.Zero, Vector3.One);
        Vector2 lightTexel = new(1f / lightMap.X, 1f / lightMap.Y);

        _shader.Bind();
        _shader.SetUniform(_uViewport, in target);
        _shader.SetUniform(_uLightTexel, in lightTexel);
        _shader.SetUniform(_uLift, g.Lift);
        _shader.SetUniform(_uGain, g.Gain);
        _shader.SetUniform(_uAmbient, in a);
        _shader.SetUniform(_uContrast, g.Contrast);
        _shader.SetUniform(_uSaturation, g.Saturation);
        _shader.SetUniform(_uVignette, plan.Vignette ? g.Vignette : 0f);
        _shader.SetUniform(_uBloom, plan.Bloom && hasLightMap ? BloomStrength : 0f);
        _shader.SetUniform(_uAmbientLuma, Vector3.Dot(a, ColorGrade.LumaWeights));
        _shader.SetUniform(_uPixelSize, pixelSize);
        _shader.SetUniform(_uHasLightMap, hasLightMap ? 1 : 0);
    }

    /// <summary>
    /// Binds the scene and the light map to the units the program reads them from and draws the full-screen triangle
    /// into the bound target, over whatever is there.
    /// </summary>
    /// <param name="scene">The picture of the world.</param>
    /// <param name="lightMap">The light map, or <see langword="null"/> when no light populated it this frame.</param>
    public void Draw(Texture2D scene, Texture2D? lightMap)
    {
        scene.Bind(SceneUnit);
        lightMap?.Bind(LightUnit);
        _device.StateCache.SetBlendState(BlendState.Opaque);
        _emptyVao.Bind();
        _device.DrawArrays(PrimitiveType.Triangles, 0, 3);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _emptyVao.Dispose();
        _shader.Dispose();
    }

    private static string Constant(float value) => string.Create(CultureInfo.InvariantCulture, $"{value:0.0###}");

    private static string Constant(Vector3 value) =>
        string.Create(CultureInfo.InvariantCulture, $"vec3({value.X}, {value.Y}, {value.Z})");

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
}
