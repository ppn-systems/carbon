// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.PostProcessing;
using Carbon.Desktop.Rendering.World.Passes;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.States;
using Carbon.Graphics.OpenGL.Textures;

namespace Carbon.Desktop.Rendering.World;

/// <summary>
/// The day/night lighting of the world view (ADR-041): the offscreen light map and composite, or the direct passes where
/// there is no offscreen scene. It owns the post pipeline and the glow sprites the lights are drawn with.
/// </summary>
internal sealed class WorldLightingPass(IGraphicsDevice device, SceneSky scene, DayClock clock, Wilds wilds, List<PointLight> lights)
    : IDisposable
{
    private const float CoreShare = 0.45f;

    private Texture2D? _lampTexture;
    private Texture2D? _ringTexture;
    private WorldPostPipeline? _post;

    /// <summary>Creates the glow sprites; does nothing on a device without a GL context.</summary>
    public void CreateResources()
    {
        if (device.Gl is not null)
        {
            _lampTexture = CreateGlowTexture(device, LampFalloff);
            _ringTexture = CreateGlowTexture(device, RingFalloff);
        }
    }

    // Created lazily when the device provides an active GL context so headless mocks can skip post passes.
    public WorldPostPipeline? EnsurePostPipeline()
    {
        if (_post is null && device.Gl is not null)
        {
            _post = new WorldPostPipeline(device);
        }

        return _post;
    }

    public void Draw(GeometryBatch geometry, SpriteBatch? spriteBatch, in PostPassPlan plan, in WorldFrame frame)
    {
        WorldPostPipeline? post = plan.UsesOffscreenScene ? this.EnsurePostPipeline() : null;
        SkyFrame sky = frame.Sky;
        BiomeMood mood = frame.Mood;
        PlayerLightProfile heroLight = frame.HeroLight;
        Matrix4x4 viewProj = frame.ViewProj;
        // Pass 5: Day/night lighting, weather overlay & interior dimming.
        // Under water without a light map the lamp's bright middle would veil its own carrier.
        HeroLantern.Collect(lights, frame.Hero, in heroLight, coreless: post is null && scene.Depth.IsSubmerged, in sky);
        if (post is not null)
        {
            // ADR-041: lights into the half-res light map (cleared to the ambient), then one composite to the back buffer.
            wilds.CollectLights(lights, in sky);
            bool hasLights = LampQuads.ReachLightMap(lights, sky.Gloom);
            if (hasLights)
            {
                post.BeginLightMap(scene.SceneAmbient);
                if (spriteBatch is not null && _lampTexture is not null && _ringTexture is not null)
                {
                    spriteBatch.Begin(DepthSortMode.Immediate, BlendState.Additive, transformMatrix: viewProj);
                    LampQuads.DrawLightMap(spriteBatch, _lampTexture, _ringTexture, lights, sky.Gloom);
                    spriteBatch.End();
                }
            }

            post.Composite(
                in plan,
                mood.Apply(scene.Underground
                    ? TimeOfDayGrading.Underground
                    : TimeOfDayGrading.Sample(
                        clock.Hour, scene.Light.Rain, scene.Light.Moon, scene.Light.BloodMoon, scene.Light.BloodWarning)),
                scene.SceneAmbient,
                frame.Width,
                frame.Height,
                frame.PixelScale,
                hasLights);
        }
        else
        {
            geometry.Begin(viewProj, AmbientWash.Multiply);
            AmbientWash.Draw(geometry, scene.SceneAmbient, frame.View);
            geometry.End();

            if (spriteBatch is not null && _lampTexture is not null && _ringTexture is not null)
            {
                spriteBatch.Begin(DepthSortMode.Immediate, BlendState.Additive, transformMatrix: viewProj);
                LampQuads.Draw(spriteBatch, _lampTexture, _ringTexture, lights, sky.Gloom);
                spriteBatch.End();
            }
        }
    }

    /// <summary>
    /// The share of a light's brightness its one quad is drawn with in the light map; <see cref="LampFalloff"/> is
    /// divided by it, so that the middle of a light adds up to one.
    /// </summary>
    internal const float LampShare = 0.70f;

    /// <summary>
    /// Gets the falloff of a light at <paramref name="distance"/> (0..1 of its reach): a soft wide pool and a brighter
    /// middle in one, so that a light is one quad.
    /// </summary>
    internal static float LampFalloff(float distance) =>
        ((0.40f * Math.Max(0f, 1f - distance)) + (0.30f * Math.Max(0f, 1f - (distance / CoreShare)))) / LampShare;

    /// <summary>Gets the falloff of a light without a bright middle.</summary>
    internal static float RingFalloff(float distance) => Math.Max(0f, 1f - distance);

    /// <inheritdoc/>
    public void Dispose()
    {
        _post?.Dispose();
        _lampTexture?.Dispose();
        _ringTexture?.Dispose();
    }

    private static Texture2D CreateGlowTexture(IGraphicsDevice device, Func<float, float> falloff)
    {
        const int size = 64;
        const float half = size * 0.5f;
        byte[] rgba = new byte[size * size * 4];
        for (int y = 0; y < size; y++)
        {
            float v = ((y + 0.5f) / half) - 1f;
            for (int x = 0; x < size; x++)
            {
                float u = ((x + 0.5f) / half) - 1f;
                float dist = MathF.Sqrt((u * u) + (v * v));
                byte alpha = (byte)MathF.Round(Math.Clamp(falloff(dist), 0f, 1f) * 255f);
                int idx = ((y * size) + x) * 4;
                rgba[idx] = 255;
                rgba[idx + 1] = 255;
                rgba[idx + 2] = 255;
                rgba[idx + 3] = alpha;
            }
        }

        Texture2D? tex = null;
        try
        {
            tex = new Texture2D(
                device.Gl,
                device.StateCache,
                size,
                size,
                TextureFormat.Rgba8,
                TextureFilter.Linear,
                TextureWrap.ClampToEdge);
            tex.SetData(rgba);
            Texture2D owned = tex;
            tex = null;
            return owned;
        }
        finally
        {
            tex?.Dispose();
        }
    }
}
