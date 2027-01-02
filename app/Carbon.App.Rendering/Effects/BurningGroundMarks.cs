// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Abstractions.World.Combat;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Rendering.Common;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Creatures.Definitions;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.App.Rendering.Effects;

/// <summary>
/// The ground a monster's spell has set alight. No packet tells of it: the strike and the monster's own attack list do,
/// as the server burns it for <see cref="AttackProfileDefinition.LingerTicks"/>. A patch goes out with its monster.
/// Purely presentational and free of allocations.
/// </summary>
internal sealed class BurningGroundMarks
{
    /// <summary>How many patches burn at once; as many as the server keeps.</summary>
    public const int Capacity = 64;

    private const float TicksPerSecond = 30f;
    private const int Embers = 12;

    private static readonly ColorRgba s_scorch = new(70, 22, 14, 130);
    private static readonly ColorRgba s_heart = new(190, 62, 24, 120);
    private static readonly ColorRgba s_rim = new(255, 140, 40, 220);
    private static readonly ColorRgba s_ember = new(255, 210, 96, 235);

    private readonly Patch[] _patches = new Patch[Capacity];

    /// <summary>Gets how many patches burn now.</summary>
    public int Count
    {
        get
        {
            int count = 0;
            for (int i = 0; i < _patches.Length; i++)
            {
                count += _patches[i].Left > 0f ? 1 : 0;
            }

            return count;
        }
    }

    /// <summary>Lights what has just struck, burns the patches down and puts out those of monsters that are gone.</summary>
    public void Update(IReadOnlyList<RemoteEntityView> remotes, MonsterCatalog monsters, float dt)
    {
        for (int p = 0; p < _patches.Length; p++)
        {
            if (_patches[p].Left > 0f)
            {
                _patches[p].Left = Lives(remotes, _patches[p].Owner) ? _patches[p].Left - dt : 0f;
            }
        }

        for (int i = 0; i < remotes.Count; i++)
        {
            RemoteEntityView remote = remotes[i];
            AttackPhaseView attack = remote.Attack;
            if (attack.AttackKind != AttackKind.Spell || attack.StrikeSeconds is not { } struck)
            {
                continue;
            }

            float left = (LingerTicksOf(monsters, remote.ArchetypeId, in attack) / TicksPerSecond) - struck;
            if (left > 0f)
            {
                this.Light(remote.NetworkId, attack.Target, attack.AreaRadius, left);
            }
        }
    }

    /// <summary>Draws the patches flat on the ground.</summary>
    public void Draw(GeometryBatch batch, float time, bool reduceMotion)
    {
        for (int p = 0; p < _patches.Length; p++)
        {
            Patch patch = _patches[p];
            if (patch.Left <= 0f)
            {
                continue;
            }

            // The last second dies down.
            float strength = Math.Min(1f, patch.Left);
            float rx = patch.Radius;
            float ry = patch.Radius;
            PixelGround.SteppedDisk(batch, patch.Centre, rx, ry, Faded(s_heart, strength), Faded(s_scorch, strength));
            PixelGround.Ring(batch, patch.Centre, rx, ry, Faded(s_rim, strength));
            float pixel = PixelGround.Pixel(batch);
            float beat = reduceMotion ? 0f : time * 2.2f;
            for (int e = 0; e < Embers; e++)
            {
                float turn = beat + (e * 2.399963f);
                float out01 = 0.2f + (0.7f * ((e * 0.618034f) % 1f));
                Vector2 at = patch.Centre + (new Vector2(MathF.Cos(e * 2.399963f) * rx, MathF.Sin(e * 2.399963f) * ry) * out01);
                float size = pixel * (2f + MathF.Abs(MathF.Sin(turn * 2f)) * 2f);
                PixelGround.Disk(batch, at, size, size, Faded(s_ember, strength));
            }
        }
    }

    private static ColorRgba Faded(ColorRgba color, float strength) => color.WithAlpha((byte)(color.A * strength));

    private static bool Lives(IReadOnlyList<RemoteEntityView> remotes, ulong networkId)
    {
        for (int i = 0; i < remotes.Count; i++)
        {
            if (remotes[i].NetworkId == networkId)
            {
                return remotes[i].CurrentHealth > 0f;
            }
        }

        return false;
    }

    // The catalog's attack that struck is the spell of this archetype with the reach the server announced.
    private static uint LingerTicksOf(MonsterCatalog monsters, ushort archetype, in AttackPhaseView attack)
    {
        ReadOnlySpan<MonsterDefinition> definitions = monsters.Definitions;
        for (int i = 0; i < definitions.Length; i++)
        {
            if (definitions[i].ArchetypeId != archetype)
            {
                continue;
            }

            IReadOnlyList<AttackProfileDefinition> attacks = definitions[i].Attacks;
            for (int k = 0; k < attacks.Count; k++)
            {
                if (attacks[k].LingerTicks > 0 && MathF.Abs(attacks[k].AreaRadius - attack.AreaRadius) < 1f)
                {
                    return attacks[k].LingerTicks;
                }
            }
        }

        return 0;
    }

    private void Light(ulong owner, Vector2 centre, float radius, float left)
    {
        int free = -1;
        for (int p = 0; p < _patches.Length; p++)
        {
            if (_patches[p].Left <= 0f)
            {
                free = free < 0 ? p : free;
            }
            else if (_patches[p].Owner == owner && Vector2.DistanceSquared(_patches[p].Centre, centre) < 1f)
            {
                // The same strike, told again.
                return;
            }
        }

        if (free >= 0)
        {
            _patches[free] = new Patch(owner, centre, radius, left);
        }
    }

    private record struct Patch(ulong Owner, Vector2 Centre, float Radius, float Left);
}
