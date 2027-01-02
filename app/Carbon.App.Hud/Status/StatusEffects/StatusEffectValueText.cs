// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.Localization.Text;
using Carbon.Combat.Statuses.Config;

namespace Carbon.App.Hud.Status.StatusEffects;

/// <summary>
/// The words of what a status effect does in numbers (<c>status_effects.magnitude.*</c>), said once for the strip's
/// details and the codex.
/// </summary>
internal static class StatusEffectValueText
{
    public const string StunKey = "status_effects.magnitude.stun";
    public const string RootKey = "status_effects.magnitude.root";
    public const string SpeedKey = "status_effects.magnitude.speed";
    public const string DamageDealtKey = "status_effects.magnitude.damage_dealt";
    public const string ViewKey = "status_effects.magnitude.view";
    public const string HealthRegenKey = "status_effects.magnitude.health_regen";
    public const string StaminaRegenKey = "status_effects.magnitude.stamina_regen";

    public static string Multiplier(CachedText cache, string key, float value) => cache.Format(key, new TextArg("value", value, 2));

    /// <summary>The damage of one pulse: <paramref name="magnitude"/> is a fraction of max health or an amount.</summary>
    public static string Damage(CachedText cache, CachedText interval, StatusEffectDefinition def, float magnitude)
    {
        ArgumentNullException.ThrowIfNull(def);
        if (def.IsPercentMaxHealth)
        {
            float pct = magnitude * 100f;
            int decimals = MathF.Abs(pct - MathF.Round(pct)) < 0.005f ? 0
                : MathF.Abs((pct * 10f) - MathF.Round(pct * 10f)) < 0.005f ? 1 : 2;
            return cache.Format(
                "status_effects.magnitude.damage_percent",
                new TextArg("percent", pct, decimals),
                new TextArg("interval", DurationTextFormatter.Format(interval, def.TickIntervalSeconds)));
        }

        return cache.Format(
            "status_effects.magnitude.damage",
            new TextArg("amount", magnitude, MathF.Round(magnitude) == magnitude ? 0 : 2),
            new TextArg("interval", DurationTextFormatter.Format(interval, def.TickIntervalSeconds)));
    }
}
