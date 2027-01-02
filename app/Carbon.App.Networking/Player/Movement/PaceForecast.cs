// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Networking.Configuration;
using Carbon.App.Networking.Player.Inventory;
using Carbon.Progression.Characters;
using Carbon.Progression.Config;
using Carbon.Simulation.ECS.Systems;
using Carbon.Survival.Components;
using Carbon.Survival.Systems;

namespace Carbon.App.Networking.Player.Movement;

/// <summary>
/// What stats, needs, statuses, mount and hull make of the hero's next tick, and the mana that grows meanwhile.
/// </summary>
internal sealed class PaceForecast
{
    private readonly LocalPlayerState _local;
    private readonly StatusEffectState _statusEffects;
    private readonly StaminaSession _stamina;
    private readonly Riding _riding;
    private readonly FlightBody _body;
    private readonly InventoryBag _bag;
    private readonly GameConfigSession _gameData;

    /// <summary>Initializes the forecast.</summary>
    public PaceForecast(
        LocalPlayerState local,
        StatusEffectState statusEffects,
        StaminaSession stamina,
        Riding riding,
        FlightBody body,
        InventoryBag bag,
        GameConfigSession gameData)
    {
        _local = local ?? throw new ArgumentNullException(nameof(local));
        _statusEffects = statusEffects ?? throw new ArgumentNullException(nameof(statusEffects));
        _stamina = stamina ?? throw new ArgumentNullException(nameof(stamina));
        _riding = riding ?? throw new ArgumentNullException(nameof(riding));
        _body = body ?? throw new ArgumentNullException(nameof(body));
        _bag = bag ?? throw new ArgumentNullException(nameof(bag));
        _gameData = gameData ?? throw new ArgumentNullException(nameof(gameData));
    }

    /// <summary>Fills the meter anew, as on entering a world.</summary>
    public void RestartLocked(float stamina) => _stamina.Meter.Reset(stamina);

    /// <summary>Predicts a frame of the meter and of the mana, and gets the pace of the tick it leads to.</summary>
    public Pace StepLocked(float fdt, Vector2 moveDir, bool sprint)
    {
        // The server flies an onlooker by the same rule: no stamina, no load and nothing that holds (ADR-202 D11).
        if (_body.IsLookingOn)
        {
            float glide = HeroPace.Speed(flying: true, sprint, mountSpeed: 0f, statsScale: 1f, creative: true, needsScale: 1f, statusScale: 1f);
            return new Pace(false, moveDir.LengthSquared() > 0.001f, false, false, false, sprint, 0f, glide, 0f);
        }

        float statusScale = _statusEffects.MoveScale();
        bool held = statusScale <= 0f || _body.IsDown || _body.IsHeldByWar; // the server drops the input of each
        bool moving = !held && moveDir.LengthSquared() > 0.001f;
        float hullSpeed = _riding.HullSpeed();
        bool aboard = _riding.IsAboardLocked();
        float mountSpeed = _riding.MountSpeed();
        bool unsaddled = _statusEffects.IsUnsaddled;
        bool riding = mountSpeed > 0f && !unsaddled;
        bool sprinting = _stamina.PredictTick(fdt, sprint && moving && !aboard && !riding, moving);
        this.FromStats(out float statsScale, out float manaRegenPerSecond);

        bool creative = _local.Growth.IsCreative;
        float needsScale = NeedsSystem.SpeedScale(
            _gameData.Foods.Needs, (HungerState)_local.Needs.HungerState, (RestState)_local.Needs.RestState, _local.Needs.FoodPoisoned);
        float footSpeed = held
            ? 0f
            : HeroPace.Speed(_body.IsFlying, sprinting, mountSpeed: 0f, statsScale, creative, needsScale, statusScale);
        // A replay takes this up again when the saddle does.
        float rideSpeed = held || mountSpeed <= 0f
            ? 0f
            : HeroPace.Speed(flying: false, sprinting: false, mountSpeed, statsScale, creative, needsScale, statusScale);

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
