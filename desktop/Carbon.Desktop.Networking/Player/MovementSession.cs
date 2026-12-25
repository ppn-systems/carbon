// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.StatusEffects;
using Carbon.Desktop.Networking.Configuration;
using Carbon.Desktop.Networking.Session;
using Carbon.Prediction.Reconciliation;
using Carbon.Progression.Characters;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.ECS.Systems;
using Carbon.Simulation.World;
using Carbon.Survival.Components;
using Carbon.Survival.Systems;

namespace Carbon.Desktop.Networking.Player;

/// <summary>
/// The local player's predicted movement: the input ticks sent to the server, their replay against its corrections,
/// and the speed the next tick takes.
/// </summary>
internal sealed class MovementSession
{
    private const float IdleKeepAliveSeconds = 2.5f;

    private readonly ReplicatedWorld _world;
    private readonly LocalAvatar _avatar;
    private readonly LocalPlayerState _local;
    private readonly LocalActionState _action;
    private readonly PendingCorrection _correction;
    private readonly StatusEffectState _statusEffects;
    private readonly LocomotionSession _locomotion;
    private readonly InventorySession _inventory;
    private readonly GameConfigSession _gameData;
    private readonly GameplayCommandSender _commands;
    private readonly Func<bool> _isConnected;

    private uint _clientTick;
    private bool _wasMovingLastTick;
    private bool _pendingJumpThisTick;
    private float _idleKeepAliveTimer;

    /// <summary>Initializes a player at tick zero.</summary>
    /// <param name="world">The replicated world.</param>
    /// <param name="avatar">The local avatar.</param>
    /// <param name="local">The local player's stats.</param>
    /// <param name="action">The player's pose, for the facing direction.</param>
    /// <param name="correction">The server's correction still to replay.</param>
    /// <param name="statusEffects">The effects on the player.</param>
    /// <param name="locomotion">Stamina, water, mounts and boats.</param>
    /// <param name="inventory">The bag, for the speed stats of the held item.</param>
    /// <param name="gameData">The synced catalogs.</param>
    /// <param name="commands">Where the movement input is sent.</param>
    /// <param name="isConnected">Whether input can be sent now.</param>
    public MovementSession(
        ReplicatedWorld world,
        LocalAvatar avatar,
        LocalPlayerState local,
        LocalActionState action,
        PendingCorrection correction,
        StatusEffectState statusEffects,
        LocomotionSession locomotion,
        InventorySession inventory,
        GameConfigSession gameData,
        GameplayCommandSender commands,
        Func<bool> isConnected)
    {
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _avatar = avatar ?? throw new ArgumentNullException(nameof(avatar));
        _local = local ?? throw new ArgumentNullException(nameof(local));
        _action = action ?? throw new ArgumentNullException(nameof(action));
        _correction = correction ?? throw new ArgumentNullException(nameof(correction));
        _statusEffects = statusEffects ?? throw new ArgumentNullException(nameof(statusEffects));
        _locomotion = locomotion ?? throw new ArgumentNullException(nameof(locomotion));
        _inventory = inventory ?? throw new ArgumentNullException(nameof(inventory));
        _gameData = gameData ?? throw new ArgumentNullException(nameof(gameData));
        _commands = commands ?? throw new ArgumentNullException(nameof(commands));
        _isConnected = isConnected ?? throw new ArgumentNullException(nameof(isConnected));
    }

    /// <summary>Gets the predicted ticks the server has not acknowledged yet.</summary>
    public PredictionReconciler Reconciler { get; } = new(128);

    /// <summary>Holds a jump pressed this frame until the next simulation tick.</summary>
    public void QueueJump(bool jump) => _pendingJumpThisTick |= jump;

    /// <summary>Forgets the ticks of the world just left and counts from zero, as on entering a world.</summary>
    public void RestartLocked()
    {
        this.Reconciler.Clear();
        _clientTick = 0U;
        _wasMovingLastTick = false;
        _idleKeepAliveTimer = 0f;
    }

    /// <summary>Forgets the predicted ticks and any pressed jump, as on leaving a world.</summary>
    public void ResetLocked()
    {
        this.Reconciler.Clear();
        _pendingJumpThisTick = false;
        _wasMovingLastTick = false;
    }

