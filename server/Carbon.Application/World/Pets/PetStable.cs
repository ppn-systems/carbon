// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Activities;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Pets.Care;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Pets;
using Carbon.Creatures.Pets;
using Carbon.Items.Containers;

namespace Carbon.Application.World.Pets;

/// <summary>What an owner asks of the stable: summon, dismiss, release and feed (ADR-104 D2, D5).</summary>
internal sealed class PetStable : IWorldPetService, IWorldCommandHandler
{
    private readonly WorldCommandQueue _commands;
    private readonly Lock _gate;
    private readonly PlayerRegistry _players;
    private readonly PetRules? _rules;
    private readonly PetBag _bag;
    private readonly ICharacterChanges _changes;

    public PetStable(Lock gate, PlayerRegistry players, PetRules? rules, PetBag bag, ICharacterChanges changes, WorldCommandQueue commands)
    {
        _commands = commands;
        _gate = gate;
        _players = players;
        _rules = rules;
        _bag = bag;
        _changes = changes;
    }

    /// <summary>Summons, dismisses, feeds or releases a pet; takes the world lock. Used by the tick and tests.</summary>
    /// <returns><see cref="OpStatus.Ok"/> once a <c>PetsChangedEvent</c> is queued; <see cref="OpStatus.Forbidden"/> when not in the world.</returns>
    public OpStatus TryCommand(ulong connectionId, PetAction action, byte slot, byte bagSlot)
    {
        lock (_gate)
        {
            if (!_players.TryGetByConnection(connectionId, out PlayerState? state) || state.IsDead)
            {
                return OpStatus.Forbidden;
            }

            PetRoster roster = state.Pets;
            PetResult result = PetResult.Refused;
            switch (action)
            {
                case PetAction.Summon when roster.TryChoose(slot):
                    result = PetResult.None;
                    break;
                case PetAction.Dismiss when roster.ActiveSlot != PetRoster.NoSlot:
                    _ = roster.TryChoose(PetRoster.NoSlot);
                    result = PetResult.None;
                    break;
                case PetAction.Release when roster.TryRelease(slot):
                    result = PetResult.Released;
                    break;
                case PetAction.Feed when slot < roster.Count:
                    result = this.FeedLocked(state, roster[slot], bagSlot);
                    break;
                case PetAction.Summon or PetAction.Dismiss or PetAction.Feed or PetAction.Release:
                default:
                    break;
            }

            if (result != PetResult.Refused)
            {
                _changes.MarkDirty(state, inventoryChanged: false);
            }

            state.Companion.News.Tell(result);
            return OpStatus.Ok;
        }
    }

    private PetResult FeedLocked(PlayerState state, PetRecord pet, byte bagSlot)
    {
        if (_bag.IsLocked(state) || bagSlot >= state.Inventory.Capacity)
        {
            return PetResult.Refused;
        }

        ItemSlot food = state.Inventory.GetSlot(bagSlot);
        if (food.IsEmpty || !pet.IsHungry || _rules is not { } rules || !rules.Eats(food.ItemId) || !_bag.TryTakeOne(state, bagSlot))
        {
            return PetResult.NotFood;
        }

        pet.Eat(rules);
        _changes.MarkDirty(state, inventoryChanged: true);
        return PetResult.Fed;
    }


    /// <inheritdoc/>
    public ReadOnlySpan<WorldCommandKind> Kinds => [WorldCommandKind.PetCommand];

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitPetCommandAsync(ulong connectionId, PetAction action, byte slot, byte bagSlot) =>
        _commands.SubmitAsync(WorldCommandKind.PetCommand, connectionId, (ushort)action, slot, bagSlot);

    /// <inheritdoc/>
    public WorldMutationOutcome Run(in WorldCommand command) =>
        new(this.TryCommand(command.ConnectionId, (PetAction)command.Arg0, (byte)command.Arg1, (byte)command.Arg2), 0);
}
