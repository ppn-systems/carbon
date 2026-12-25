// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Arenas;

/// <summary>
/// The ring of a duel on the ground (ADR-084): it draws itself from the two fighters outward through the countdown, stays
/// calm in the fight, brightens where a fighter comes near the edge, burns where one is past it and breaks into dust from
/// the loser's side at the end.
/// </summary>
public sealed class DuelRingPresenter
{
    /// <summary>Time the ring takes to break up.</summary>
    public const float DissolveSeconds = 0.6f;

    private const int Stakes = 8;
    private const float NearTiles = 2f;
    private const float NearArc = 0.21f;
    private const float BurnArc = 0.34f;
    private const float PulseRate = 7f;
    private const float DimNight = 0.25f;
    private const float LightHeight = 9f;
    private const float LightRadius = 46f;
    private const float LightIntensity = 0.42f;

    private static readonly ColorRgba s_dust = new(196, 172, 128, 255);
    private static readonly ColorRgba s_lamp = new(0xFF, 0x9A, 0x3C);

    private readonly GroundRingShape _shape = new();
    private readonly RingGlow[] _glow = new RingGlow[GroundRingShape.Segments];
    private DuelRingSight _sight;
    private float _ownAngle;
    private float _otherAngle;
    private float _breakFrom;
    private float _breaking;

    /// <summary>Gets whether anything of a ring is on the ground.</summary>
    public bool IsShown { get; private set; }

    /// <summary>Gets whether the ring is breaking up.</summary>
    public bool IsBreaking => _breaking > 0f;

    /// <summary>Takes this frame's sight of a running duel.</summary>
    public void Show(in DuelRingSight sight)
    {
        if (!this.IsShown || _breaking > 0f || sight.Centre != _sight.Centre)
        {
            this.Clear();
            _ownAngle = AngleTo(sight.Centre, sight.Own, MathF.PI);
            _otherAngle = AngleTo(sight.Centre, sight.Other ?? ((2f * sight.Centre) - sight.Own), _ownAngle + MathF.PI);
        }

        this.IsShown = true;
        _sight = sight;
    }

    /// <summary>The duel is over: the ring breaks up from the loser's side. Does nothing when no ring shows.</summary>
    /// <param name="otherLost">Whether the opponent lost.</param>
    public void Dissolve(bool otherLost)
    {
        if (!this.IsShown || _breaking > 0f)
        {
            return;
        }

        Vector2 loser = otherLost ? _sight.Other ?? ((2f * _sight.Centre) - _sight.Own) : _sight.Own;
        _breakFrom = AngleTo(_sight.Centre, loser, otherLost ? _otherAngle : _ownAngle);
        _breaking = 0.0001f;
    }

    /// <summary>Takes the ring off the ground at once.</summary>
    public void Clear()
    {
        this.IsShown = false;
        _breaking = 0f;
    }

    /// <summary>Gives each standing stake a faint glow after dark, so the ring is found at night.</summary>
    internal void AppendLights(List<PointLight> lights, float night)
    {
        if (!this.IsShown || night < DimNight)
        {
            return;
        }

        float share = night * (1f - (_breaking / DissolveSeconds));
        for (int i = 0; i < Stakes; i++)
        {
            float angle = StakeAngle(i);
            if (_glow[SegmentOf(angle)] != RingGlow.Gone)
            {
                lights.Add(new PointLight(this.FootOf(angle) - new Vector2(0f, LightHeight), LightRadius, s_lamp, LightIntensity * share));
            }
        }
    }

    internal GroundRingShape Shape => _shape;

    internal ReadOnlySpan<RingGlow> Glow => _glow;

    /// <summary>Paints the ring and its stakes.</summary>
    /// <param name="batch">World geometry, in the ground pass.</param>
    /// <param name="time">Animation time in seconds.</param>
    /// <param name="dt">Frame seconds.</param>
    /// <param name="feel">The player's motion and flash choices.</param>
    /// <param name="plain">Low quality: the shapes stand still.</param>
    internal void Draw(GeometryBatch batch, float time, float dt, ImpactFeelOptions feel, bool plain)
    {
        if (!this.IsShown)
        {
            return;
        }

        if (_breaking > 0f)
        {
            _breaking += MathF.Max(dt, 0f);
            if (_breaking >= DissolveSeconds)
            {
                this.Clear();
                return;
            }
        }

        _shape.Build(_sight.Centre, _sight.Radius, PixelGround.Pixel(batch));
        bool still = plain || feel.ReduceMotion;
        float broken = _breaking / DissolveSeconds;
        float alpha = still ? 1f - broken : 1f;
        this.Lay(still);
        float flare = plain || feel.ReduceFlashes ? 0f : 0.5f + (0.5f * MathF.Sin(time * PulseRate));
        GroundRingPainter.Draw(batch, _shape, _glow, GroundRingPainter.Plain, flare, alpha);
        this.DrawStakes(batch, time, still, alpha);
        if (_breaking > 0f && !still)
        {
            this.DrawDust(batch, broken);
        }
    }

