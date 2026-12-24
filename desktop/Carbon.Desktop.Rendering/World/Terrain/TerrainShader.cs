// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Graphics.OpenGL.States;
using Silk.NET.OpenGL;
using GlShader = Carbon.Graphics.OpenGL.Shaders.Shader;

namespace Carbon.Desktop.Rendering.World.Terrain;

/// <summary>
/// The shader of the baked chunk meshes. A vertex's z is never a depth but a mark: <see cref="Ground"/> and
/// <see cref="WaterGround"/> fragments are quantised to flat brightness steps with a 4x4 Bayer seam fixed to the
/// world, 0 is drawn as baked, and a value above 0 is how far the vertex bends in the wind.
/// </summary>
internal static class TerrainShader
{
    /// <summary>Mark of land ground.</summary>
    public const float Ground = -1f;

    /// <summary>Mark of open water, which has coarser brightness steps.</summary>
    public const float WaterGround = -2f;

    // Cells start a quarter pixel early, so a cell border never falls on a pixel centre.
    private const string CellOffset = "0.25";

    /// <summary>Uniform with the animation time, the wind strength (0 = still) and the world size of an art pixel.</summary>
    public const string WindUniform = "uWind";

    private const string Vertex = """
        #version 330 core
        layout(location = 0) in vec3 aPosition;
        layout(location = 1) in vec4 aColor;

        uniform mat4 uViewProjection;
        uniform vec3 uWind;

        out vec4 vColor;
        out vec2 vWorld;
        flat out int vGround;

        void main()
        {
            vColor = aColor;
            vGround = aPosition.z < -1.5 ? 2 : (aPosition.z < -0.5 ? 1 : 0);
            vec2 position = aPosition.xy;
            vWorld = position;
            if (aPosition.z > 0.0 && uWind.y > 0.0)
            {
                float flutter = 0.5 * sin((uWind.x * 2.3) + (position.x * 0.031) + (position.y * 0.017));
                float sway = aPosition.z * 2.4 * ((0.7 * uWind.y) + flutter);
                position.x += clamp(floor((sway / uWind.z) + 0.5), -2.0, 2.0) * uWind.z;
            }

            gl_Position = uViewProjection * vec4(position, 0.0, 1.0);
        }
        """;

    private const string Fragment = $$"""
        #version 330 core
        in vec4 vColor;
        in vec2 vWorld;
        flat in int vGround;

        uniform vec3 uWind;

        out vec4 FragColor;

        const float Bayer[16] = float[16](0.0, 8.0, 2.0, 10.0, 12.0, 4.0, 14.0, 6.0, 3.0, 11.0, 1.0, 9.0, 15.0, 7.0, 13.0, 5.0);

        void main()
        {
            vec4 color = vColor;
            if (vGround > 0)
            {
                // From the art pixel, never from derivatives of the world position: their error grows with the distance.
                ivec2 cell = ivec2(floor((vWorld / uWind.z) + {{CellOffset}})) & 3;
                float threshold = (Bayer[(cell.y * 4) + cell.x] + 0.5) / 16.0;
                float steps = vGround == 2 ? 20.0 : 26.0;
                float light = dot(color.rgb, vec3(0.299, 0.587, 0.114));
                float level = light * steps;
                float quantised = (floor(level) + step(threshold, smoothstep(0.34, 0.66, fract(level)))) / steps;
                color.rgb *= quantised / max(light, 0.001);
            }

            FragColor = color;
        }
        """;

    /// <summary>
    /// Gets the place in the 4x4 Bayer matrix of the art pixel at a world position; the fragment shader computes the
    /// same in 32-bit floats.
    /// </summary>
    /// <param name="world">The position in world units.</param>
    /// <param name="artPixel">World size of an art pixel, the z of <see cref="WindUniform"/>.</param>
    public static (int X, int Y) DitherCell(Vector2 world, float artPixel)
    {
        float offset = float.Parse(CellOffset, CultureInfo.InvariantCulture);
        return ((int)MathF.Floor((world.X / artPixel) + offset) & 3, (int)MathF.Floor((world.Y / artPixel) + offset) & 3);
    }

    /// <summary>Compiles the shader.</summary>
    public static GlShader Create(GL gl, GlStateCache stateCache) => new(gl, stateCache, Vertex, Fragment);
}
