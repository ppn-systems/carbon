// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Combat.Statuses.Config;
using Carbon.Desktop.Abstractions.StatusEffects;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Rendering.Atmospherics;

/// <summary>
/// Resolves the local player's <see cref="PlayerLightProfile"/> from equipped/held item light specs
/// (<see cref="ItemArchetype.Light"/>) and active status effects (<c>night_vision</c>) using narrow ISP views.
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

    private static readonly ColorRgba s_defaultLanternColor = new(255, 206, 150);
    private static readonly ColorRgba s_nightVisionLightColor = new(210, 232, 255);

    /// <summary>
    /// Resolves the local player's zero-allocation <see cref="PlayerLightProfile"/> from the active hotbar item,
    /// accessory slots (<see cref="PlayerInventoryLayout.Accessory1Slot"/> and
    /// <see cref="PlayerInventoryLayout.Accessory2Slot"/>), and active <c>night_vision</c> status effect.
    /// </summary>
    public static PlayerLightProfile Resolve(IWorldInventoryView inventory, IWorldCombatView combat, bool underground = false)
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
        TrySelectStrongerLight(inventory, hotbarItemId, ref radius, ref color, ref intensity, ref flicker, ref hasEquippedLight);
        TrySelectStrongerLight(inventory, inventory.GetInventorySlot(PlayerInventoryLayout.Accessory1Slot).ItemId, ref radius, ref color, ref intensity, ref flicker, ref hasEquippedLight);
        TrySelectStrongerLight(inventory, inventory.GetInventorySlot(PlayerInventoryLayout.Accessory2Slot).ItemId, ref radius, ref color, ref intensity, ref flicker, ref hasEquippedLight);

        bool hasNightVision = false;
        IReadOnlyList<LocalStatusEffect> effects = combat.LocalStatusEffects;
        for (int i = 0; i < effects.Count; i++)
        {
            if (combat.StatusEffectDefinitions.TryGet(effects[i].EffectId, out StatusEffectDefinition? statusDef) &&
                (string.Equals(statusDef.Key, NightVisionEffectKey, StringComparison.Ordinal) ||
                 string.Equals(statusDef.Key, ShrineSightEffectKey, StringComparison.Ordinal)))
            {
                hasNightVision = true;
                break;
            }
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

        return new PlayerLightProfile(radius, color, intensity, flicker, hasNightVision);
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

    private static void TrySelectStrongerLight(
        IWorldInventoryView inventory,
        uint itemId,
        ref float bestRadius,
        ref ColorRgba bestColor,
        ref float bestIntensity,
        ref bool bestFlicker,
        ref bool hasEquippedLight)
    {
        if (!TryGetItemLightSpec(inventory, itemId, out float radius, out ColorRgba color, out float intensity, out bool flicker))
        {
            return;
        }

        if (radius > bestRadius)
        {
            bestRadius = radius;
            bestColor = color;
            bestIntensity = intensity;
            bestFlicker = flicker;
            hasEquippedLight = true;
        }
    }
}
