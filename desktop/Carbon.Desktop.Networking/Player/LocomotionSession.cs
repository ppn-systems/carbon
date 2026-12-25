// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Combat.Statuses;
using Carbon.Configuration.Catalog;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.S2C;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Networking.Session;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using Carbon.Maps.Hydrology;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.ECS.Systems;
using Carbon.Survival.Components;
using Carbon.Survival.Stamina;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Player;

/// <summary>
/// How the local player moves: stamina (ADR-033), swimming and diving (ADR-032), creative flight, mounts (ADR-105 D6)
/// and boats (ADR-094 D5). The predicted player collides and speeds up like the server's, from what the client knows too.
/// </summary>
internal sealed class LocomotionSession : SessionFeature
{
    private readonly ReplicatedWorld _world;
    private readonly LocalAvatar _avatar;
    private readonly LocalPlayerState _local;
    private readonly SyncedItemCatalog _items;
    private readonly InventorySession _inventory;
    private readonly StatusEffectState _statusEffects;
    private readonly SessionFeedback _feedback;
    private readonly Func<bool> _isDead;
    private readonly Func<bool> _isDuelling;
    private readonly SyncedWaterRules _waterRules = new();

    /// <summary>Initializes a fresh meter and dry oxygen.</summary>
    /// <param name="world">The replicated world.</param>
    /// <param name="avatar">The local avatar.</param>
    /// <param name="local">The local player's stats.</param>
    /// <param name="items">The synced items.</param>
    /// <param name="inventory">The bag, for the held item.</param>
    /// <param name="statusEffects">The effects on the player.</param>
    /// <param name="feedback">Where a refusal is told.</param>
    /// <param name="isDead">Whether the player is dead.</param>
    /// <param name="isDuelling">Whether a duel forbids riding.</param>
    public LocomotionSession(
        ReplicatedWorld world,
        LocalAvatar avatar,
        LocalPlayerState local,
        SyncedItemCatalog items,
        InventorySession inventory,
        StatusEffectState statusEffects,
        SessionFeedback feedback,
        Func<bool> isDead,
        Func<bool> isDuelling)
    {
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _avatar = avatar ?? throw new ArgumentNullException(nameof(avatar));
        _local = local ?? throw new ArgumentNullException(nameof(local));
        _items = items ?? throw new ArgumentNullException(nameof(items));
        _inventory = inventory ?? throw new ArgumentNullException(nameof(inventory));
        _statusEffects = statusEffects ?? throw new ArgumentNullException(nameof(statusEffects));
        _feedback = feedback ?? throw new ArgumentNullException(nameof(feedback));
        _isDead = isDead ?? throw new ArgumentNullException(nameof(isDead));
        _isDuelling = isDuelling ?? throw new ArgumentNullException(nameof(isDuelling));
    }

    /// <summary>Gets the predicted stamina meter.</summary>
    public StaminaPredictor Stamina { get; } = new();

    /// <summary>Gets the server's oxygen and the water view.</summary>
    public WaterSession Oxygen { get; } = new();

    /// <summary>Gets the water rules of the synced catalog.</summary>
    public WaterRules WaterRules => _waterRules.Current;

    /// <inheritdoc/>
    public override void OnConfigApplied(ConfigCatalog catalog)
    {
        _ = this.Stamina.Config.Apply(catalog);
        if (_waterRules.Apply(catalog) && _world.ChunkWorld is not null)
        {
            _world.ChunkWorld.WaterRules = _waterRules.Current;
        }
    }

    /// <summary>Predicts one frame and returns whether the player sprints (see <see cref="StaminaPredictor.Tick"/>).</summary>
    public bool PredictStaminaTick(float deltaSeconds, bool wantsSprint, bool isMoving)
    {
        if ((_local.Traits & Carbon.Contracts.Common.CharacterTraits.CreativeMode) != 0)
        {
            this.Stamina.SyncCurrent(_local.MaxStamina);
            return wantsSprint;
        }

        StaminaRegenContext context = new(
            isMoving,
            _local.RestMode != RestMode.None,
            (RestState)_local.RestState,
            (HungerState)_local.HungerState,
            _statusEffects.StaminaRegenMultiplier()
                * EnchantProfile.Sum(_items.Rules, _inventory.Container, _inventory.SelectedSlot).StaminaRegenScale);
        bool isSwimming = this.Water.SwimState >= SwimState.Swimming;
        return this.Stamina.Tick(deltaSeconds, wantsSprint, in context, _local.MaxStamina, isSwimming);
    }

    /// <summary>Predicts paying <paramref name="cost"/>; flashes and tells the player when it would be refused.</summary>
    public bool TryPredictStaminaSpend(float cost)
    {
        if ((_local.Traits & Carbon.Contracts.Common.CharacterTraits.CreativeMode) != 0)
        {
            return true;
        }

        bool paid = this.Stamina.TrySpend(cost, out string refusalKey);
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
    public bool RefuseSwingWhileExhausted(ItemArchetype? held)
    {
        if ((_local.Traits & Carbon.Contracts.Common.CharacterTraits.CreativeMode) != 0)
        {
            return false;
        }

        if (!this.Stamina.RefusesSwing(held))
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
            this.Stamina.StartFlash();
            _feedback.Notices.Add(HudNotice.Warning(GameText.Get(messageKey)));
        }
    }

    public void OnStaminaStatusSync(StaminaStatusSync pkt)
    {
        lock (_world.Gate)
        {
            this.Stamina.OnStatusSync(pkt.Exhausted, pkt.RefusalCount);
        }
    }

