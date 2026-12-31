// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.World.Terrain.Marks;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Graphics.OpenGL.States;
using Silk.NET.OpenGL;
using GlShader = Carbon.Graphics.OpenGL.Shaders.Shader;

namespace Carbon.Desktop.Rendering.World.Terrain;

/// <summary>
/// The shader of the baked chunk meshes, which reads <see cref="GroundVertex.Mark"/>: ground fragments are quantised to
/// flat brightness steps with a 4x4 Bayer seam fixed to the world, a bending vertex sways with the wind and a hanging one is
/// pushed east by it, further where the gust front of <see cref="WindField"/> passes it. The band of
/// a mark (<see cref="SkyReach"/>) says what the sky does there: rain darkens it, or fresh snow gathers on it in clumps.
/// </summary>
internal static class TerrainShader
{
    /// <summary>Mark of land ground.</summary>
    public const float Ground = -1f;

    /// <summary>Mark of open water, which has coarser brightness steps.</summary>
    public const float WaterGround = -2f;

    // Cells start a quarter pixel early, so a cell border never falls on a pixel centre.
    private const float CellOffset = 0.25f;

    /// <summary>Uniform with the animation time, the wind strength (0 = still) and the world size of an art pixel.</summary>
    public const string WindUniform = "uWind";

    /// <summary>Uniform with how wet the ground is, how wet the sand is and how much fresh snow lies, 0..1 each.</summary>
    public const string WeatherUniform = "uWeather";

    // How far the tip of a blade of mark one goes, in world units: in a lull a little with the wind, in a gust three times
    // as far, with a flutter of its own; never more than two art pixels.
    private const float BladeLean = 2.4f;
    private const float BladeCalm = 0.2f;
    private const float BladeGust = 1.5f;
    private const float BladeFlutter = 0.3f;
    private const int MostShift = 2;

    // How far the hem of a cloth is pushed east, in world units: a little with the wind, further in a gust, with a flap
    // that runs along the cloth; never west, never more than two art pixels.
    private const float ClothPush = 3f;
    private const float ClothCalm = 0.35f;
    private const float ClothGust = 1.25f;
    private const float ClothFlap = 0.2f;
    private const float FlapAlong = 0.11f;

    // Fresh snow is a sheet that pales the whole of the ground, more the darker it is, and drifts on it: where a noise of
    // cells is below a threshold that rises with the snow. Two octaves of blocks and a little grain, so that they grow
    // together. A step of half a tone leads from the sheet into a drift.
    private const float SnowFloor = 0.2f;

    // Under the whole sheet nothing stays much darker than this: a joint of paving is a pale groove.
    private const float Groove = 0.9f;
    private const float SnowStep = 0.07f;
    private const float DriftTone = 0.5f;
    private const float SnowCeiling = 0.659f;
    private const int BroadPeriod = 14;
    private const int FinePeriod = 5;

    private static readonly string s_cellOffset = Number(CellOffset);
    private static readonly string s_bayer = string.Join(", ", Array.ConvertAll(CellCanvasShapes.DitherOrder.ToArray(), step => Number(step)));
    private static readonly string s_gustRate = Number(WindField.GustRate);
    private static readonly string s_gustEast = Number(WindField.GustEast);
    private static readonly string s_gustSouth = Number(WindField.GustSouth);
    private static readonly string s_flutterRate = Number(WindField.FlutterRate);
    private static readonly string s_bladeLean = Number(BladeLean);
    private static readonly string s_bladeCalm = Number(BladeCalm);
    private static readonly string s_bladeGust = Number(BladeGust);
    private static readonly string s_bladeFlutter = Number(BladeFlutter);
    private static readonly string s_clothPush = Number(ClothPush);
    private static readonly string s_clothCalm = Number(ClothCalm);
    private static readonly string s_clothGust = Number(ClothGust);
    private static readonly string s_clothFlap = Number(ClothFlap);
    private static readonly string s_flapAlong = Number(FlapAlong);
    private static readonly string s_hang = Number(GroundVertex.HangMark);
    // Wet paving shines in level runs, one cell high and three to eight long, on every other row: a run to a stretch of
    // cells where the noise gathers them. Drying shortens them from both ends; a run that would be shorter than three cells
    // is gone, so long runs last longest, nothing ends as a dot and all are gone above a third wet.
    private const int ShineStretch = 14;
    private const int ShineShortest = 3;
    private const int ShineLengths = 6;
    private const float ShinePresent = 0.8f;
    private const float ShineGather = 0.5f;
    private const float ShineFrom = 1f / 3f;
    private const float ShineShare = 1f / 3f;

