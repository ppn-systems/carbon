// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Combat.Statuses;
using Carbon.Combat.Statuses.Config;
using Carbon.Configuration.Catalog;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.StatusEffects;
using Carbon.Items.Catalog;

namespace Carbon.Desktop.Networking.Player;

/// <summary>
/// The local player's status effects as the server last sent them (ADR-029 D9), the synced definitions, and what they
/// do to predicted movement and stamina.
/// </summary>
internal sealed class StatusEffectState
{
    private volatile LocalStatusEffect[] _effects = [];
    private volatile StatusEffectCatalog _definitions = StatusEffectCatalog.Empty;

    /// <summary>Gets or sets the effects on the player.</summary>
    public LocalStatusEffect[] Effects
    {
        get => _effects;
        set => _effects = value;
    }

    /// <summary>Gets or sets the effect definitions.</summary>
    public StatusEffectCatalog Definitions
    {
        get => _definitions;
        set => _definitions = value;
    }

    /// <summary>Gets whether the rider is thrown off now.</summary>
    public bool IsUnsaddled => this.HasUnsaddled(_effects);

    /// <summary>Takes the definitions of a new catalog.</summary>
    public void ApplyConfig(ConfigCatalog catalog)
    {
        if (SyncedStatusEffectCatalog.TryParse(catalog, out StatusEffectCatalog statusEffects))
        {
            _definitions = statusEffects;
        }
    }

    /// <summary>Counts the timed effects down; the server sends them only when they change (ADR-029 D9).</summary>
    public void Tick(float fdt)
    {
        LocalStatusEffect[] effects = _effects;
        for (int i = 0; i < effects.Length; i++)
        {
            if (effects[i].IsTimed && effects[i].RemainingSeconds > 0f)
            {
                effects[i] = effects[i] with { RemainingSeconds = MathF.Max(0f, effects[i].RemainingSeconds - fdt) };
            }
        }
    }

    /// <summary>Gets the factor the effects put on movement speed; 0 while stunned or rooted.</summary>
    public float MoveScale() => this.Fold().MoveSpeed;

    /// <summary>Gets the factor the effects put on stamina recovery.</summary>
    public float StaminaRegenMultiplier() => this.Fold().StaminaRegen;

    /// <summary>Gets the crowd control of the effects together.</summary>
    public CrowdControlMask ControlMask()
    {
        LocalStatusEffect[] effects = _effects;
        StatusEffectCatalog definitions = _definitions;
        CrowdControlMask mask = CrowdControlMask.None;
        for (int i = 0; i < effects.Length; i++)
        {
            if (definitions.TryGet(effects[i].EffectId, out StatusEffectDefinition def))
            {
                mask |= def.ControlMaskAt(effects[i].Level);
            }
        }

        return mask;
    }

    /// <summary>Gets whether <paramref name="effects"/> throw the rider.</summary>
    public bool HasUnsaddled(LocalStatusEffect[] effects)
    {
        StatusEffectCatalog definitions = _definitions;
        for (int i = 0; i < effects.Length; i++)
        {
            if (definitions.TryGet(effects[i].EffectId, out StatusEffectDefinition def) &&
                string.Equals(def.Key, MountRules.UnsaddledEffectKey, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    // The server's rules over the definitions at the levels it sent.
    private StatusFold Fold()
    {
        LocalStatusEffect[] effects = _effects;
        StatusEffectCatalog definitions = _definitions;
        StatusFold fold = StatusFold.Empty;
        for (int i = 0; i < effects.Length; i++)
        {
            if (definitions.TryGet(effects[i].EffectId, out StatusEffectDefinition def))
            {
                fold.Add(def.ControlMaskAt(effects[i].Level), def.ModifiersAt(effects[i].Level));
            }
        }

        return fold;
    }
}
