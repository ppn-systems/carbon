// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Rendering.Common.LightingAndWeather;
using Carbon.App.VectorArt;
using Carbon.App.VectorArt.Compiled;
using Carbon.App.VectorArt.Compiled.Rigs;
using Carbon.App.VectorArt.Rendering;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Presence;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;

namespace Carbon.App.Rendering.World.Actors.Badges;

/// <summary>
/// The lights creatures and villagers carry on their own bodies (the <c>lights</c> of their art file): collected for those in
/// view, placed like their shapes (scaled with the drawn height, mirrored when facing west), breathing slowly and
/// brighter through a wind-up. They show in the dark only, like every lamp.
/// </summary>
internal static class CreatureLights
{
    /// <summary>Most creature lights in one frame.</summary>
    internal const int MaxLights = 24;

    // The boss of the abyss: a cold rim behind its upper left, so its shape is told apart from the dark.
    private const float RimRadius = 1.2f;
    private const float RimIntensity = 0.35f;
    private static readonly ColorRgba s_rim = new(111, 200, 255);

    // How far a breath swings around the file's intensity.
    private const float BreathSwing = 0.25f;

    /// <summary>Adds the lights of the creatures in view to <paramref name="lights"/>.</summary>
    /// <param name="lights">The frame's light list.</param>
    /// <param name="art">The art the rigs are looked up in.</param>
    /// <param name="others">The remote entities.</param>
    /// <param name="view">The visible world rectangle.</param>
    /// <param name="time">Animation time in seconds.</param>
    /// <param name="steady">Whether breathing is held still (reduced flashes, Low quality).</param>
    /// <param name="afterDark">Whether it is night, when a person wears the lights of its night dress.</param>
    /// <param name="terrain">The ground, which says what stands in the abyss.</param>
    public static void Collect(List<PointLight> lights, IVectorArtLibrary? art, IReadOnlyList<RemoteEntityView> others, in RectangleF view, float time, bool steady, bool afterDark, ChunkWorld2D terrain)
    {
        ArgumentNullException.ThrowIfNull(lights);
        ArgumentNullException.ThrowIfNull(others);
        if (art is null)
        {
            return;
        }

        int added = 0;
        for (int i = 0; i < others.Count && added < MaxLights; i++)
        {
            RemoteEntityView creature = others[i];
            CompiledVectorRig? rig = null;
            bool found = creature.Kind switch
            {
                EntityKind.Monster => art.TryGetMonster(creature.ArchetypeId, out rig),
                EntityKind.Npc => art.TryGetNpc(creature.ArchetypeId, out rig),
                EntityKind.Player or EntityKind.Pet or EntityKind.Projectile or EntityKind.LootDrop or _ => false,
            };
            CompiledRigLight[] carried = rig is null ? [] : afterDark && rig.Night is { } night ? night.Lights : rig.Lights;
            // One that lies hidden gives itself away by no light.
            if (!found || rig is null || (creature.VisualEffects & ActorVisualEffectMask.Hidden) != 0)
            {
                continue;
            }

            if (creature.Rank == MonsterRank.Boss && creature.Kind == EntityKind.Monster && terrain.Water.GetWaterDepthAt(creature.Position) >= WaterDepth.AbyssFrom)
            {
                float body = ActorClipResolver.DrawnHeight(rig, in creature);
                Vector2 behind = creature.Position + new Vector2(-body * 0.45f, creature.Radius - (body * 0.95f));
                if (DiverLights.Reaches(in view, behind, body * RimRadius))
                {
                    lights.Add(new PointLight(behind, body * RimRadius, s_rim, RimIntensity));
                    added++;
                }
            }

            if (carried.Length == 0)
            {
                continue;
            }

            float scale = ActorClipResolver.DrawnHeight(rig, in creature) / rig.DesignHeight;
            Vector2 foot = creature.Position + new Vector2(0f, creature.Radius);
            Direction8 drawn = DirectionExtensions.FromVector(ActorClipResolver.Facing(in creature), Direction8.South);
            float side = VectorRigRenderer.IsMirrored(drawn) ? -scale : scale;
            bool windingUp = creature.Attack.Phase == AttackPhase.Windup;
            for (int k = 0; k < carried.Length && added < MaxLights; k++)
            {
                ref readonly CompiledRigLight light = ref carried[k];
                Vector2 position = foot + new Vector2(light.Offset.X * side, light.Offset.Y * scale);
                if (!DiverLights.Reaches(in view, position, light.Radius))
                {
                    continue;
                }

                float breath = steady || light.BreathSeconds <= 0f
                    ? 1f
                    : 1f + (BreathSwing * MathF.Sin((time * MathF.Tau / light.BreathSeconds) + (creature.NetworkId % 17UL) + (k * 0.9f)));
                float boost = windingUp ? light.WindupScale : 1f;
                lights.Add(new PointLight(position, light.Radius, light.Color, light.Intensity * breath * boost));
                added++;
            }
        }
    }
}
