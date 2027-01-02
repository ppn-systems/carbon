// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Rendering.Common.LightingAndWeather;
using Carbon.Contracts.Maps.Building;
using Carbon.Graphics.Batching.Common;

namespace Carbon.App.Rendering.World.Structures.Lighting;

/// <summary>
/// The one table of which structure gives which light, and how a light flickers and enters the frame's list. Every kind
/// that has a <c>lightRadius</c> in structures.json has a row here, and so have the chest of a crypt, which glows by itself, and the embers of a ruin,
/// which have no radius there because a radius keeps monsters away.
/// </summary>
internal static class StationLights
{
    private const float FireFlicker = 0.07f;
    private const float LampFlicker = 0.03f;

    private static readonly ColorRgba s_fire = new(0xFF, 0xBC, 0x44);
    private static readonly ColorRgba s_lantern = new(0xFF, 0xB7, 0x66);
    private static readonly ColorRgba s_waystone = new(0x6F, 0xC8, 0xFF);
    private static readonly ColorRgba s_star = new(0xFF, 0x6A, 0x5A);
    private static readonly ColorRgba s_pumpkin = new(0xFF, 0x9A, 0x3C);
    private static readonly ColorRgba s_hoard = new(0x2D, 0xD4, 0xBF);
    private static readonly ColorRgba s_spring = new(0xFF, 0xA8, 0x58);
    private static readonly ColorRgba s_ember = new(0xC8, 0x30, 0x20);

    // Where each light sits on its tile, its radius and brightness, its colour and how far it flickers.
    private static readonly (StructureKind Kind, StationLight Light)[] s_table =
    [
        (StructureKind.Campfire, new(new Vector2(16f, 12f), 155f, 0.88f, s_fire, FireFlicker)),
        (StructureKind.StandingTorch, new(new Vector2(16f, 6f), 176f, 0.88f, s_fire, FireFlicker)),
        (StructureKind.WallTorch, new(new Vector2(16f, 8f), 164f, 0.84f, s_fire, FireFlicker)),
        (StructureKind.CookingPot, new(new Vector2(16f, 19f), 118f, 0.72f, s_fire, FireFlicker)),
        (StructureKind.Furnace, new(new Vector2(16f, 24f), 120f, 0.80f, s_fire, FireFlicker)),
        (StructureKind.Waystone, new(new Vector2(16f, 8f), 132f, 0.80f, s_waystone, LampFlicker)),
        (StructureKind.Fireplace, new(new Vector2(16f, 24f), 120f, 0.80f, s_fire, FireFlicker)),
        (StructureKind.Chandelier, new(new Vector2(16f, 14f), 130f, 0.60f, s_fire, LampFlicker)),
        (StructureKind.StarLantern, new(new Vector2(16f, 13f), 80f, 0.60f, s_star, LampFlicker)),
        (StructureKind.JackOLantern, new(new Vector2(16f, 19f), 70f, 0.60f, s_pumpkin, LampFlicker)),
        (StructureKind.CryptChest, new(new Vector2(16f, 14f), 90f, 0.60f, s_hoard, LampFlicker)),
        (StructureKind.MinerCache, new(new Vector2(12f, 8f), 62f, 0.55f, s_hoard, LampFlicker)),
        (StructureKind.OldChest, new(new Vector2(16f, 16f), 70f, 0.55f, s_hoard, LampFlicker)),
        (StructureKind.Lighthouse, new(new Vector2(48f, 74f), 48f, 0.16f, s_lantern, LampFlicker)),
        (StructureKind.SpringLantern, new(new Vector2(16f, 2f), 150f, 0.82f, s_lantern, LampFlicker)),
        (StructureKind.HotSpring, new(new Vector2(112f, 80f), 80f, 0.30f, s_spring, 0f)),
        (StructureKind.EmberBowl, new(new Vector2(48f, 18f), 80f, 0.50f, s_ember, 0f)),
        (StructureKind.GatePillar, new(new Vector2(16f, -8f), 45f, 0.35f, s_ember, 0f)),
    ];

    private static readonly StructureKind[] s_kinds = Array.ConvertAll(s_table, static row => row.Kind);

    /// <summary>Gets the light at the glass of one lantern.</summary>
    public static StationLight StallLamp => new(default, 112f, 0.55f, s_lantern, LampFlicker);

    /// <summary>Gets the one light two lanterns of a stall share where the picture is plain.</summary>
    public static StationLight PairLamp => new(default, 140f, 0.55f, s_lantern, LampFlicker);

    /// <summary>Gets the kinds that give light.</summary>
    public static ReadOnlySpan<StructureKind> Kinds => s_kinds;

    /// <summary>Gets the light of a kind; a furnace has it only while it is lit, which its index decides.</summary>
    public static bool TryGet(StructureKind kind, out StationLight light)
    {
        foreach ((StructureKind of, StationLight found) in s_table)
        {
            if (of == kind)
            {
                light = found;
                return true;
            }
        }

        light = default;
        return false;
    }

    /// <summary>
    /// Adds a light at <paramref name="at"/> when its own reach touches <paramref name="view"/>, flickering on its own time.
    /// </summary>
    /// <param name="lights">The frame's lights.</param>
    /// <param name="light">What shines.</param>
    /// <param name="at">World position.</param>
    /// <param name="time">Animation time in seconds.</param>
    /// <param name="seed">What keeps two lights from flickering together.</param>
    /// <param name="steady">No flicker (<c>reduce_flashes</c>).</param>
    /// <param name="view">The view in world units.</param>
    /// <param name="share">How much of its brightness it has now.</param>
    public static void Shine(
        List<PointLight> lights, in StationLight light, Vector2 at, float time, float seed, bool steady, in RectangleF view, float share = 1f)
    {
        ArgumentNullException.ThrowIfNull(lights);
        float dx = MathF.Max(0f, MathF.Max(view.X - at.X, at.X - (view.X + view.Width)));
        float dy = MathF.Max(0f, MathF.Max(view.Y - at.Y, at.Y - (view.Y + view.Height)));
        float reach = light.Radius * (1f + light.Flicker);
        if (share <= 0f || (dx * dx) + (dy * dy) > reach * reach)
        {
            return;
        }

        float phase = seed * MathF.Tau;
        float flicker = steady
            ? 1f
            : 1f + (light.Flicker * ((0.65f * MathF.Sin((time * 11.5f) + phase)) + (0.35f * MathF.Cos((time * 18.7f) + phase))));
        lights.Add(new PointLight(at, light.Radius * flicker, light.Color, light.Intensity * share * flicker));
    }
}
