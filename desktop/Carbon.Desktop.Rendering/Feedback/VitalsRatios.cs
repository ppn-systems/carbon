// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World;

namespace Carbon.Desktop.Rendering.Feedback;

/// <summary>True ratios [0..1] of the five vitals meters (HP, MP, stamina, hunger, rest) for one frame.</summary>
internal readonly record struct VitalsRatios(float Hp, float Mp, float Stamina, float Food, float Rest, float HpMax = 1f)
{
    /// <summary>Reads the local player's true vitals ratios from <paramref name="world"/>.</summary>
    internal static VitalsRatios From(IWorldCombatView world) => new(
        Ratio(world.LocalPlayerHealth, world.LocalPlayerMaxHealth),
        Ratio(world.LocalPlayerMana, world.LocalPlayerMaxMana),
        Ratio(world.LocalPlayerStamina, world.LocalPlayerMaxStamina),
        Ratio(world.LocalPlayerFood, world.LocalPlayerMaxFood),
        Ratio(world.LocalPlayerRest, world.LocalPlayerMaxRest),
        MathF.Max(1f, world.LocalPlayerMaxHealth));

    /// <summary>Gets the health itself, in points.</summary>
    internal float HpPoints => this.Hp * this.HpMax;

    private static float Ratio(float value, float max) => Math.Clamp(value / MathF.Max(1f, max), 0f, 1f);
}
