// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Progression.Actors;
using Carbon.Progression.Characters;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;
using System;
using Carbon.Application.World.Replication;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Application.World.Progression;

/// <summary>What a player asks of their own growth: queued for the tick, then spent on the character.</summary>
internal sealed class ProgressionRequests(
    Lock gate,
    PlayerRegistry players,
    WorldSimulation simulation,
    CharacterProgressionService progression,
    PlayerUpdateReplicator updates,
    TimeProvider time,
    Dictionary<ulong, NpcActorProfile> actors,
    NpcCatalog npcs,
    AttributeReset reset,
    WorldCommandQueue commands) : IWorldProgressionService, IWorldCommandHandler
{
    /// <inheritdoc/>
    public ReadOnlySpan<WorldCommandKind> Kinds =>
        [WorldCommandKind.AllocateCharacterPoint, WorldCommandKind.SkillTraining, WorldCommandKind.EquipSkillSlot, WorldCommandKind.CharacterRespec];

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitAllocateCharacterPointAsync(ulong connectionId, PointAllocationKind kind, ushort targetId, ushort amount = 1) =>
        commands.SubmitAsync(WorldCommandKind.AllocateCharacterPoint, connectionId, (ushort)kind, targetId, amount);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitSkillTrainingAsync(ulong connectionId, ulong npcNetworkId, ushort skillId, SkillTrainingOp operation) =>
        commands.SubmitEntityCommandAsync(WorldCommandKind.SkillTraining, connectionId, npcNetworkId, skillId, (ushort)operation);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitEquipSkillAsync(ulong connectionId, byte slotIndex, ushort skillId) =>
        commands.SubmitAsync(WorldCommandKind.EquipSkillSlot, connectionId, slotIndex, skillId, 0);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitCharacterRespecAsync(ulong connectionId) =>
        commands.SubmitAsync(WorldCommandKind.CharacterRespec, connectionId, 0);

    /// <inheritdoc/>
    public WorldMutationOutcome Run(in WorldCommand command) => new(
        command.Kind == WorldCommandKind.AllocateCharacterPoint
            ? this.TryAllocateCharacterPoint(command.ConnectionId, (PointAllocationKind)command.Arg0, command.Arg1, (ushort)Math.Clamp(command.Arg2, 1, ushort.MaxValue))
        : command.Kind == WorldCommandKind.SkillTraining
            ? this.TrySkillTraining(command.ConnectionId, ((ulong)(uint)command.TileY << 32) | (uint)command.TileX, command.Arg0, (SkillTrainingOp)command.Arg1)
        : command.Kind == WorldCommandKind.EquipSkillSlot
            ? this.TryEquipSkillSlot(command.ConnectionId, (byte)command.Arg0, command.Arg1)
            : this.TryCharacterRespec(command.ConnectionId),
        0);

    /// <summary>Spends unspent points; takes the world lock.</summary>
    public OpStatus TryAllocateCharacterPoint(ulong connectionId, PointAllocationKind kind, ushort targetId, ushort amount = 1)
    {
        int requested = Math.Clamp((int)amount, 1, 1000);

        lock (gate)
        {
            if (!players.TryGetByConnection(connectionId, out PlayerState? state) ||
                state.IsDead ||
                !simulation.Entities.IsAlive(state.Entity))
            {
                return OpStatus.Forbidden;
            }

            OpStatus allocStatus = kind switch
            {
                PointAllocationKind.Attribute => progression.TryAllocateAttribute(state, (PrimaryAttributeId)targetId, (ushort)requested),
                PointAllocationKind.Skill => progression.TryAllocateSkill(state, targetId, requested),
                _ => OpStatus.Invalid,
            };
            if (allocStatus != OpStatus.Ok)
            {
                return allocStatus;
            }

            updates.StageStats(state, leveledUp: false);
        }

        return OpStatus.Ok;
    }

    /// <summary>Starts, skips or cancels timed training at a skill master; takes the world lock.</summary>
    public OpStatus TrySkillTraining(ulong connectionId, ulong npcNetworkId, ushort skillId, Carbon.Contracts.Entities.SkillTrainingOp operation)
    {
        lock (gate)
        {
            if (!players.TryGetByConnection(connectionId, out PlayerState? state) ||
                state.IsDead ||
                !simulation.Entities.IsAlive(state.Entity))
            {
                return OpStatus.Forbidden;
            }

            if (operation == Carbon.Contracts.Entities.SkillTrainingOp.Start || npcNetworkId != 0UL)
            {
                if (!actors.TryGetValue(npcNetworkId, out NpcActorProfile npcMeta) ||
                    npcMeta.Kind != EntityKind.Npc ||
                    (npcs.GetSpec(npcMeta.ArchetypeId).Capabilities & NpcCapabilities.SkillMaster) == 0)
                {
                    return OpStatus.Invalid;
                }

                if (!simulation.TryGetEntityByNetworkId(npcNetworkId, out Entity npcEntity) ||
                    !simulation.Entities.HasTransform(state.Entity) ||
                    !simulation.Entities.HasTransform(npcEntity) ||
                    Vector2.DistanceSquared(
                        simulation.Entities.GetTransform(state.Entity).Position,
                        simulation.Entities.GetTransform(npcEntity).Position) > EconomyService.VendorRangeSq)
                {
                    return OpStatus.Forbidden;
                }
            }

            long utcNowMs = time.GetUtcNow().ToUnixTimeMilliseconds();
            OpStatus opStatus = operation switch
            {
                Carbon.Contracts.Entities.SkillTrainingOp.Start => progression.TryStartSkillTraining(state, skillId, utcNowMs),
                Carbon.Contracts.Entities.SkillTrainingOp.SkipWithDiamonds => progression.TrySkipSkillTraining(state, utcNowMs),
                Carbon.Contracts.Entities.SkillTrainingOp.Cancel => progression.TryCancelSkillTraining(state),
                _ => OpStatus.Invalid,
            };
            if (opStatus != OpStatus.Ok)
            {
                return opStatus;
            }

            updates.StageStats(state, leveledUp: false);
        }

        return OpStatus.Ok;
    }

    /// <summary>Puts a learned skill on the bar, or clears the slot; takes the world lock.</summary>
    public OpStatus TryEquipSkillSlot(ulong connectionId, byte slotIndex, ushort skillId)
    {
        if (slotIndex >= CharacterProgressionState.MaxEquippedSkillSlots)
        {
            return OpStatus.Invalid;
        }

        lock (gate)
        {
            if (!players.TryGetByConnection(connectionId, out PlayerState? state) ||
                state.IsDead ||
                !simulation.Entities.IsAlive(state.Entity))
            {
                return OpStatus.Forbidden;
            }

            OpStatus equipStatus = progression.TryEquipSkill(state, slotIndex, skillId);
            if (equipStatus != OpStatus.Ok)
            {
                return equipStatus;
            }

            updates.StageStats(state, leveledUp: false);
        }

        return OpStatus.Ok;
    }

    /// <summary>Resets the spent attribute points; takes the world lock.</summary>
    public OpStatus TryCharacterRespec(ulong connectionId) => reset.TryCharacterRespec(connectionId);
}