    /// <summary>Takes the server's new effect list; a change of saddle replays the unacknowledged ticks at the new speed.</summary>
    public void ApplyStatusEffects(LocalStatusEffect[] effects)
    {
        lock (_world.Gate)
        {
            bool unsaddled = _statusEffects.HasUnsaddled(effects);
            if (unsaddled != _statusEffects.IsUnsaddled)
            {
                this.Reconciler.SetUnsaddled(unsaddled); // ADR-105 D4: replay the unacknowledged ticks at the new speed
            }

            _statusEffects.Effects = effects;
        }
    }

    /// <summary>
    /// Replays any correction, predicts the frame's movement and sends its input. The caller holds the world lock and
    /// has a world to predict in.
    /// </summary>
    public void StepLocked(double dt, Vector2 moveDir, bool sprint)
    {
        float fdt = (float)dt;
        _idleKeepAliveTimer += fdt;

        _avatar.VisualOffset = VisualErrorSmoother.Decay(_avatar.VisualOffset, fdt);

        if (_correction.IsPending && _world.Simulation!.Entities.IsAlive(_avatar.Entity))
        {
            ReconciliationOutcome result = this.Reconciler.Reconcile(
                _correction.AckTick,
                _correction.Position,
                _correction.Velocity,
                _world.Simulation,
                _avatar.Entity,
                errorThreshold: 2.0f);

            if (result.WasCorrected)
            {
                _world.Simulation.Entities.GetTransform(_avatar.Entity).Position = result.CorrectedPosition;
                // Long-distance teleports (/tp) snap cleanly rather than visually gliding across chunks.
                if (result.VisualErrorOffset.LengthSquared() > (_avatar.TileSize * _avatar.TileSize * 4f))
                {
                    _avatar.VisualOffset = Vector2.Zero;
                }
                else
                {
                    _avatar.VisualOffset += result.VisualErrorOffset;
                }
            }
            else
            {
                ref Transform2D tr = ref _world.Simulation.Entities.GetTransform(_avatar.Entity);
                float driftSq = Vector2.DistanceSquared(tr.Position, _correction.Position);
                if (driftSq > (_avatar.TileSize * _avatar.TileSize * 4f))
                {
                    tr.Position = _correction.Position;
                    _avatar.VisualOffset = Vector2.Zero;
                    _world.Simulation.EnqueueCommand(SimulationCommand.Teleport(_avatar.Entity, _correction.Position));
                }
            }

            _correction.Consume();
            if (((_local.Traits & CharacterTraits.CreativeMode) != 0) &&
                ((_local.Traits & CharacterTraits.CreativeFlying) != 0))
            {
                _locomotion.SyncCreativePhysicsLocked();
            }
        }

        float statusMoveScale = _statusEffects.MoveScale();
        bool movementLocked = statusMoveScale <= 0f;
        bool isMoving = !movementLocked && moveDir.LengthSquared() > 0.001f;
        float hullSpeed = _locomotion.HullSpeed();
        bool aboard = _locomotion.IsAboardLocked();
        float mountSpeed = _locomotion.MountSpeed();
        bool unsaddled = _statusEffects.IsUnsaddled;
        bool riding = mountSpeed > 0f && !unsaddled;
        bool canSprint = _locomotion.PredictStaminaTick(fdt, sprint && isMoving && !aboard && !riding, isMoving);
        this.ComputePredictedMovementAndMana(out float moveSpeedMultiplier, out float manaRegenPerSecond);
        bool isCreativeFlying = ((_local.Traits & CharacterTraits.CreativeMode) != 0) &&
                                ((_local.Traits & CharacterTraits.CreativeFlying) != 0);
        float baseMoveSpeed = isCreativeFlying
            ? MovementSystem.SprintSpeed * (canSprint ? CreativeColliders.FlightSprintMultiplier : CreativeColliders.FlightSpeedMultiplier)
            : (canSprint ? MovementSystem.SprintSpeed : MovementSystem.BaseWalkSpeed);
        // As the server: hunger, tiredness and food poisoning slow everyone but a creative player.
        float needsScale = (_local.Traits & CharacterTraits.CreativeMode) != 0
            ? 1f
            : NeedsSystem.SpeedScale(_gameData.Foods.Needs, (HungerState)_local.HungerState, (RestState)_local.RestState, _local.FoodPoisoned);
        float speed = movementLocked
            ? 0f
            : baseMoveSpeed
                * moveSpeedMultiplier
                * needsScale
                * statusMoveScale;
        float rideSpeed = movementLocked ? 0f : MovementSystem.BaseWalkSpeed * mountSpeed * moveSpeedMultiplier * needsScale * statusMoveScale;
        float commandSpeed = riding ? rideSpeed : speed;

        _local.RegenerateMana(fdt, manaRegenPerSecond);

        int plannedTicks = _world.Simulation!.Clock.PeekStepCount(dt);
        if (plannedTicks > 0)
        {
            bool jumpThisTick = !movementLocked && !aboard && _pendingJumpThisTick;
            _pendingJumpThisTick = false;

            JumpComponent preJump = _world.Simulation.Entities.TryGetComponent(_avatar.Entity, out JumpComponent existingJump)
                ? existingJump
                : default;
            uint preMask = _world.Simulation.Entities.HasCollider(_avatar.Entity)
                ? _world.Simulation.Entities.GetCollider(_avatar.Entity).Mask
                : uint.MaxValue;

            if (isMoving && !_action.Action.IsActive)
            {
                _action.Facing = Vector2.Normalize(moveDir);
            }

            if (isMoving || jumpThisTick)
            {
                _world.Simulation.EnqueueCommand(SimulationCommand.MoveInput(_avatar.Entity, moveDir, commandSpeed, _clientTick, jumpThisTick, hullSpeed));
            }

            int ticks = _world.Simulation.Update(dt);
            if (ticks > 0)
            {
                Vector2 postPos = _world.Simulation.Entities.GetTransform(_avatar.Entity).Position;
                Vector2 postVel = _world.Simulation.Entities.HasVelocity(_avatar.Entity)
                    ? _world.Simulation.Entities.GetVelocity(_avatar.Entity).Linear
                    : Vector2.Zero;

                for (int t = 0; t < ticks; t++)
                {
                    _clientTick++;
                    this.Reconciler.RecordPredictedTick(new PredictedTickRecord(
                        _clientTick,
                        moveDir,
                        speed,
                        postPos,
                        postVel,
                        Jump: t == 0 && jumpThisTick,
                        HasPreJumpSnapshot: t == 0,
                        PreJumpState: preJump,
                        PreColliderMask: preMask,
                        HullSpeed: hullSpeed,
                        RideSpeed: rideSpeed,
                        Unsaddled: unsaddled));
                }

                bool shouldTransmit = isMoving || jumpThisTick || _wasMovingLastTick || _idleKeepAliveTimer >= IdleKeepAliveSeconds;
                if (shouldTransmit && _isConnected())
                {
                    _wasMovingLastTick = isMoving;
                    _idleKeepAliveTimer = 0f;
                    _ = _commands.SendMoveInputAsync(_clientTick, moveDir, canSprint, jumpThisTick);
                }
            }
        }
        else
        {
            if (isMoving && !_action.Action.IsActive)
            {
                _action.Facing = Vector2.Normalize(moveDir);
            }

            _ = _world.Simulation.Update(dt);
        }
    }

    /// <summary>Predicts the speed and mana regeneration the server derives from stats, gear and race.</summary>
    public void ComputePredictedMovementAndMana(out float moveSpeedMultiplier, out float manaRegenPerSecond)
    {
        if (_gameData.Progression.Current is { } progression)
        {
            StatBlock? raceModifiers = _gameData.Races.Current?.GetStatModifiers(_local.Look);
            DerivedCharacterStats stats = CharacterStatCalculator.Compute(
                _gameData.Items.Rules,
                progression,
                ushort.MaxValue,
                _inventory.Container,
                _inventory.SelectedSlot,
                _local.Progression,
                raceModifiers);
            moveSpeedMultiplier = stats.MoveSpeedMultiplier;
            manaRegenPerSecond = stats.ManaRegenPerSecond;
            return;
        }

        moveSpeedMultiplier = 1f;
        manaRegenPerSecond = 0f; // no progression synced yet: the server's next word sets the bar
    }
}
