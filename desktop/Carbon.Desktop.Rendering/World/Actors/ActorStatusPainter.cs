// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>Draws the status effects an actor shows on its body and around its head.</summary>
internal static class ActorStatusPainter
{
    internal static void Draw(
        GeometryBatch batch,
        Vector2 footPos,
        float radius,
        float actorHeight,
        ActorVisualEffectMask vfx,
        float animTime,
        ulong seed)
    {
        float phaseSeed = seed % 17 * 0.37f;
        if ((vfx & ActorVisualEffectMask.Stunned) != 0)
        {
            Vector2 headCenter = footPos + new Vector2(0f, -(actorHeight + 4f));
            for (int i = 0; i < 3; i++)
            {
                float a = (animTime * 5.5f) + phaseSeed + (i * (MathF.Tau / 3f));
                Vector2 p = headCenter + new Vector2(MathF.Cos(a) * MathF.Max(6f, radius * 0.85f), MathF.Sin(a) * 2.5f);
                batch.FillCircle(p, 2.0f, StatusEffectTints.Stun, segments: 6);
            }
        }

        if ((vfx & ActorVisualEffectMask.Burning) != 0)
        {
            for (int i = 0; i < 3; i++)
            {
                float cycle = ((animTime * 1.8f) + phaseSeed + (i * 0.33f)) % 1f;
                float xOff = (i - 1) * (radius * 0.55f);
                Vector2 p = footPos + new Vector2(xOff, -4f - (cycle * actorHeight * 0.9f));
                batch.FillCircle(p, 2.2f * (1f - (cycle * 0.5f)), StatusEffectTints.Burn, segments: 6);
            }
        }

        if ((vfx & ActorVisualEffectMask.Poisoned) != 0)
        {
            for (int i = 0; i < 3; i++)
            {
                float cycle = ((animTime * 1.4f) + phaseSeed + 0.2f + (i * 0.33f)) % 1f;
                float xOff = ((i % 2 == 0 ? 1f : -1f) * radius * 0.5f) + (MathF.Sin((animTime * 4f) + i) * 2f);
                Vector2 p = footPos + new Vector2(xOff, -3f - (cycle * actorHeight * 0.8f));
                batch.FillCircle(p, 1.9f, StatusEffectTints.Poison, segments: 6);
            }
        }

        if ((vfx & ActorVisualEffectMask.Bleeding) != 0)
        {
            for (int i = 0; i < 2; i++)
            {
                float cycle = ((animTime * 1.6f) + phaseSeed + 0.5f + (i * 0.5f)) % 1f;
                float xOff = (i == 0 ? -0.45f : 0.45f) * radius;
                Vector2 p = footPos + new Vector2(xOff, -(actorHeight * 0.55f) + (cycle * actorHeight * 0.5f));
                batch.FillCircle(p, 1.8f, StatusEffectTints.Bleed, segments: 6);
            }
        }
    }
}
