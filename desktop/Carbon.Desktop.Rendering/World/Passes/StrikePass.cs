// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Seasons;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Passes;

/// <summary>Lightning and fireworks: what flashes over the lit world, each in a batch only when there is something.</summary>
internal sealed class StrikePass(SceneSky scene, ImpactPresenter impact)
{
    private LightningImpulse _impulse;

    /// <summary>Takes a strike that landed: it lights the sky and shakes the view.</summary>
    public void Advance(IWorldReadModel world, float tileSize, float dt, ImpactFeelOptions feel)
    {
        (uint landed, Vector2 strike) = world.Lightning.Landed();
        float trauma = _impulse.Step(dt, landed, strike, world.LocalPlayerInterpolatedPosition, tileSize, feel.ReduceFlashes);
        scene.StrikeBoost = _impulse.Boost;
        if (trauma > 0f && feel.ScreenShake)
        {
            impact.AddTrauma(trauma);
        }
    }

    public void Draw(in WorldFrame frame, GeometryBatch batch)
    {
        DrawLightning(in frame, batch);
        DrawFireworks(in frame, batch);
    }

    private static void DrawLightning(in WorldFrame frame, GeometryBatch batch)
    {
        Span<LightningView> strikes = stackalloc LightningView[16];
        int count = frame.World.Lightning.Copy(strikes);
        if (count == 0)
        {
            return;
        }

        batch.Begin(frame.ViewProj);
        for (int i = 0; i < count; i++)
        {
            LightningRenderer.Draw(batch, in strikes[i], frame.TileSize, frame.Feel.ReduceFlashes);
        }

        batch.End();
    }

    private static void DrawFireworks(in WorldFrame frame, GeometryBatch batch)
    {
        Span<FireworkView> shots = stackalloc FireworkView[FireworkLights.Shots];
        int count = frame.World.Season.CopyFireworks(shots);
        if (count == 0)
        {
            return;
        }

        batch.Begin(frame.ViewProj);
        for (int i = 0; i < count; i++)
        {
            FireworkRenderer.Draw(batch, in shots[i], frame.Feel.ReduceFlashes);
        }

        batch.End();
    }
}
