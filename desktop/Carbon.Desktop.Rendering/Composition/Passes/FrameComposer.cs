// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Feedback.NumbersAndImpacts;
using Carbon.Desktop.Rendering.PostProcessing;
using Carbon.Desktop.Rendering.World.Frame;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Maps.Streaming;
using Silk.NET.OpenGL;

namespace Carbon.Desktop.Rendering.Composition.Passes;

/// <summary>Opens the target of a frame and makes the value every pass reads.</summary>
internal sealed class FrameComposer(IGraphicsDevice device, WorldSky sky, ImpactPresenter impact, FrameClocks clocks, WorldLightingPass lighting)
{
    public WorldFrame Compose(
        GeometryBatch batch, IWorldReadModel world, ChunkWorld2D chunks, CameraRig2D rig, in FrameStep step, in FrameSettings settings)
    {
        device.SetViewport(0, 0, (uint)step.Width, (uint)step.Height);
        rig.Resize(step.Width, step.Height);
        PostPassPlan plan = settings.Preset.Plan;
        int pixelScale = plan.UsesOffscreenScene ? PixelArtPolicy.Resolve(settings.PixelArtMode, settings.PixelScaleChoice, step.Height) : 1;

        // Pixel-art mode: outlines and strokes in the world pass stay at least one low-res pixel wide (ADR-051).
        // Set every frame on the world batch, which only this renderer uses; scale 1 leaves the minimum at zero.
        batch.MinLineThickness = pixelScale > 1 ? PixelArtPolicy.MinLineWorldWidth(pixelScale, rig.Camera.Zoom) : 0f;
        this.Open(in plan, in step, pixelScale);

        float halfW = step.Width * 0.5f / rig.Camera.Zoom;
        float halfH = step.Height * 0.5f / rig.Camera.Zoom;
        Vector2 position = rig.Camera.Position;
        ViewBounds view = new(position.X - halfW, position.Y - halfH, position.X + halfW, position.Y + halfH);

        // Screen shake offsets the world view only (HUD and camera follow are untouched); zero when the setting is off.
        // The effective view centre is the camera plus the shake; pixel-art mode snaps that centre to the low-res grid
        // (ADR-051), so shake moves in whole low-res pixels too. The simulation and culling keep the true position.
        // At scale 1 the snap is the identity and the translation is exactly the shake.
        Vector2 centre = PixelCameraSnap.SnapPosition(position + impact.CameraOffset(settings.Feel), rig.Camera.Zoom, pixelScale);
        Vector2 shift = position - centre;

        bool dungeon = world.WorldKind == Contracts.Common.Worlds.WorldKind.Dungeon;
        if (!dungeon)
        {
            // No rain falls in a cave: the look at the biome waits for the way out.
            sky.Precipitation.AdvanceTo(sky.Clock.AnimationTime, chunks, view.Centre);
        }

        GraphicsQuality quality = settings.Preset.Quality;
        SkyLight light = sky.Scene.Light;
        return new WorldFrame
        {
            World = world,
            Chunks = chunks,
            Camera = rig,
            View = view,
            ViewProj = Matrix4x4.CreateTranslation(shift.X, shift.Y, 0f) * rig.Camera.ViewProjectionMatrix,
            Hero = world.LocalPlayerInterpolatedPosition,
            Time = clocks.Time,
            Dt = step.Dt,
            Width = step.Width,
            Height = step.Height,
            PixelScale = pixelScale,
            ArtPixel = batch.MinLineThickness,
            Quality = quality,
            Feel = settings.Feel,
            Sky = sky.Frame(quality != GraphicsQuality.Low),
            Light = light,
            Sun = dungeon ? default : SunShadow.At(sky.Clock.Hour, light.Rain, light.Moon),
            Wind = sky.Wind,
            Mood = clocks.Air.Mood,
            HeroLight = clocks.HeroLight,
            IsNight = world.Sky.IsNight ?? (light.Night > 0.4f),
            Downed = settings.Downed,
            ShowSolids = settings.ShowSolids,
        };
    }

    private void Open(in PostPassPlan plan, in FrameStep step, int pixelScale)
    {
        Vector4 clear = new(0.04f, 0.05f, 0.08f, 1.0f);
        if (plan.UsesOffscreenScene && lighting.EnsurePostPipeline() is { } post)
        {
            post.BeginScene(in plan, step.Width, step.Height, pixelScale, in clear);
        }
        else
        {
            device.SetClearColor(in clear);
            device.Clear(ClearBufferMask.ColorBufferBit);
        }
    }
}
