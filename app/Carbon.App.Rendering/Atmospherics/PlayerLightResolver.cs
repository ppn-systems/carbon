// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.App.Abstractions.StatusEffects;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Rendering.Common.LightingAndWeather;
using Carbon.Combat.Statuses.Config;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;

namespace Carbon.App.Rendering.Atmospherics;

/// <summary>
/// Resolves the local player's <see cref="PlayerLightProfile"/> from equipped/held item light specs
/// (<see cref="ItemArchetype.Light"/>) and active status effects (<c>night_vision</c>, <c>sinking_light</c>) using narrow ISP
/// views.
/// </summary>
internal static class PlayerLightResolver
{
    private const float DefaultLanternRadius = 110f;
    private const float DefaultLanternIntensity = 0.40f;
    // Under the ground the same small lantern is trimmed up, still well short of any light one makes.
    private const float UndergroundLanternRadius = 130f;
    private const float UndergroundLanternIntensity = 0.60f;
    private const float NightVisionMinRadius = 310f;
    private const float NightVisionMinIntensity = 0.82f;
    private const string NightVisionEffectKey = "night_vision";
    private const string ShrineSightEffectKey = "shrine_sight";
    private const string SinkingLightEffectKey = "sinking_light";

    // What is left of the light at the bottom of its sinking, and how long it takes to go and to come back.
    private const float SunkShare = 0.45f;
    private const float SinkEaseSeconds = 0.5f;
    private const float SteadySinkEaseSeconds = 1.5f;
    private const float GutterShare = 0.08f;
    private const float GutterRate = 23f;

    private static readonly ColorRgba s_defaultLanternColor = new(255, 206, 150);
    private static readonly ColorRgba s_nightVisionLightColor = new(210, 232, 255);

    /// <summary>
    /// Resolves the local player's zero-allocation <see cref="PlayerLightProfile"/> from the active hotbar item,
    /// accessory slots (<see cref="PlayerInventoryLayout.Accessory1Slot"/> and
    /// <see cref="PlayerInventoryLayout.Accessory2Slot"/>), and active <c>night_vision</c> status effect.
    /// </summary>
    /// <remarks>
    /// While <c>sinking_light</c> lasts the light draws back (ADR-231 D4); with <paramref name="steady"/>, for one who
    /// asked for fewer flashes, it does so as an even fade and does not gutter.
    /// </remarks>
    public static PlayerLightProfile Resolve(
        IWorldInventoryView inventory, IWorldCombatView combat, bool underground = false, bool steady = false)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(combat);

        float radius = underground ? UndergroundLanternRadius : DefaultLanternRadius;
        ColorRgba color = s_defaultLanternColor;
        float intensity = underground ? UndergroundLanternIntensity : DefaultLanternIntensity;
        bool flicker = false;
        bool hasEquippedLight = false;

        uint hotbarItemId = inventory.SelectedHotbarSlot < PlayerInventoryLayout.HotbarCount
            ? inventory.GetInventorySlot(inventory.SelectedHotbarSlot).ItemId
            : 0u;
        // The one rule the server judges a carried light by (ADR-231 D4).
        ItemLightSpec carried = CarriedLight.Of(
            inventory.Items.Rules.Items,
            hotbarItemId,
            inventory.GetInventorySlot(PlayerInventoryLayout.Accessory1Slot).ItemId,
            inventory.GetInventorySlot(PlayerInventoryLayout.Accessory2Slot).ItemId);
        if (carried.Radius > radius)
        {
            radius = carried.Radius;
            color = new ColorRgba(carried.R, carried.G, carried.B, 255);
            intensity = carried.Intensity;
            flicker = carried.Flicker;
            hasEquippedLight = true;
        }

        bool hasNightVision = false;
        float kept = 1f;
        IReadOnlyList<LocalStatusEffect> effects = combat.LocalStatusEffects;
        for (int i = 0; i < effects.Count; i++)
        {
            if (!combat.StatusEffectDefinitions.TryGet(effects[i].EffectId, out StatusEffectDefinition? statusDef))
            {
                continue;
            }

            if (string.Equals(statusDef.Key, SinkingLightEffectKey, StringComparison.Ordinal))
            {
                kept = KeptWhileSinking(effects[i], steady);
                flicker &= !steady;
            }

            hasNightVision |= string.Equals(statusDef.Key, NightVisionEffectKey, StringComparison.Ordinal) ||
                string.Equals(statusDef.Key, ShrineSightEffectKey, StringComparison.Ordinal);
        }

        if (hasNightVision)
        {
            if (radius < NightVisionMinRadius)
            {
                radius = NightVisionMinRadius;
                if (!hasEquippedLight)
                {
                    color = s_nightVisionLightColor;
                }
            }

            intensity = MathF.Max(intensity, NightVisionMinIntensity);
        }

        return new PlayerLightProfile(radius * kept, color, intensity * kept, flicker, hasNightVision);
    }

    // The share of the light that is left: down at the start, low in the middle, back at the end.
    private static float KeptWhileSinking(in LocalStatusEffect sinking, bool steady)
    {
        float ease = steady ? SteadySinkEaseSeconds : SinkEaseSeconds;
        float edge = MathF.Min(sinking.DurationSeconds - sinking.RemainingSeconds, sinking.RemainingSeconds);
        float sunk = Math.Clamp(edge / ease, 0f, 1f);
        float gutter = steady ? 0f : GutterShare * sunk * MathF.Sin(sinking.RemainingSeconds * GutterRate);
        return 1f - (sunk * (1f - SunkShare)) + gutter;
    }

    /// <summary>Reads <see cref="ItemArchetype.Light"/> for <paramref name="itemId"/> from <paramref name="inventory"/>.</summary>
    internal static bool TryGetItemLightSpec(
        IWorldInventoryView inventory,
        uint itemId,
        out float radius,
        out ColorRgba color,
        out float intensity,
        out bool flicker)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        if (itemId == 0 ||
            !inventory.Items.Rules.Items.TryGet(itemId, out ItemArchetype? def) ||
            !def.Light.EmitsLight)
        {
            radius = 0f;
            color = default;
            intensity = 0f;
            flicker = false;
            return false;
        }

        ItemLightSpec light = def.Light;
        radius = light.Radius;
        color = new ColorRgba(light.R, light.G, light.B, 255);
        intensity = light.Intensity;
        flicker = light.Flicker;
        return true;
    }
}
