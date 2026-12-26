// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Networking.Configuration;
using Carbon.Progression.Characters;
using Carbon.Simulation.ECS.Systems;
using Carbon.Survival.Components;
using Carbon.Survival.Systems;

namespace Carbon.Desktop.Networking.Player;

/// <summary>
/// What stats, needs, statuses, mount and hull make of the hero's next tick, and the mana that grows meanwhile.
/// </summary>
internal sealed class PaceForecast
{
    private readonly LocalPlayerState _local;
    private readonly StatusEffectState _statusEffects;
    private readonly LocomotionSession _locomotion;
    private readonly InventoryBag _bag;
    private readonly GameConfigSession _gameData;

    /// <summary>Initializes the forecast.</summary>
    public PaceForecast(
        LocalPlayerState local,
        StatusEffectState statusEffects,
        LocomotionSession locomotion,
        InventoryBag bag,
        GameConfigSession gameData)
    {
        _local = local ?? throw new ArgumentNullException(nameof(local));
        _statusEffects = statusEffects ?? throw new ArgumentNullException(nameof(statusEffects));
        _locomotion = locomotion ?? throw new ArgumentNullException(nameof(locomotion));
        _bag = bag ?? throw new ArgumentNullException(nameof(bag));
        _gameData = gameData ?? throw new ArgumentNullException(nameof(gameData));
    }

    /// <summary>Fills the meter anew, as on entering a world.</summary>
    public void RestartLocked(float stamina) => _locomotion.Stamina.Reset(stamina);

    /// <summary>Predicts a frame of the meter and of the mana, and gets the pace of the tick it leads to.</summary>
    public Pace StepLocked(float fdt, Vector2 moveDir, bool sprint)
    {
        float statusScale = _statusEffects.MoveScale();
        bool held = statusScale <= 0f;
        bool moving = !held && moveDir.LengthSquared() > 0.001f;
        float hullSpeed = _locomotion.HullSpeed();
        bool aboard = _locomotion.IsAboardLocked();
        float mountSpeed = _locomotion.MountSpeed();
        bool unsaddled = _statusEffects.IsUnsaddled;
        bool riding = mountSpeed > 0f && !unsaddled;
        bool sprinting = _locomotion.PredictStaminaTick(fdt, sprint && moving && !aboard && !riding, moving);
        this.FromStats(out float statsScale, out float manaRegenPerSecond);

        // As the server: hunger, tiredness and food poisoning slow everyone but a creative player.
        float needsScale = _local.Growth.IsCreative
            ? 1f
            : NeedsSystem.SpeedScale(_gameData.Foods.Needs, (HungerState)_local.Needs.HungerState, (RestState)_local.Needs.RestState, _local.Needs.FoodPoisoned);
        float footSpeed = held
            ? 0f
            : HeroPace.Speed(_local.Growth.IsCreativeFlying, sprinting, mountSpeed: 0f, statsScale, needsScale, statusScale);
        // A replay takes this up again when the saddle does.
        float rideSpeed = held || mountSpeed <= 0f
            ? 0f
            : HeroPace.Speed(flying: false, sprinting: false, mountSpeed, statsScale, needsScale, statusScale);

        _local.Vitals.RegenerateMana(fdt, manaRegenPerSecond);
        return new Pace(held, moving, aboard, unsaddled, riding, sprinting, hullSpeed, footSpeed, rideSpeed);
    }

    /// <summary>Predicts the speed and mana regeneration the server derives from stats, gear and race.</summary>
    public void FromStats(out float moveSpeedMultiplier, out float manaRegenPerSecond)
    {
        if (_gameData.Progression.Current is { } progression)
        {
            StatBlock? raceModifiers = _gameData.Races.Current?.GetStatModifiers(_local.Growth.Look);
            DerivedCharacterStats stats = CharacterStatCalculator.Compute(
                _gameData.Items.Rules,
                progression,
                _bag.Container,
                _bag.SelectedSlot,
                _local.Growth.Progression,
                raceModifiers);
            moveSpeedMultiplier = stats.MoveSpeedMultiplier;
            manaRegenPerSecond = stats.ManaRegenPerSecond;
            return;
        }

        moveSpeedMultiplier = 1f;
        manaRegenPerSecond = 0f; // no progression synced yet: the server's next word sets the bar
    }
}
