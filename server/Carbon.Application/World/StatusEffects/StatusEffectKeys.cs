// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.StatusEffects;

/// <summary>Effect keys the server rules refer to by name (ADR-029).</summary>
internal static class StatusEffectKeys
{
    /// <summary>The poison effect that food poisoning folds into (ADR-029 D6).</summary>
    public const string Poisoned = "poisoned";

    /// <summary>Fire burn damage-over-time effect.</summary>
    public const string Burning = "burning";

    /// <summary>Frostbite damage/chill effect.</summary>
    public const string Frostbite = "frostbite";

    /// <summary>Movement speed reduction effect.</summary>
    public const string Slowed = "slowed";

    /// <summary>Darkness/sight reduction effect.</summary>
    public const string Blindness = "blindness";

    /// <summary>Physical bleed damage-over-time effect.</summary>
    public const string Bleeding = "bleeding";

    /// <summary>Attack power reduction effect.</summary>
    public const string Weakness = "weakness";

    /// <summary>The buff of the protection after standing up (ADR-124).</summary>
    public const string Protected = "protected";

    /// <summary>Subterranean ward buff halving debuff durations.</summary>
    public const string DungeonWard = "dungeon_ward";
}
