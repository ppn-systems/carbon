// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Items.Sets;

/// <summary>The summed bonuses of the set thresholds a player has reached, one total per <see cref="ItemSetStat"/>, in percent.</summary>
public struct ItemSetBonus
{
    /// <summary>Gets the <see cref="ItemSetStat.StaminaRegenPercent"/> total.</summary>
    public float StaminaRegenPercent { readonly get; private set; }

    /// <summary>Gets the <see cref="ItemSetStat.MoveSpeedPercent"/> total.</summary>
    public float MoveSpeedPercent { readonly get; private set; }

    /// <summary>Gets the <see cref="ItemSetStat.ArmorPercent"/> total.</summary>
    public float ArmorPercent { readonly get; private set; }

    /// <summary>Gets the <see cref="ItemSetStat.MaxHealthPercent"/> total.</summary>
    public float MaxHealthPercent { readonly get; private set; }

    /// <summary>Gets the <see cref="ItemSetStat.MaxManaPercent"/> total.</summary>
    public float MaxManaPercent { readonly get; private set; }

    /// <summary>Gets the <see cref="ItemSetStat.CritChancePercent"/> total.</summary>
    public float CritChancePercent { readonly get; private set; }

    /// <summary>Gets the <see cref="ItemSetStat.ThornsPercent"/> total.</summary>
    public float ThornsPercent { readonly get; private set; }

    /// <summary>Gets the <see cref="ItemSetStat.DamagePercent"/> total.</summary>
    public float DamagePercent { readonly get; private set; }

    /// <summary>Gets the <see cref="ItemSetStat.AttackSpeedPercent"/> total.</summary>
    public float AttackSpeedPercent { readonly get; private set; }

    /// <summary>Adds <paramref name="value"/> to <paramref name="stat"/>.</summary>
    /// <param name="stat">Stat.</param>
    /// <param name="value">Percent.</param>
    public void Add(ItemSetStat stat, float value)
    {
        switch (stat)
        {
            case ItemSetStat.StaminaRegenPercent:
                this.StaminaRegenPercent += value;
                break;
            case ItemSetStat.MoveSpeedPercent:
                this.MoveSpeedPercent += value;
                break;
            case ItemSetStat.ArmorPercent:
                this.ArmorPercent += value;
                break;
            case ItemSetStat.MaxHealthPercent:
                this.MaxHealthPercent += value;
                break;
            case ItemSetStat.MaxManaPercent:
                this.MaxManaPercent += value;
                break;
            case ItemSetStat.CritChancePercent:
                this.CritChancePercent += value;
                break;
            case ItemSetStat.ThornsPercent:
                this.ThornsPercent += value;
                break;
            case ItemSetStat.DamagePercent:
                this.DamagePercent += value;
                break;
            case ItemSetStat.AttackSpeedPercent:
                this.AttackSpeedPercent += value;
                break;
            case ItemSetStat.None:
            default:
                break;
        }
    }
}
