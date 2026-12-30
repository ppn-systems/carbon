// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World;
using Carbon.Application.World.Acts;
using Carbon.Contracts.Common;

namespace Carbon.Application.World.Commands;

/// <summary>
/// Runs tick-queued world commands (audit SOLID-1): asks the gates of a command's kind and hands the command to the handler
/// of its feature. The drain delegate is created once, so draining the queue every tick does not allocate.
/// </summary>
internal sealed class WorldCommandExecutor
{
    /// <summary>What must hold for a command of a kind to run.</summary>
    [Flags]
    private enum Gates : byte
    {
        None = 0,

        /// <summary>A dead player may only respawn (ADR-031).</summary>
        Alive = 1,

        /// <summary>The command changes the bag, which an open trade freezes (ADR-059).</summary>
        BagNotFrozen = 2,

        /// <summary>The command moves an item between the character and a place saved apart from it.</summary>
        BagNotLocked = 4,

        NotDueling = 8,
    }

    private static readonly Gates[] s_gates = GatesByKind();

    private readonly ICommandGates _player;
    private readonly PlayerActs _acts;
    private readonly CommandActs _shows;
    private readonly IWorldCommandHandler?[] _handlers = new IWorldCommandHandler?[byte.MaxValue + 1];
    private readonly Func<WorldCommand, WorldMutationOutcome> _execute;

    /// <summary>Initializes a new instance of the <see cref="WorldCommandExecutor"/> class.</summary>
    /// <exception cref="InvalidOperationException">Two handlers name one kind.</exception>
    public WorldCommandExecutor(ICommandGates player, PlayerActs acts, CommandActs shows, params ReadOnlySpan<IWorldCommandHandler> handlers)
    {
        _player = player ?? throw new ArgumentNullException(nameof(player));
        _acts = acts ?? throw new ArgumentNullException(nameof(acts));
        _shows = shows ?? throw new ArgumentNullException(nameof(shows));
        _execute = this.Execute;
        foreach (IWorldCommandHandler handler in handlers)
        {
            foreach (WorldCommandKind kind in handler.Kinds)
            {
                if (_handlers[(byte)kind] is not null)
                {
                    throw new InvalidOperationException($"{kind} has two handlers.");
                }

                _handlers[(byte)kind] = handler;
            }
        }
    }

    /// <summary>Runs every command queued when the tick started. Call while holding the world lock.</summary>
    public void Drain(WorldCommandQueue queue)
    {
        ArgumentNullException.ThrowIfNull(queue);
        queue.Drain(_execute);
    }

    /// <summary>
    /// Runs one command: <see cref="OpStatus.Forbidden"/> when a gate of its kind is closed, <see cref="OpStatus.Invalid"/>
    /// for a kind no handler runs here (the features with queues of their own, and unknown kinds).
    /// </summary>
    public WorldMutationOutcome Execute(WorldCommand command) =>
        this.IsRefused(command.Kind, command.ConnectionId) ? new WorldMutationOutcome(OpStatus.Forbidden, 0) : this.RunAndShow(in command);

    private bool IsRefused(WorldCommandKind kind, ulong connectionId)
    {
        Gates gates = s_gates[(byte)kind];
        return ((gates & Gates.Alive) != 0 && _player.IsPlayerDead(connectionId)) ||
            ((gates & Gates.BagNotFrozen) != 0 && _player.IsBagFrozen(connectionId)) ||
            ((gates & Gates.BagNotLocked) != 0 && _player.IsBagLocked(connectionId)) ||
            ((gates & Gates.NotDueling) != 0 && _player.IsDueling(connectionId));
    }

    // The hand is read first: the last seed or stone leaves it as the command succeeds.
    private WorldMutationOutcome RunAndShow(in WorldCommand command)
    {
        ushort held = _acts.HeldItem(command.ConnectionId);
        WorldMutationOutcome outcome = _handlers[(byte)command.Kind] is { } handler
            ? handler.Run(in command)
            : new WorldMutationOutcome(OpStatus.Invalid, 0);
        if (outcome.Status == OpStatus.Ok)
        {
            _shows.TellCommand(in command, held);
        }

        return outcome;
    }

    private static Gates[] GatesByKind()
    {
        Gates[] gates = new Gates[byte.MaxValue + 1];
        gates.AsSpan().Fill(Gates.Alive);
        gates[(byte)WorldCommandKind.Respawn] = Gates.None;
        Require(
            gates,
            Gates.BagNotFrozen,
            WorldCommandKind.CraftRecipe, WorldCommandKind.MoveInventorySlot, WorldCommandKind.UpgradeInventoryItem,
            WorldCommandKind.DropInventoryItem, WorldCommandKind.SplitInventorySlot, WorldCommandKind.SortInventory,
            WorldCommandKind.DestroyInventoryItem, WorldCommandKind.RepairItem, WorldCommandKind.EnchantItem,
            WorldCommandKind.SocketItem, WorldCommandKind.DrillSocket, WorldCommandKind.SeasonExchange, WorldCommandKind.CreativeSpawnItem,
            WorldCommandKind.CharacterRespec, WorldCommandKind.FishingCast, WorldCommandKind.FishingReel,
            WorldCommandKind.FishingPlay,
            WorldCommandKind.QuestTurnIn, WorldCommandKind.FarmPlant, WorldCommandKind.FarmWater,
            WorldCommandKind.FarmHarvest, WorldCommandKind.FarmClear, WorldCommandKind.BountyClaim);
        Require(
            gates,
            Gates.BagNotLocked,
            WorldCommandKind.DropInventoryItem, WorldCommandKind.PlaceStructure, WorldCommandKind.PlaceStructureBatch,
            WorldCommandKind.DemolishStructure, WorldCommandKind.RepairStructure, WorldCommandKind.UninstallStructure,
            WorldCommandKind.SocketItem, WorldCommandKind.DrillSocket, WorldCommandKind.QuestTurnIn);
        Require(gates, Gates.NotDueling, WorldCommandKind.HarvestProp, WorldCommandKind.CharacterRespec);
        return gates;
    }

    private static void Require(Gates[] gates, Gates gate, params ReadOnlySpan<WorldCommandKind> kinds)
    {
        foreach (WorldCommandKind kind in kinds)
        {
            gates[(byte)kind] |= gate;
        }
    }
}
