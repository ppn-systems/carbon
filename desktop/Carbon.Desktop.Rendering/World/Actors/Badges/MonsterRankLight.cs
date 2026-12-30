// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Pets;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Actors.Badges;

/// <summary>
/// The light a figure gives by what it is: violet for an elite, pulsing crimson for a boss, so that they read as threats in
/// the dark, and the warm glow of a glowing pet (ADR-104 D4). Under the ground a normal monster has a faint light at its
/// feet, so that its shape reads, which names nothing.
/// </summary>
internal static class MonsterRankLight
{
    /// <summary>Gets the faint light at the feet of a normal monster under the ground, if it gives one.</summary>
    public static bool TryGetFootLight(in RemoteEntityView remote, float share, out PointLight light)
    {
        if (remote.Kind != EntityKind.Monster || remote.Rank != MonsterRank.Normal || share <= 0f)
        {
            light = default;
            return false;
        }

        light = new PointLight(remote.Position, 44f, new ColorRgba(0x9F, 0xB4, 0xD6), 0.22f * share, Coreless: true, Unnaming: true);
        return true;
    }

    /// <summary>Gets the light of a figure, if it gives one.</summary>
    /// <param name="remote">The figure. A pet's trait travels as its weapon upgrade level.</param>
    /// <param name="share">How much of the light a monster still gives, 0..1: a falling one gives less.</param>
    /// <param name="time">Animation time in seconds.</param>
    /// <param name="light">The light.</param>
    public static bool TryGet(in RemoteEntityView remote, float share, float time, out PointLight light)
    {
        if (remote.Kind == EntityKind.Pet && remote.WeaponUpgradeLevel == (byte)PetTrait.Glow)
        {
            light = new PointLight(remote.Position + new Vector2(0f, -remote.Radius), 130f, new ColorRgba(255, 214, 140), 0.6f);
            return true;
        }

        if (remote.Kind != EntityKind.Monster || remote.Rank == MonsterRank.Normal || share <= 0f)
        {
            light = default;
            return false;
        }

        Vector2 centre = remote.Position + new Vector2(0f, -remote.Radius);
        if (remote.Rank == MonsterRank.Boss)
        {
            float pulse = 0.85f + (0.15f * MathF.Sin(time * 2.4f));
            light = new PointLight(centre, 150f * pulse, new ColorRgba(255, 64, 48), 0.6f * pulse * share);
        }
        else
        {
            light = new PointLight(centre, 72f, new ColorRgba(170, 96, 255), 0.35f * share);
        }

        return true;
    }
}