    /// <summary>Uniform with the tint of the sky that wet paving gives back.</summary>
    public const string SkyUniform = "uSky";

    private static readonly string s_shineStretch = ShineStretch.ToString(CultureInfo.InvariantCulture);
    private static readonly string s_shinePresent = Number(ShinePresent);
    private static readonly string s_shineGather = Number(ShineGather);
    private static readonly string s_shineFrom = Number(ShineFrom);
    private static readonly string s_shineShare = Number(ShineShare);
    private static readonly string s_floor = SnowFloor.ToString("0.000", CultureInfo.InvariantCulture);
    private static readonly string s_ceiling = SnowCeiling.ToString("0.000", CultureInfo.InvariantCulture);
    private static readonly string s_step = SnowStep.ToString("0.000", CultureInfo.InvariantCulture);
    private static readonly string s_drift = DriftTone.ToString("0.000", CultureInfo.InvariantCulture);
    private static readonly string s_snow = Rgb(FreshSnow.Light);
    private static readonly string s_sheet = Rgb(FreshSnow.Sheet);
    private static readonly string s_shade = Rgb(FreshSnow.Joint);
    private static readonly string s_groove = Groove.ToString("0.000", CultureInfo.InvariantCulture);
    private static readonly string s_snowCell = PuddleSpot.Cell.ToString("0.0", CultureInfo.InvariantCulture);
    private static readonly string s_stride = GroundVertex.BandStride.ToString("0.0", CultureInfo.InvariantCulture);

    private static readonly string s_vertex = $$"""
        #version 330 core
        layout(location = 0) in vec2 aPosition;
        layout(location = 1) in vec4 aColor;
        layout(location = 2) in float aMark;

        uniform mat4 uViewProjection;
        uniform vec3 uWind;

        out vec4 vColor;
        flat out int vSky;
        out vec2 vWorld;
        flat out int vGround;

        void main()
        {
            vColor = aColor;
            float band = floor((aMark + 2.5) / {{s_stride}});
            vSky = int(band);
            float mark = aMark - (band * {{s_stride}});
            vGround = mark < -1.5 ? 2 : (mark < -0.5 ? 1 : 0);
            vec2 position = aPosition;
            vWorld = position;
            if (mark > 0.0 && uWind.y > 0.0)
            {
                float wave = 0.5 + (0.5 * sin((uWind.x * {{s_gustRate}}) - (position.x * {{s_gustEast}}) - (position.y * {{s_gustSouth}})));
                float gust = wave * wave;
                if (mark >= {{s_hang}})
                {
                    float flap = {{s_clothFlap}} * sin((uWind.x * {{s_flutterRate}}) - (position.x * {{s_flapAlong}}));
                    float push = (mark - {{s_hang}}) * {{s_clothPush}} * ((uWind.y * ({{s_clothCalm}} + ({{s_clothGust}} * gust))) + flap);
                    position.x += clamp(floor((push / uWind.z) + 0.5), 0.0, {{MostShift}}.0) * uWind.z;
                }
                else
                {
                    float flutter = {{s_bladeFlutter}} * sin((uWind.x * {{s_flutterRate}}) + (position.x * 0.031) + (position.y * 0.017));
                    float sway = mark * {{s_bladeLean}} * ((uWind.y * ({{s_bladeCalm}} + ({{s_bladeGust}} * gust))) + flutter);
                    position.x += clamp(floor((sway / uWind.z) + 0.5), -{{MostShift}}.0, {{MostShift}}.0) * uWind.z;
                }
            }

            gl_Position = uViewProjection * vec4(position, 0.0, 1.0);
        }
        """;

