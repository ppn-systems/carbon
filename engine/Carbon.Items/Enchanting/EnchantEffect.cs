// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Items.Enchanting;

/// <summary>
/// The game hook an enchant feeds (ADR-052). Values in <c>enchantments.json</c> are in the unit named here; every hook
/// reads the summed value of the lines on the item, or of everything the player wields and wears
/// (<see cref="EnchantProfile"/>). Hooks live in existing systems only: nothing here adds a new mechanic.
/// </summary>
public enum EnchantEffect : byte
{
    /// <summary>Not an effect.</summary>
    None = 0,

    /// <summary>+% weapon damage (<c>ToolUsagePolicy.EvaluateCombatStrike</c>).</summary>
    WeaponDamagePercent,

    /// <summary>+attack speed, in percent points (gear stat sum).</summary>
    AttackSpeedPercent,

    /// <summary>+crit chance, in percent points (gear stat sum).</summary>
    CritChancePercent,

    /// <summary>% chance a weapon hit applies the existing <c>bleeding</c> status.</summary>
    BleedChancePercent,

    /// <summary>% of weapon damage dealt healed back.</summary>
    LifestealPercent,

    /// <summary>Mana restored per weapon hit.</summary>
    ManaOnHit,

    /// <summary>+% weapon damage against the <c>beast</c> monster family.</summary>
    BeastBanePercent,

    /// <summary>+% weapon damage against the <c>undead</c> monster family.</summary>
    UndeadBanePercent,

    /// <summary>+% weapon damage against the <c>elemental</c> monster family.</summary>
    ElementalBanePercent,

    /// <summary>+% weapon damage against targets below 25% health.</summary>
    ExecuteDamagePercent,

    /// <summary>+% projectile speed (and so reach) of bows and staffs.</summary>
    ProjectileSpeedPercent,

    /// <summary>+% of this piece's own armor defense.</summary>
    ArmorPercent,

    /// <summary>+max health per point of the item's required level (plus 4).</summary>
    HealthPerItemLevel,

    /// <summary>+max mana per point of the item's required level (plus 4).</summary>
    ManaPerItemLevel,

    /// <summary>% of melee damage taken reflected to the attacking monster.</summary>
    ThornsPercent,

    /// <summary>+% move speed.</summary>
    MoveSpeedPercent,

    /// <summary>−% duration of <c>poisoned</c> applied to the wearer.</summary>
    PoisonWardPercent,

    /// <summary>−% duration of <c>burning</c> applied to the wearer.</summary>
    BurnWardPercent,

    /// <summary>−% duration of <c>frostbite</c> and <c>slowed</c> applied to the wearer.</summary>
    FrostWardPercent,

    /// <summary>+% stamina regeneration.</summary>
    StaminaRegenPercent,

    /// <summary>+% harvest damage on every prop.</summary>
    HarvestDamagePercent,

    /// <summary>+% harvest damage on wood and flora.</summary>
    FloraHarvestPercent,

    /// <summary>+% harvest damage on stone, ore and crystal.</summary>
    MineralHarvestPercent,

    /// <summary>% chance a destroyed prop drops one more of its item.</summary>
    BonusYieldChancePercent,

    /// <summary>−% stamina cost of tool swings.</summary>
    ToolStaminaPercent,

    /// <summary>% chance a destroyed prop also drops Arcane Dust.</summary>
    RareFindChancePercent,

    /// <summary>−% durability lost by this item.</summary>
    DurabilityLossPercent,

    /// <summary>Durability this item restores to itself per minute while equipped or held.</summary>
    SelfRepairPerMinute,

    /// <summary>−% stamina cost of swings.</summary>
    StaminaCostPercent,
}
