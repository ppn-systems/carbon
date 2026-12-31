// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World.Activities.Runs;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Feedback.NumbersAndImpacts;
using Carbon.Desktop.Rendering.World.Actors.Poses;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Animation.Poses.Arrivals;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Actors.Badges;

/// <summary>
/// The moment a boss falls into its next phase: it rears for 0.4 s, a ring of squares in the colour of its rage runs out
/// along the ground and the view shakes a little. One boss at a time is shown; fixed storage, no allocation.
/// </summary>
internal sealed class BossPhasePresenter(IVectorArtLibrary? art)
{
    private const float RearSeconds = 0.4f;
    private const float RingSeconds = 0.55f;
    private const int RingCells = 16;
    private const float RingSpread = 60f;
    private const float PhaseTrauma = 0.25f;
    private const string CastClip = "cast";

    private static readonly ColorRgba s_rage = new(236, 74, 62, 255);
    private static readonly ColorRgba s_second = new(255, 154, 60, 255);

    private readonly BossPhaseWatch _watch = new();
    private ulong _shown;
    private float _age = float.PositiveInfinity;
    private ArrivalFigure _figure;

    /// <summary>Watches the bosses in view and advances the one being shown.</summary>
    public void Collect(IWorldReadModel world, IReadOnlyList<RemoteEntityView> remotes, ImpactPresenter impact, ImpactFeelOptions feel, bool low, float dt, SpectacleCells cells)
    {
        _age += dt;
        _figure = default;
        for (int i = 0; i < remotes.Count; i++)
        {
            RemoteEntityView boss = remotes[i];
            if (boss.Kind != EntityKind.Monster || boss.Rank != MonsterRank.Boss || boss.MaxHealth <= 0f || boss.CurrentHealth <= 0f)
            {
                continue;
            }

            if (_watch.Passes(boss.NetworkId, boss.CurrentHealth, boss.MaxHealth, out bool rage))
            {
                _shown = boss.NetworkId;
                _age = 0f;
                if (feel.ScreenShake && !feel.ReduceMotion)
                {
                    impact.AddTrauma(PhaseTrauma);
                }
            }

            if (boss.NetworkId == _shown && _age < RingSeconds)
            {
                this.Show(world, in boss, feel, low, cells, rage);
            }
        }
    }

    /// <summary>Gets the figure of <paramref name="networkId"/> while it rears.</summary>
    public bool TryGet(ulong networkId, out ArrivalFigure figure)
    {
        figure = _figure;
        return networkId == _shown && _figure.Frame.Opacity > 0f;
    }

    private void Show(IWorldReadModel world, in RemoteEntityView boss, ImpactFeelOptions feel, bool low, SpectacleCells cells, bool rage)
    {
        Vector2 ground = ActorFooting.Remote(world, in boss, art).Foot;
        float radius = MathF.Max(boss.Radius * 1.4f, 20f);
        float k = _age / RingSeconds;
        float out01 = 1f - ((1f - k) * (1f - k));
        ArrivalCells squares = cells.Open();
        ColorRgba colour = rage ? s_rage : s_second;
        for (int i = 0; i < RingCells; i++)
        {
            float angle = (i + 0.5f) / RingCells * MathF.Tau;
            float distance = radius + (RingSpread * (low || feel.ReduceMotion ? 0.3f : out01));
            Vector2 at = new(MathF.Cos(angle) * distance, MathF.Sin(angle) * distance * 0.42f);
            squares.Add(at, 7f - (3f * k), 5f - (2f * k), colour, 1f - (k * k), ArrivalLayer.Ground);
        }

        cells.Close(boss.NetworkId, ground, in squares);

        if (_age < RearSeconds && !feel.ReduceMotion)
        {
            float rear = MathF.Sin(_age / RearSeconds * MathF.PI);
            string? clip = art is not null && art.TryGetMonster(boss.ArchetypeId, out CompiledVectorRig? rig) && rig.TryGetAnimation(CastClip, out _)
                ? CastClip
                : null;
            ArrivalFrame frame = ArrivalFrame.Standing with
            {
                Scale = clip is null ? new Vector2(1f - (0.08f * rear), 1f + (0.16f * rear)) : Vector2.One,
            };
            _figure = new ArrivalFigure(frame, ground, clip, _age / RearSeconds);
        }
    }
}
