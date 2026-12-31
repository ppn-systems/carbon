// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Vitals;
using Carbon.Desktop.Rendering.Common;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Building;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Actors.Badges;

/// <summary>
/// Draws the markers that lie on the ground under an actor: flat ellipses one art pixel thick, under every body, so no
/// ring ever crosses a shin. Holds only how far each villager's marker has faded in.
/// </summary>
internal sealed class GroundMarkerRenderer
{
    /// <summary>Villagers that can be fading at once; more simply show nothing until one leaves.</summary>
    private const int MaxVillagers = 32;

    /// <summary>How long a villager's marker takes to fade in or out.</summary>
    public const float VillagerFadeSeconds = 0.12f;

    private const byte VillagerAlpha = 210;

    private static readonly ColorRgba s_self = new(56, 189, 248, 190);
    private static readonly ColorRgba s_villager = new(253, 224, 71);
    private static readonly ColorRgba s_lockInner = new(244, 63, 94, 235);
    private static readonly ColorRgba s_lockOuter = new(250, 204, 21, 190);
    private static readonly ColorRgba s_slow = new(96, 165, 250, 215);
    private static readonly ColorRgba s_frost = new(125, 211, 252, 225);
    private static readonly ColorRgba s_aegis = new(250, 204, 21, 215);
    private static readonly ColorRgba s_haste = new(239, 68, 68, 225);
    private static readonly ColorRgba s_hasteFill = new(249, 115, 22, 80);
    private static readonly ColorRgba s_slimeRim = new(134, 239, 108, 225);
    private static readonly ColorRgba s_slimeFill = new(46, 125, 50, 150);
    private static readonly ColorRgba s_rareSlime = new(74, 222, 128, 200);
    private static readonly ColorRgba s_rareDrop = new(163, 230, 53, 225);

    private readonly ulong[] _villagers = new ulong[MaxVillagers];
    private readonly float[] _shown = new float[MaxVillagers];

    /// <summary>How far the marker of a villager has faded in, 0 to 1.</summary>
    public float VillagerShown(ulong networkId)
    {
        int slot = Array.IndexOf(_villagers, networkId);
        return slot < 0 ? 0f : _shown[slot];
    }

    /// <summary>The local player's own marker: four short arcs, or one full ring in the colour of the rest taken.</summary>
    public static void DrawSelf(GeometryBatch batch, in ActorFooting footing, float animTime, bool reduceFlashes)
    {
        float rx = footing.Radius + 4f;
        if (footing.Rest != RestMode.None)
        {
            Ring(batch, footing.Foot, rx, ActorFeedbackRenderer.ResolveRestRingColor(footing.Rest, reduceFlashes ? 0f : animTime));
            return;
        }

        const float Sweep = 50f * MathF.PI / 180f;
        for (int i = 0; i < 4; i++)
        {
            float from = (MathF.PI * 0.25f) + (i * MathF.PI * 0.5f) - (Sweep * 0.5f);
            PixelGround.Arc(batch, footing.Foot, rx, rx * PixelGround.Flatten, from, Sweep, s_self);
        }
    }

    /// <summary>
    /// A villager shows nothing until the player is within reach to talk; then the near half of a ring fades in.
    /// </summary>
    public void DrawVillager(
        GeometryBatch batch, ulong networkId, in ActorFooting footing, Vector2 position, Vector2 playerPos, HandRule hand, float dt)
    {
        bool near = hand.ReachesPoint(playerPos, position, InteractionReach.TalkPx);
        int slot = Array.IndexOf(_villagers, networkId);
        if (slot < 0)
        {
            if (!near)
            {
                return;
            }

            // Take a free slot; one whose marker has faded out is free again.
            for (int i = 0; i < MaxVillagers && slot < 0; i++)
            {
                slot = _villagers[i] == 0UL || _shown[i] <= 0f ? i : -1;
            }

            if (slot < 0)
            {
                return;
            }

            _villagers[slot] = networkId;
            _shown[slot] = 0f;
        }

        float step = dt / VillagerFadeSeconds;
        _shown[slot] = Math.Clamp(_shown[slot] + (near ? step : -step), 0f, 1f);
        if (_shown[slot] > 0f)
        {
            float rx = footing.Radius + 3f;
            PixelGround.Arc(batch, footing.Foot, rx, rx * PixelGround.Flatten, 0f, MathF.PI, s_villager.WithAlpha((byte)(VillagerAlpha * _shown[slot])));
        }
    }

    /// <summary>The two rings of the locked monster, breathing unless flashes are reduced.</summary>
    public static void DrawLock(GeometryBatch batch, in ActorFooting footing, float animTime, bool reduceFlashes)
    {
        float pulse = footing.Radius + 5.5f + (reduceFlashes ? 0f : MathF.Sin(animTime * 8f) * 1.4f);
        Ring(batch, footing.Foot, pulse, s_lockInner);
        Ring(batch, footing.Foot, pulse + 4f, s_lockOuter);
    }

    /// <summary>The rings of the effects that hold or speed an actor, and of the rare sticky trait.</summary>
    public static void DrawStatusRings(GeometryBatch batch, in ActorFooting footing, ActorVisualEffectMask effects, float animTime, bool reduceFlashes)
    {
        float time = reduceFlashes ? 0f : animTime;
        float r = footing.Radius;
        Vector2 foot = footing.Foot;
        if ((effects & ActorVisualEffectMask.RareSlimedTrait) != 0)
        {
            Ring(batch, foot, r * 1.4f * (0.94f + (0.06f * MathF.Sin(time * 4.5f))), s_rareSlime);
            float px = PixelGround.Pixel(batch);
            for (int i = 0; i < 3; i++)
            {
                float angle = (animTime * 2.1f) + (i * (MathF.Tau / 3f));
                Vector2 at = foot + new Vector2(MathF.Cos(angle) * r * 1.4f, MathF.Sin(angle) * r * 1.4f * PixelGround.Flatten);
                PixelGround.Block(batch, px, (int)MathF.Round(at.X / px) - 1, (int)MathF.Round(at.Y / px) - 1, 2, 2, s_rareDrop);
            }
        }

        if ((effects & ActorVisualEffectMask.WarHaste) != 0)
        {
            float rx = r * 1.5f * (0.94f + (0.08f * MathF.Sin(time * 11f)));
            PixelGround.Disk(batch, foot, rx, rx * PixelGround.Flatten, s_hasteFill);
            Ring(batch, foot, rx, s_haste);
        }

        if ((effects & ActorVisualEffectMask.Slimed) != 0)
        {
            float rx = r * 1.5f * (0.94f + (0.08f * MathF.Sin(time * 6f)));
            PixelGround.Disk(batch, foot, rx, rx * PixelGround.Flatten, s_slimeFill);
            Ring(batch, foot, rx, s_slimeRim);
        }
        else if ((effects & ActorVisualEffectMask.Slowed) != 0)
        {
            Ring(batch, foot, r * 1.4f, s_slow);
        }

        if ((effects & ActorVisualEffectMask.Frostbite) != 0)
        {
            Ring(batch, foot, r * 1.6f, s_frost);
        }

        if ((effects & ActorVisualEffectMask.IronAegis) != 0)
        {
            Ring(batch, foot, r * 1.8f, s_aegis);
        }
    }

    private static void Ring(GeometryBatch batch, Vector2 foot, float rx, ColorRgba color) =>
        PixelGround.Ring(batch, foot, rx, rx * PixelGround.Flatten, color);
}
