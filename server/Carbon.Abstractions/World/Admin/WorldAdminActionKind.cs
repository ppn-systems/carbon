// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.World.Admin;

/// <summary>
/// Identifies a tick-queued administrative world action submitted by an authorized slash command (ADR-065).
/// </summary>
public enum WorldAdminActionKind : byte
{
    /// <summary>Reads the player's current world tile coordinates.</summary>
    QueryPosition = 0,

    /// <summary>Teleports a player to explicit tile coordinates.</summary>
    TeleportToCoords = 1,

    /// <summary>Teleports a player to another online player in the same world.</summary>
    TeleportToPlayer = 2,

    /// <summary>Teleports a player to the world sanctuary spawn.</summary>
    TeleportToSpawn = 3,

    /// <summary>Grants items to a player's inventory.</summary>
    GiveItem = 4,

    /// <summary>Clears non-equipment bag slots of a player.</summary>
    ClearInventory = 5,

    /// <summary>Credits or debits gold on a player wallet.</summary>
    ModifyGold = 6,

    /// <summary>Credits or debits diamonds on a player wallet.</summary>
    ModifyDiamond = 7,

    /// <summary>Restores durability of all player inventory and equipment slots.</summary>
    RepairAll = 8,

    /// <summary>Appends an enchantment line to the player's currently held item.</summary>
    EnchantHeldItem = 9,

    /// <summary>Spawns one or more creatures around the player or world origin.</summary>
    SummonCreature = 10,

    /// <summary>Eliminates a target player or clears active monsters.</summary>
    KillTarget = 11,

    /// <summary>Restores full health, mana, stamina, and breath (or revives if dead).</summary>
    HealPlayer = 12,

    /// <summary>Restores full hunger and rest meters.</summary>
    FeedPlayer = 13,

    /// <summary>Applies a timed status effect to a player.</summary>
    ApplyStatusEffect = 14,

    /// <summary>Clears all active status effects from a player.</summary>
    ClearStatusEffects = 15,

    /// <summary>Grants character experience points.</summary>
    AddExperience = 16,

    /// <summary>Explicitly sets a character's level and refreshes derived stats.</summary>
    SetLevel = 17,

    /// <summary>Toggles or explicitly sets invulnerable god mode.</summary>
    ToggleGodMode = 18,

    /// <summary>Sets the world day-time hour.</summary>
    SetTime = 19,

    /// <summary>Advances or rewinds the world clock offset by ticks.</summary>
    AddTime = 20,

    /// <summary>Freezes or resumes day-night clock progression.</summary>
    FreezeTime = 21,

    /// <summary>Reads the current authoritative hour and freeze state.</summary>
    QueryTime = 22,

    /// <summary>Sets the active atmospheric weather preset.</summary>
    SetWeather = 23,

    /// <summary>Searches for the nearest matching point of interest or biome.</summary>
    LocatePoi = 24,

    /// <summary>Resolves a Minecraft-style target selector against players in this world.</summary>
    ResolvePlayerSelector = 25,

    /// <summary>Reads the current authoritative day number and moon phase (ADR-068).</summary>
    QueryMoon = 26,

    /// <summary>Sets or clears the administrative moon phase override (ADR-068).</summary>
    SetMoon = 27,

    /// <summary>Triggers or clears a special nocturnal world event (ADR-068).</summary>
    SetNightEvent = 28,

    /// <summary>Switches a player between Survival and Creative game modes (ADR-078).</summary>
    SetGameMode = 29,

    /// <summary>Takes god mode and creative mode away from a player whose role no longer allows them (ADR-137).</summary>
    RevokePrivileges = 30,
}
