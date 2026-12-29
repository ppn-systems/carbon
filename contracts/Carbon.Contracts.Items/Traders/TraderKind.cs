// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Items.Traders;

/// <summary>NPC shop profile determining inventory, pricing focus, and repair capability.</summary>
public enum TraderKind : byte
{
    /// <summary>Unspecified trader kind.</summary>
    None = 0,

    /// <summary>Village market merchant.</summary>
    Merchant = 1,

    /// <summary>General goods trader.</summary>
    General = 2,

    /// <summary>Blacksmith (weapons, armor, tools, and forge repair).</summary>
    Blacksmith = 3,

    /// <summary>Ore broker (ores, stones, crystals, and mining tools).</summary>
    OreBroker = 4,

    /// <summary>Food provisioner (crops, rations, and cooked provisions).</summary>
    Provisioner = 5,

    /// <summary>Arcane scroll merchant (class skill scrolls and enhancement wards).</summary>
    ScrollMerchant = 6,

    /// <summary>The keeper of a wayfarer inn (food and torches; buys nothing).</summary>
    Innkeeper = 7,

    /// <summary>The old angler at a lighthouse, who buys fish and sells bait (ADR-210 D5).</summary>
    Angler = 8,
}