    private static readonly string s_fragment = $$"""
        #version 330 core
        in vec4 vColor;
        in vec2 vWorld;
        flat in int vGround;
        flat in int vSky;

        uniform vec3 uWind;
        uniform vec3 uWeather;
        uniform vec3 uSky;

        out vec4 FragColor;

        const float Bayer[16] = float[16]({{s_bayer}});

        float Grain(ivec2 cell, uint salt)
        {
            uint h = (uint(cell.x) * 374761393u) ^ (uint(cell.y) * 668265263u) ^ (salt * 2654435761u);
            h = (h ^ (h >> 13u)) * 1274126177u;
            return float((h ^ (h >> 16u)) >> 8u) / 16777216.0;
        }

        float Blocks(ivec2 cell, int period, uint salt)
        {
            ivec2 block = ivec2(floor(vec2(cell) / float(period)));
            vec2 along = vec2(cell - (block * period)) / float(period);
            along = along * along * (3.0 - (2.0 * along));
            float top = mix(Grain(block, salt), Grain(block + ivec2(1, 0), salt), along.x);
            float bottom = mix(Grain(block + ivec2(0, 1), salt), Grain(block + ivec2(1, 1), salt), along.x);
            return mix(top, bottom, along.y);
        }

        float Snow(ivec2 cell)
        {
            return (0.6 * Blocks(cell, {{BroadPeriod}}, 1u)) + (0.3 * Blocks(cell, {{FinePeriod}}, 2u)) + (0.1 * Grain(cell, 3u));
        }

        bool Shines(ivec2 cell, float wet)
        {
            if ((cell.y & 1) != 0)
            {
                return false;
            }

            int shifted = cell.x + int(Grain(ivec2(cell.y, 0), 11u) * {{s_shineStretch}}.0);
            int stretch = int(floor(float(shifted) / {{s_shineStretch}}.0));
            ivec2 key = ivec2(stretch, cell.y);
            if (Grain(key, 5u) >= {{s_shinePresent}} || Blocks(ivec2(stretch * {{s_shineStretch}}, cell.y), {{BroadPeriod}}, 4u) < {{s_shineGather}})
            {
                return false;
            }

            int length = {{ShineShortest}} + int(Grain(key, 6u) * {{ShineLengths}}.0);
            int start = int(Grain(key, 7u) * float({{s_shineStretch}} - length + 1));
            int lit = int(floor((clamp((wet - {{s_shineFrom}}) / (1.0 - {{s_shineFrom}}), 0.0, 1.0) * float(length)) + 0.5));
            int at = shifted - (stretch * {{s_shineStretch}}) - start - ((length - lit) / 2);
            return lit >= {{ShineShortest}} && at >= 0 && at < lit;
        }

        void main()
        {
            // Water takes neither wet nor snow, whatever tile draws it.
            vec4 color = vColor;
            if (vGround != 2 && (vSky == 1 || vSky == 2 || vSky == 5))
            {
                float wet = vSky == 2 ? uWeather.y : uWeather.x;
                color.rgb *= mix(vec3(1.0), vec3({{WetTone.Red}}.0, {{WetTone.Green}}.0, {{WetTone.Blue}}.0) / 255.0, wet);
                // The joints and shades that lie over paving are translucent and stay as they are.
                if (vSky == 5 && uSky.b > 0.0 && color.a > 0.9 && wet > {{s_shineFrom}} && Shines(ivec2(floor((vWorld / {{s_snowCell}}) + {{s_cellOffset}})), wet))
                {
                    color.rgb = mix(color.rgb, uSky, {{s_shineShare}});
                }
            }
            else if (vGround != 2 && (vSky == 3 || vSky == 4) && uWeather.z > 0.0 && color.a > 0.9)
            {
                // Cells of the world, not art pixels: those follow the zoom, and the snow would jump while it eases.
                ivec2 cell = ivec2(floor((vWorld / {{s_snowCell}}) + {{s_cellOffset}}));
                float threshold = mix({{s_floor}}, {{s_ceiling}}, uWeather.z);
                float fallen = smoothstep(0.0, 0.7, uWeather.z);
                if (vSky == 3)
                {
                    color.rgb = mix(color.rgb, {{s_snow}}, 0.4 * fallen);
                    color.rgb = mix(color.rgb, max(color.rgb, {{s_sheet}}), {{s_groove}} * fallen);
                }

                float noise = Snow(cell);
                // The top of something standing has no sheet, or it would fade: fewer clumps lie on it, and whole ones.
                if (vSky != 3)
                {
                    noise += 3.0 * {{s_step}};
                }

                float drift = noise < threshold - {{s_step}} ? 1.0 : (noise < threshold ? 0.5 : 0.0);
                float tone = vSky == 3 ? {{s_drift}} : 1.0;
                color.rgb = mix(color.rgb, {{s_snow}}, drift * tone * smoothstep(0.0, 0.3, uWeather.z));
            }

            else if (vGround == 0 && vSky == 3 && color.a <= 0.9 && dot(color.rgb, vec3(0.299, 0.587, 0.114)) < 0.5)
            {
                // A translucent shade on the ground, a joint of paving above all, keeps its strength and turns pale blue.
                color.rgb = mix(color.rgb, {{s_shade}}, smoothstep(0.0, 0.7, uWeather.z));
            }

            if (vGround > 0)
            {
                // From the art pixel, never from derivatives of the world position: their error grows with the distance.
                ivec2 cell = ivec2(floor((vWorld / uWind.z) + {{s_cellOffset}})) & 3;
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
    /// Gets how many art pixels east the vertex of a blade with <paramref name="mark"/> stands; the vertex shader computes
    /// the same in 32-bit floats.
    /// </summary>
    public static int BladeShift(Vector2 world, in WindField wind, float mark, float artPixel)
    {
        if (mark <= 0f || mark >= GroundVertex.HangMark || wind.Strength <= 0f)
        {
            return 0;
        }

        float flutter = BladeFlutter * MathF.Sin((wind.Time * WindField.FlutterRate) + (world.X * 0.031f) + (world.Y * 0.017f));
        float sway = mark * BladeLean * ((wind.Strength * (BladeCalm + (BladeGust * wind.Gust(world)))) + flutter);
        return Math.Clamp((int)MathF.Floor((sway / artPixel) + 0.5f), -MostShift, MostShift);
    }

    /// <summary>
    /// Gets how many art pixels east the vertex of a cloth with <paramref name="mark"/> stands; the vertex shader computes
    /// the same in 32-bit floats.
    /// </summary>
    public static int ClothShift(Vector2 world, in WindField wind, float mark, float artPixel)
    {
        if (mark <= GroundVertex.HangMark || wind.Strength <= 0f)
        {
            return 0;
        }

        float flap = ClothFlap * MathF.Sin((wind.Time * WindField.FlutterRate) - (world.X * FlapAlong));
        float push = (mark - GroundVertex.HangMark) * ClothPush * ((wind.Strength * (ClothCalm + (ClothGust * wind.Gust(world)))) + flap);
        return Math.Clamp((int)MathF.Floor((push / artPixel) + 0.5f), 0, MostShift);
    }

    /// <summary>
    /// Gets the place in the 4x4 Bayer matrix of the art pixel at a world position; the fragment shader computes the
    /// same in 32-bit floats.
    /// </summary>
    /// <param name="world">The position in world units.</param>
    /// <param name="artPixel">World size of an art pixel, the z of <see cref="WindUniform"/>.</param>
    public static (int X, int Y) DitherCell(Vector2 world, float artPixel) =>
        ((int)MathF.Floor((world.X / artPixel) + CellOffset) & 3, (int)MathF.Floor((world.Y / artPixel) + CellOffset) & 3);

    /// <summary>Gets the cell of fresh snow at a world position; the fragment shader computes the same.</summary>
    public static (int X, int Y) SnowCell(Vector2 world) =>
        ((int)MathF.Floor((world.X / PuddleSpot.Cell) + CellOffset), (int)MathF.Floor((world.Y / PuddleSpot.Cell) + CellOffset));

    /// <summary>
    /// Gets whether a drift of fresh snow of <paramref name="amount"/> (0..1) covers a cell; the fragment shader computes
    /// the same for the cells of the ground.
    /// </summary>
    public static bool SnowCovers(int cellX, int cellY, float amount) =>
        amount > 0f && SnowNoise(cellX, cellY) < float.Lerp(SnowFloor, SnowCeiling, amount);

    /// <summary>
    /// Gets whether a cell of paving under the open sky shines at <paramref name="wet"/> (0..1); the fragment shader
    /// computes the same.
    /// </summary>
    public static bool Shines(int cellX, int cellY, float wet)
    {
        if (wet <= ShineFrom || (cellY & 1) != 0)
        {
            return false;
        }

        int shifted = cellX + (int)(WeatherHash.Share(cellY, 0, 11u) * ShineStretch);
        int stretch = (int)MathF.Floor(shifted / (float)ShineStretch);
        if (WeatherHash.Share(stretch, cellY, 5u) >= ShinePresent || Blocks(stretch * ShineStretch, cellY, BroadPeriod, 4u) < ShineGather)
        {
            return false;
        }

        int length = ShineShortest + (int)(WeatherHash.Share(stretch, cellY, 6u) * ShineLengths);
        int start = (int)(WeatherHash.Share(stretch, cellY, 7u) * (ShineStretch - length + 1));
        int lit = (int)MathF.Floor((Math.Clamp((wet - ShineFrom) / (1f - ShineFrom), 0f, 1f) * length) + 0.5f);
        int at = shifted - (stretch * ShineStretch) - start - ((length - lit) / 2);
        return lit >= ShineShortest && at >= 0 && at < lit;
    }

    private static float SnowNoise(int x, int y) =>
        (0.6f * Blocks(x, y, BroadPeriod, 1u)) + (0.3f * Blocks(x, y, FinePeriod, 2u)) + (0.1f * WeatherHash.Share(x, y, 3u));

    private static float Blocks(int x, int y, int period, uint salt)
    {
        int bx = (int)MathF.Floor((float)x / period);
        int by = (int)MathF.Floor((float)y / period);
        float alongX = (x - (bx * period)) / (float)period;
        float alongY = (y - (by * period)) / (float)period;
        alongX = alongX * alongX * (3f - (2f * alongX));
        alongY = alongY * alongY * (3f - (2f * alongY));
        float top = float.Lerp(WeatherHash.Share(bx, by, salt), WeatherHash.Share(bx + 1, by, salt), alongX);
        float bottom = float.Lerp(WeatherHash.Share(bx, by + 1, salt), WeatherHash.Share(bx + 1, by + 1, salt), alongX);
        return float.Lerp(top, bottom, alongY);
    }

    private static string Number(float value) => value.ToString("0.0#########", CultureInfo.InvariantCulture);

    private static string Rgb(ColorRgba color) =>
        string.Create(CultureInfo.InvariantCulture, $"(vec3({color.R}.0, {color.G}.0, {color.B}.0) / 255.0)");

    /// <summary>Compiles the shader.</summary>
    public static GlShader Create(GL gl, GlStateCache stateCache) => new(gl, stateCache, s_vertex, s_fragment);
}
