// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.PostProcessing;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.States;
using Carbon.Graphics.OpenGL.Textures;

namespace Carbon.Desktop.Rendering.World;

/// <summary>
/// The day/night lighting of the world view (ADR-041): the offscreen light map and composite, or the direct passes where
/// there is no offscreen scene. It owns the post pipeline and the glow sprite the lights are drawn with.
/// </summary>
internal sealed class WorldLightingPass(IGraphicsDevice device, Atmosphere atmosphere, List<PointLight> lights) : IDisposable
{
    private Texture2D? _radialGlowTexture;
    private WorldPostPipeline? _post;

    /// <summary>Creates the glow sprite; does nothing on a device without a GL context.</summary>
    public void CreateResources()
    {
        if (device.Gl is not null)
        {
            _radialGlowTexture = CreateRadialGlowTexture(device);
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

    public void Draw(GeometryBatch geometry, in PostPassPlan plan, WorldPostPipeline? post, SpriteBatch? spriteBatch, in Matrix4x4 viewProj, Vector2 playerPos, in PlayerLightProfile playerLightProfile, float minX, float minY, float maxX, float maxY, int viewportWidth, int viewportHeight, int pixelScale, in BiomeMood mood)
    {
        // Pass 5: Day/night lighting, weather overlay & interior dimming.
        // Under water without a light map the lamp's bright middle would veil its own carrier.
        atmosphere.CollectPlayerLantern(lights, playerPos, in playerLightProfile, coreless: post is null && atmosphere.Depth.IsSubmerged);
        if (post is not null)
        {
            // ADR-041: lights into the half-res light map (cleared to the ambient), then one composite to the back buffer.
            atmosphere.CollectFireflyLights(lights);
            bool hasLights = atmosphere.HasLightMapLights(lights);
            if (hasLights)
            {
                post.BeginLightMap(atmosphere.SceneAmbient);
                if (spriteBatch is not null && _radialGlowTexture is not null)
                {
                    spriteBatch.Begin(DepthSortMode.Immediate, BlendState.Additive, transformMatrix: viewProj);
                    atmosphere.DrawLightMapLights(spriteBatch, _radialGlowTexture, lights);
                    spriteBatch.End();
                }
                else
                {
                    geometry.Begin(viewProj, BlendState.Additive);
                    atmosphere.DrawLightMapLights(geometry, lights);
                    geometry.End();
                }
            }

            post.Composite(
                in plan,
                mood.Apply(TimeOfDayGrading.Sample(
                    atmosphere.Hour,
                    atmosphere.Rain,
                    atmosphere.EffectiveMoonIllumination,
                    atmosphere.BloodMoonStrength,
                    atmosphere.BloodWarningStrength)),
                atmosphere.SceneAmbient,
                viewportWidth,
                viewportHeight,
                pixelScale,
                hasLights);
        }
        else
        {
            geometry.Begin(viewProj, Atmosphere.Multiply);
            atmosphere.DrawAmbient(geometry, minX, minY, maxX, maxY);
            geometry.End();

            if (spriteBatch is not null && _radialGlowTexture is not null)
            {
                spriteBatch.Begin(DepthSortMode.Immediate, BlendState.Additive, transformMatrix: viewProj);
                atmosphere.DrawLights(spriteBatch, _radialGlowTexture, lights);
                spriteBatch.End();
            }
            else
            {
                geometry.Begin(viewProj, BlendState.Additive);
                atmosphere.DrawLights(geometry, lights);
                geometry.End();
            }
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _post?.Dispose();
        _radialGlowTexture?.Dispose();
    }

    private static Texture2D CreateRadialGlowTexture(IGraphicsDevice device)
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
                byte alpha = (byte)MathF.Round(Math.Clamp(1f - dist, 0f, 1f) * 255f);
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