    /// <summary>Gets the water at the predicted position; dry while flying or aboard.</summary>
    public WaterView Water =>
        (_local.Traits & (CharacterTraits.CreativeMode | CharacterTraits.CreativeFlying)) ==
        (CharacterTraits.CreativeMode | CharacterTraits.CreativeFlying) || this.IsAboardLocked()
            ? default
            : this.Oxygen.ViewAt(_world.ChunkWorld, _avatar.Position);

    public void SyncCreativePhysicsLocked()
    {
        if (_world.Simulation is null || !_world.Simulation.Entities.IsAlive(_avatar.Entity))
        {
            return;
        }

        bool flying = ((_local.Traits & Carbon.Contracts.Common.CharacterTraits.CreativeMode) != 0) &&
                      ((_local.Traits & Carbon.Contracts.Common.CharacterTraits.CreativeFlying) != 0);

        if (_world.Simulation.Entities.HasCollider(_avatar.Entity))
        {
            Collider2D baseCol = _world.Simulation.Entities.GetCollider(_avatar.Entity) with { Mask = uint.MaxValue };
            _world.Simulation.Entities.SetCollider(
                _avatar.Entity,
                flying ? CreativeColliders.AsNoClip(baseCol) : SwimmingColliders.AsSwimmer(baseCol));
        }

        JumpComponent jump = _world.Simulation.Entities.TryGetComponent(_avatar.Entity, out JumpComponent existingJump)
            ? existingJump
            : default;
        if (flying)
        {
            if (!jump.IsAirborne &&
                MathF.Abs(jump.VisualHeight - CreativeColliders.FlightVisualHeight) < 0.01f &&
                MathF.Abs(jump.PreviousVisualHeight - CreativeColliders.FlightVisualHeight) < 0.01f)
            {
                return;
            }

            float currentH = jump.IsAirborne && jump.DurationSeconds > 0f
                ? Carbon.Simulation.ECS.Systems.JumpSystem.EvaluateArcHeight(jump.ElapsedSeconds / jump.DurationSeconds, jump.PeakHeight)
                : jump.VisualHeight;
            jump.ElapsedSeconds = 0f;
            jump.PreviousElapsedSeconds = 0f;
            jump.DurationSeconds = 0f;
            jump.CooldownRemaining = 0f;
            jump.PreviousVisualHeight = MathF.Max(0f, currentH);
            jump.VisualHeight = CreativeColliders.FlightVisualHeight;
            _world.Simulation.Entities.SetComponent(_avatar.Entity, in jump);
        }
        else if (!jump.IsAirborne && (jump.VisualHeight != 0f || jump.PreviousVisualHeight != 0f))
        {
            jump.PreviousVisualHeight = jump.VisualHeight;
            jump.VisualHeight = 0f;
            _world.Simulation.Entities.SetComponent(_avatar.Entity, in jump);
        }
    }

    // The multiplier of the mount held where it can be ridden, whether or not a hit has thrown the rider; 0 otherwise.
    // Judged at the predicted position, where the next input's speed is taken. Called under the world lock.
    public float MountSpeed()
    {
        const CharacterTraits Flying = CharacterTraits.CreativeMode | CharacterTraits.CreativeFlying;
        if (_isDead() || (_local.Traits & Flying) == Flying ||
            _isDuelling() ||
            _world.ChunkWorld is null || _world.Simulation is null || !_world.Simulation.Entities.IsAlive(_avatar.Entity))
        {
            return 0f;
        }

        float speed = MountRules.SpeedOf(_items.Rules, _inventory.Container, _inventory.SelectedSlot);
        return speed > 0f &&
            MountRules.AllowsRiding(_world.ChunkWorld, _world.Kind, _world.GeneratorKind, _world.Simulation.Entities.GetTransform(_avatar.Entity).Position)
                ? speed
                : 0f;
    }

    /// <summary>Gets the crowd control on the player now.</summary>
    public CrowdControlMask ControlNow() => _statusEffects.ControlMask();

    public bool IsRidingNow()
    {
        lock (_world.Gate)
        {
            return !_statusEffects.IsUnsaddled && this.MountSpeed() > 0f;
        }
    }

    // The speed of the held boat; 0 without one, when dead or flying.
    public float HullSpeed()
    {
        const CharacterTraits Flying = CharacterTraits.CreativeMode | CharacterTraits.CreativeFlying;
        return _isDead() || (_local.Traits & Flying) == Flying
            ? 0f
            : BoatRules.HullSpeedOf(_items.Rules, _inventory.Container, _inventory.SelectedSlot);
    }

    public bool IsAboardNow()
    {
        lock (_world.Gate)
        {
            return this.IsAboardLocked();
        }
    }

    // Judged at the predicted position, where the next input's speed is taken.
    public bool IsAboardLocked()
    {
        if (_world.Simulation is null || !_world.Simulation.Entities.IsAlive(_avatar.Entity))
        {
            return false;
        }

        return MovementSystem.IsAfloat(this.HullSpeed(), _world.Simulation.Entities.GetTransform(_avatar.Entity).Position, _world.ChunkWorld);
    }

    /// <inheritdoc/>
    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions)
    {
        subscriptions.Add(tcp.On<StaminaStatusSync>(this.OnStaminaStatusSync));
        subscriptions.Add(tcp.On<PlayerOxygenSync>(this.Oxygen.OnPlayerOxygenSync));
    }

    /// <inheritdoc/>
    public override void OnConnectionLost() => this.ForgetOxygen();

    /// <inheritdoc/>
    public override void OnWorldLeft() => this.ForgetOxygen();

    private void ForgetOxygen()
    {
        lock (_world.Gate)
        {
            this.Oxygen.Reset();
        }
    }
}
