// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Effects.Skills;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Effects;

/// <summary>
/// The leaves of a heal that no skill shows, such as a potion's: they rise by whoever was healed for
/// <see cref="Seconds"/>. At most <see cref="Capacity"/> at once, the oldest giving way.
/// </summary>
internal sealed class PotionLeaves
{
    /// <summary>How long the leaves rise.</summary>
    public const float Seconds = 0.4f;

    /// <summary>Most heals shown at once.</summary>
    public const int Capacity = 8;

    private readonly Sip[] _sips = new Sip[Capacity];
    private int _next;

    /// <summary>Gets how many heals show leaves (tests).</summary>
    public int Rising
    {
        get
        {
            int rising = 0;
            foreach (Sip sip in _sips)
            {
                rising += sip.Left > 0f ? 1 : 0;
            }

            return rising;
        }
    }

    /// <summary>
    /// Takes one event of a fight: a heal of a figure that is not casting the heal skill starts its leaves. Experience and
    /// gains, which are told as heals with words, do not.
    /// </summary>
    public void Note(in CombatFeedbackEvent ev, in ActionState own, IReadOnlyList<RemoteEntityView> remotes)
    {
        if (!ev.IsHeal || ev.IsExperience || ev.Label is not null || ev.Amount <= 0f || ev.TargetNetworkId == 0UL)
        {
            return;
        }

        if (ev.IsLocalVictim ? Casts(own.IsActive, own.Kind) : Casting(remotes, ev.TargetNetworkId))
        {
            return;
        }

        _sips[_next] = new Sip(ev.TargetNetworkId, ev.IsLocalVictim, Seconds);
        _next = (_next + 1) % Capacity;
    }

    /// <summary>Ages the leaves.</summary>
    public void Update(float dt)
    {
        for (int i = 0; i < _sips.Length; i++)
        {
            _sips[i] = _sips[i] with { Left = MathF.Max(0f, _sips[i].Left - dt) };
        }
    }

    /// <summary>Draws the leaves where their figures now stand.</summary>
    public void Draw(GeometryBatch batch, IWorldTerrainView terrain)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(terrain);
        foreach (Sip sip in _sips)
        {
            if (sip.Left <= 0f)
            {
                continue;
            }

            float share = 1f - (sip.Left / Seconds);
            if (sip.Own)
            {
                PixelSurface surface = new(batch);
                HealPainter.Sip(ref surface, terrain.LocalPlayerInterpolatedPosition, share);
                continue;
            }

            IReadOnlyList<RemoteEntityView> remotes = terrain.RemoteEntities;
            for (int i = 0; i < remotes.Count; i++)
            {
                if (remotes[i].NetworkId == sip.Target)
                {
                    PixelSurface surface = new(batch);
                    HealPainter.Sip(ref surface, remotes[i].Position, share);
                    break;
                }
            }
        }
    }

    /// <summary>Drops every leaf.</summary>
    public void Forget() => Array.Clear(_sips);

    private static bool Casts(bool active, ActionAnimationKind kind) => active && kind == ActionAnimationKind.SelfAura;

    private static bool Casting(IReadOnlyList<RemoteEntityView> remotes, ulong id)
    {
        for (int i = 0; i < remotes.Count; i++)
        {
            if (remotes[i].NetworkId == id)
            {
                return remotes[i].ActiveActionKind == ActionAnimationKind.SelfAura;
            }
        }

        return false;
    }

    private readonly record struct Sip(ulong Target, bool Own, float Left);
}
