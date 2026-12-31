// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Configuration.Catalog;
using Carbon.Contracts.Entities.Vitals;
using Carbon.Contracts.Entities.Vitals.S2C;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Player.Inventory;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using Carbon.Maps.Hydrology;
using Carbon.Survival.Components;
using Carbon.Survival.Stamina;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Player.Movement;

/// <summary>The local player's stamina (ADR-033): the predicted meter, what it pays for and what it refuses.</summary>
internal sealed class StaminaSession : SessionFeature
{
    private readonly ReplicatedWorld _world;
    private readonly LocalPlayerState _local;
    private readonly SyncedItemCatalog _items;
    private readonly InventoryBag _bag;
    private readonly StatusEffectState _statusEffects;
    private readonly SessionFeedback _feedback;
    private readonly SwimSession _swim;

    /// <summary>Initializes a fresh meter.</summary>
    /// <param name="world">The replicated world.</param>
    /// <param name="local">The local player's stats.</param>
    /// <param name="items">The synced items.</param>
    /// <param name="bag">The bag, for the held item.</param>
    /// <param name="statusEffects">The effects on the player.</param>
    /// <param name="feedback">Where a refusal is told.</param>
    /// <param name="swim">Whether the hero swims.</param>
    public StaminaSession(
        ReplicatedWorld world,
        LocalPlayerState local,
        SyncedItemCatalog items,
        InventoryBag bag,
        StatusEffectState statusEffects,
        SessionFeedback feedback,
        SwimSession swim)
    {
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _local = local ?? throw new ArgumentNullException(nameof(local));
        _items = items ?? throw new ArgumentNullException(nameof(items));
        _bag = bag ?? throw new ArgumentNullException(nameof(bag));
        _statusEffects = statusEffects ?? throw new ArgumentNullException(nameof(statusEffects));
        _feedback = feedback ?? throw new ArgumentNullException(nameof(feedback));
        _swim = swim ?? throw new ArgumentNullException(nameof(swim));
    }

    /// <summary>Gets the predicted stamina meter.</summary>
    public StaminaPredictor Meter { get; } = new();

    /// <inheritdoc/>
    public override void OnConfigApplied(ConfigCatalog catalog) => _ = this.Meter.Config.Apply(catalog);

    /// <summary>Predicts one frame and returns whether the player sprints (see <see cref="StaminaPredictor.Tick"/>).</summary>
    public bool PredictTick(float deltaSeconds, bool wantsSprint, bool isMoving)
    {
        if (_local.Growth.IsCreative)
        {
            this.Meter.SyncCurrent(_local.Vitals.MaxStamina);
            return wantsSprint;
        }

        StaminaRegenContext context = new(
            isMoving,
            _local.Needs.RestMode != RestMode.None,
            (RestState)_local.Needs.RestState,
            (HungerState)_local.Needs.HungerState,
            _statusEffects.StaminaRegenMultiplier()
                * EnchantProfile.Sum(_items.Rules, _bag.Container, _bag.SelectedSlot).StaminaRegenScale);
        bool isSwimming = _swim.Water.SwimState >= SwimState.Swimming;
        return this.Meter.Tick(deltaSeconds, wantsSprint, in context, _local.Vitals.MaxStamina, isSwimming);
    }

    /// <summary>Predicts paying <paramref name="cost"/>; flashes and tells the player when it would be refused.</summary>
    public bool TryPredictSpend(float cost)
    {
        if (_local.Growth.IsCreative)
        {
            return true;
        }

        bool paid = this.Meter.TrySpend(cost, out string refusalKey);
        if (!paid)
        {
            this.FlashRefusal(refusalKey);
        }

        return paid;
    }

    /// <summary>
    /// Refuses a swing with <paramref name="held"/> while the player is exhausted (the server would refuse it too),
    /// flashing the bar. Free swings (staff casts) are never refused. Returns whether it refused.
    /// </summary>
    public bool RefuseSwingWhileExhausted(ItemArchetype? held)
    {
        if (_local.Growth.IsCreative)
        {
            return false;
        }

        if (!this.Meter.RefusesSwing(held))
        {
            return false;
        }

        this.FlashRefusal("stamina.too_tired");
        return true;
    }

    /// <summary>Takes the server's word on exhaustion and refusals.</summary>
    public void OnStaminaChangedEvent(StaminaChangedEvent pkt)
    {
        lock (_world.Gate)
        {
            this.Meter.OnStatusSync(pkt.Exhausted, pkt.RefusalCount);
        }
    }

    /// <inheritdoc/>
    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions) =>
        subscriptions.Add(tcp.On<StaminaChangedEvent>(this.OnStaminaChangedEvent));

    private void FlashRefusal(string messageKey)
    {
        lock (_world.Gate)
        {
            this.Meter.StartFlash();
            _feedback.Notices.Add(HudNotice.Warning(GameText.Get(messageKey)));
        }
    }
}
