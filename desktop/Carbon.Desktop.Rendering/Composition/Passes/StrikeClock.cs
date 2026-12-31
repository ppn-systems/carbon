// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.Feedback.NumbersAndImpacts;

namespace Carbon.Desktop.Rendering.Composition.Passes;

/// <summary>What a strike of lightning does as time goes: it lights the sky and shakes the view.</summary>
internal sealed class StrikeClock(SceneSky scene, ImpactPresenter impact)
{
    private LightningImpulse _impulse;

    /// <summary>Takes a strike that landed.</summary>
    public void Advance(IWorldTerrainView terrain, float tileSize, float dt, ImpactFeelOptions feel)
    {
        (uint landed, Vector2 strike) = terrain.Lightning.Landed();
        float trauma = _impulse.Step(dt, landed, strike, terrain.LocalPlayerInterpolatedPosition, tileSize, feel.ReduceFlashes);
        scene.StrikeBoost = _impulse.Boost;
        if (trauma > 0f && feel.ScreenShake)
        {
            impact.AddTrauma(trauma);
        }
    }
}