    // Which segments show, and how, this frame.
    private void Lay(bool still)
    {
        float half = GroundRingShape.Turn(_ownAngle, _otherAngle) * 0.5f;
        float farthest = MathF.Max(half, MathF.PI - half);
        float laid = (still ? (_sight.Drawn > 0f ? 1f : 0f) : Math.Clamp(_sight.Drawn, 0f, 1f)) * farthest;
        float broken = still ? 0f : _breaking / DissolveSeconds * MathF.PI;
        for (int i = 0; i < GroundRingShape.Segments; i++)
        {
            float angle = GroundRingShape.AngleOf(i);
            bool reached = MathF.Min(GroundRingShape.Turn(angle, _ownAngle), GroundRingShape.Turn(angle, _otherAngle)) <= laid + 0.001f;
            bool fallen = broken > 0f && GroundRingShape.Turn(angle, _breakFrom) <= broken;
            _glow[i] = reached && !fallen ? RingGlow.Calm : RingGlow.Gone;
        }

        if (_breaking <= 0f)
        {
            this.Warn(_sight.Own);
            if (_sight.Other is { } other)
            {
                this.Warn(other);
            }
        }
    }

    private void Warn(Vector2 fighter)
    {
        float out_ = Vector2.Distance(fighter, _sight.Centre) - _sight.Radius;
        if (out_ < -NearTiles * _sight.TileSize)
        {
            return;
        }

        RingGlow glow = out_ > 0f ? RingGlow.Burning : RingGlow.Near;
        float reach = out_ > 0f ? BurnArc : NearArc;
        float toward = AngleTo(_sight.Centre, fighter, 0f);
        for (int i = 0; i < GroundRingShape.Segments; i++)
        {
            if (_glow[i] != RingGlow.Gone && _glow[i] < glow && GroundRingShape.Turn(GroundRingShape.AngleOf(i), toward) <= reach)
            {
                _glow[i] = glow;
            }
        }
    }

    private void DrawStakes(GeometryBatch batch, float time, bool still, float alpha)
    {
        for (int i = 0; i < Stakes; i++)
        {
            float angle = StakeAngle(i);
            if (_glow[SegmentOf(angle)] == RingGlow.Gone)
            {
                continue;
            }

            Vector2 foot = this.FootOf(angle);
            int lift = still ? 0 : (int)MathF.Round(MathF.Sin((time * 2.6f) + (i * 1.7f)));
            RingStakePainter.Draw(batch, foot, lift, alpha);
        }
    }

    private static float StakeAngle(int stake) => (stake + 0.5f) * MathF.Tau / Stakes;

    private static int SegmentOf(float angle) => Math.Min(GroundRingShape.Segments - 1, (int)(angle / MathF.Tau * GroundRingShape.Segments));

    private Vector2 FootOf(float angle) => _sight.Centre + (new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * _sight.Radius);

    // A few crumbs rise where the line has just broken, on both fronts.
    private void DrawDust(GeometryBatch batch, float broken)
    {
        float px = _shape.Pixel;
        for (int i = 0; i < 24; i++)
        {
            float age = broken - (i / 24f * 0.8f);
            if (age is < 0f or > 0.3f)
            {
                continue;
            }

            float turn = i / 24f * 0.8f * MathF.PI;
            float side = (i & 1) == 0 ? turn : -turn;
            float angle = _breakFrom + side;
            Vector2 at = _sight.Centre + (new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * _sight.Radius);
            float rise = age / 0.3f;
            int column = (int)MathF.Floor(at.X / px) + ((i * 7 % 5) - 2);
            int row = (int)MathF.Floor(at.Y / px) - (int)MathF.Round(rise * 8f);
            PixelGround.Block(batch, px, column, row, 2, 2, s_dust.WithAlphaFactor(1f - rise));
        }
    }

    private static float AngleTo(Vector2 centre, Vector2 point, float otherwise)
    {
        Vector2 offset = point - centre;
        if (offset.LengthSquared() < 1f)
        {
            return Positive(otherwise);
        }

        return Positive(MathF.Atan2(offset.Y, offset.X));
    }

    private static float Positive(float angle)
    {
        float turned = angle % MathF.Tau;
        return turned < 0f ? turned + MathF.Tau : turned;
    }
}
