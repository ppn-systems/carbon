// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Abstractions.Events;
using Carbon.App.Abstractions.World.Exploration;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.Common.LightingAndWeather;
using Carbon.App.Rendering.Feedback.NumbersAndImpacts;
using Carbon.App.Rendering.World;
using Carbon.App.Rendering.World.Frame;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.App.Rendering.Composition.Passes;

/// <summary>
/// The charges of a frame: reads them once, starts the sheets and the shake of each blast once, and draws them. It
/// shows what the server told and decides nothing.
/// </summary>
internal sealed class ChargeStage(SpriteVfxPass sheets, ImpactPresenter impact)
{
    private const int Shown = 48;
    private const float FreshSeconds = 0.5f;
    private const float ShakeRangeTiles = 14f;

    private readonly ChargeView[] _charges = new ChargeView[Shown];
    private readonly uint[] _burst = new uint[Shown * 2];
    private int _count;

    /// <summary>Reads the charges and sets off what is new this frame.</summary>
    public void Advance(IChargeSession session, Vector2 listener, float tileSize, ImpactFeelOptions feel)
    {
        _count = session.Copy(_charges);
        for (int i = 0; i < _count; i++)
        {
            ref readonly ChargeView charge = ref _charges[i];
            float age = -charge.SecondsToBlast;
            ref uint seen = ref _burst[charge.Number % (uint)_burst.Length];
            if (age < 0f)
            {
                sheets.Prepare(VfxClipId.ExplosionEpicLarge);
                sheets.Prepare(VfxClipId.ShockwaveCircle);
                sheets.Prepare(VfxClipId.SmokeSlamLarge);
            }

            if (age < 0f || seen == charge.Number)
            {
                continue;
            }

            seen = charge.Number;

            // A blast that was long over when it was first seen stays silent and still.
            if (age < FreshSeconds)
            {
                this.Burst(in charge, listener, tileSize, feel);
            }
        }
    }

    /// <summary>Draws the charge in hand faintly on the aimed tile, with the circle it will blast.</summary>
    public static void DrawAim(in WorldFrame frame, GeometryBatch batch, in ChargeAim aim)
    {
        if (!aim.IsShown)
        {
            return;
        }

        batch.Begin(frame.ViewProj);
        ChargePainter.DrawAim(batch, in aim, frame.TileSize, frame.Plain);
        batch.End();
    }

    /// <summary>Draws the ground under the figures and adds the light.</summary>
    public void DrawGround(in WorldFrame frame, GeometryBatch batch, List<PointLight> lights)
    {
        ChargeFeel feel = FeelOf(in frame);
        for (int i = 0; i < _count; i++)
        {
            ChargePainter.DrawGround(batch, in _charges[i], frame.TileSize, frame.Time, feel);
            ChargePainter.Collect(lights, in _charges[i], frame.TileSize, feel);
        }
    }

    /// <summary>Draws the charges over the lit world, in a batch only when there is something.</summary>
    public void DrawOver(in WorldFrame frame, GeometryBatch batch)
    {
        if (_count == 0)
        {
            return;
        }

        ChargeFeel feel = FeelOf(in frame);
        batch.Begin(frame.ViewProj);
        for (int i = 0; i < _count; i++)
        {
            ChargePainter.DrawOver(batch, in _charges[i], frame.TileSize, feel);
        }

        batch.End();
    }

    private static ChargeFeel FeelOf(in WorldFrame frame) => new(frame.Feel.ReduceFlashes, frame.Feel.ReduceMotion, frame.Plain);

    private void Burst(in ChargeView charge, Vector2 listener, float tileSize, ImpactFeelOptions feel)
    {
        float radius = charge.ReachTiles * tileSize;

        // The ring of the sheet is about 150 of its pixels wide, the fireball about 104 and its foot 30 under the middle,
        // the dust about 56.
        float ring = radius * 2.3f / (150f * 0.7f);
        float fire = radius * 2.3f / 104f;
        float dust = radius * 2.2f / 56f;
        sheets.Play(new WorldVfxEvent(VfxClipId.ShockwaveCircle, charge.At, Scale: ring, Additive: false, Silent: true));
        sheets.Play(new WorldVfxEvent(VfxClipId.SmokeSlamLarge, charge.At, Scale: dust, DelaySeconds: 0.08f, Silent: true));
        // Laid over the ground rather than added to it: added, the dark of its cloud turns pale over grass.
        sheets.Play(new WorldVfxEvent(
            VfxClipId.ExplosionEpicLarge, charge.At - new Vector2(0f, 30f * fire), Scale: fire, Additive: false, Silent: true));

        float tiles = Vector2.Distance(charge.At, listener) / tileSize;
        if (feel.ScreenShake && !feel.ReduceMotion && tiles < ShakeRangeTiles)
        {
            impact.AddTrauma((0.35f + (charge.ReachTiles * 0.14f)) * (1f - (tiles / ShakeRangeTiles)));
        }
    }
}
