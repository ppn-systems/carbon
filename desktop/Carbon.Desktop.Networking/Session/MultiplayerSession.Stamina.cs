// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Networking.Player;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using Carbon.Maps.Hydrology;
using Carbon.Survival.Components;
using Carbon.Survival.Stamina;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Contracts.Entities.S2C;

namespace Carbon.Desktop.Networking.Session;

/// <summary>
/// Client stamina (ADR-033): the session's side of <see cref="StaminaPredictor"/>. It feeds the prediction the local
/// player's rest and hunger, takes the world lock where the HUD reads, and turns refusals into HUD messages.
/// </summary>
public sealed partial class MultiplayerSession
{
    private readonly StaminaPredictor _stamina = new();

    /// <inheritdoc/>
    public bool LocalPlayerStaminaExhausted => _stamina.IsExhausted;

    /// <inheritdoc/>
    public float LocalPlayerStaminaFlash => _stamina.Flash;

    /// <summary>Starts a fresh meter (world entry, logout).</summary>
    private void ResetStaminaPrediction(float current) => _stamina.Reset(current);

    /// <summary>Predicts one frame and returns whether the player sprints (see <see cref="StaminaPredictor.Tick"/>).</summary>
    private bool PredictStaminaTick(float deltaSeconds, bool wantsSprint, bool isMoving)
    {
        if ((_local.Traits & Carbon.Contracts.Common.CharacterTraits.CreativeMode) != 0)
        {
            _stamina.SyncCurrent(_local.MaxStamina);
            return wantsSprint;
        }

        StaminaRegenContext context = new(
            isMoving,
            _local.RestMode != RestMode.None,
            (RestState)_local.RestState,
            (HungerState)_local.HungerState,
            _statusEffects.StaminaRegenMultiplier()
                * EnchantProfile.Sum(_gameData.Items.Rules, _inventory.Container, _inventory.SelectedSlot, ushort.MaxValue).StaminaRegenScale);
        bool isSwimming = this.LocalWater.SwimState >= SwimState.Swimming;
        return _stamina.Tick(deltaSeconds, wantsSprint, in context, _local.MaxStamina, isSwimming);
    }

    /// <summary>Predicts paying <paramref name="cost"/>; flashes and tells the player when it would be refused.</summary>
    private bool TryPredictStaminaSpend(float cost)
    {
        if ((_local.Traits & Carbon.Contracts.Common.CharacterTraits.CreativeMode) != 0)
        {
            return true;
        }

        bool paid = _stamina.TrySpend(cost, out string refusalKey);
        if (!paid)
        {
            this.FlashStaminaRefusal(refusalKey);
        }

        return paid;
    }

    /// <summary>
    /// Refuses a swing with <paramref name="held"/> while the player is exhausted (the server would refuse it too),
    /// flashing the bar. Free swings (staff casts) are never refused. Returns whether it refused.
    /// </summary>
    private bool RefuseSwingWhileExhausted(ItemArchetype? held)
    {
        if ((_local.Traits & Carbon.Contracts.Common.CharacterTraits.CreativeMode) != 0)
        {
            return false;
        }

        if (!_stamina.RefusesSwing(held))
        {
            return false;
        }

        this.FlashStaminaRefusal("stamina.too_tired");
        return true;
    }

    private void FlashStaminaRefusal(string messageKey)
    {
        lock (_world.Gate)
        {
            _stamina.StartFlash();
            _feedback.Notices.Add(HudNotice.Warning(GameText.Get(messageKey)));
        }
    }

    private void OnStaminaStatusSync(StaminaStatusSync pkt)
    {
        lock (_world.Gate)
        {
            _stamina.OnStatusSync(pkt.Exhausted, pkt.RefusalCount);
        }
    }
}
