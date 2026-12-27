// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World;
using Carbon.Application.World.Commands;
using Carbon.Contracts.Entities.Growth;
using System;
using System.Threading.Tasks;

namespace Carbon.Application.World.Progression;

/// <summary>What a player asks of their own growth: queued for the tick, then handed to the class that rules on it.</summary>
internal sealed class ProgressionRequests(CharacterGrowth growth, AttributeReset reset, WorldCommandQueue commands)
    : IWorldProgressionService, IWorldCommandHandler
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
            ? growth.TryAllocatePoint(command.ConnectionId, (PointAllocationKind)command.Arg0, command.Arg1, (ushort)Math.Clamp(command.Arg2, 1, ushort.MaxValue))
        : command.Kind == WorldCommandKind.SkillTraining
            ? growth.TryTrainSkill(command.ConnectionId, ((ulong)(uint)command.TileY << 32) | (uint)command.TileX, command.Arg0, (SkillTrainingOp)command.Arg1)
        : command.Kind == WorldCommandKind.EquipSkillSlot
            ? growth.TryEquipSkill(command.ConnectionId, (byte)command.Arg0, command.Arg1)
            : reset.TryCharacterRespec(command.ConnectionId),
        0);
}
