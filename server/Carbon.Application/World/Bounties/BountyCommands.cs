// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using Carbon.Abstractions.World;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Players;
using Carbon.Application.World.WorldChat;
using Carbon.Contracts.Common;
using Carbon.Contracts.Social;
using Carbon.Economy.Bounties;

namespace Carbon.Application.World.Bounties;

/// <summary>
/// Accept, give up and claim: commands of the world that run on its tick, like kills. The command carries the day it was
/// asked on. With <c>paidWithSave</c> the world's save writes a claimed board together with the pay (ADR-175 D7).
/// </summary>
internal sealed class BountyCommands(
    Lock gate, PlayerRegistry players, BountyProgressBook? book, BountyBoardReach reach, BountyPayment payment, WorldChatService chat,
    bool paidWithSave)
    : IWorldCommandHandler
{
    public ReadOnlySpan<WorldCommandKind> Kinds => [WorldCommandKind.BountyAccept, WorldCommandKind.BountyAbandon, WorldCommandKind.BountyClaim];

    public WorldMutationOutcome Run(in WorldCommand command)
    {
        lock (gate)
        {
            return new(this.TryActLocked(in command), 0);
        }
    }

    private OpStatus TryActLocked(in WorldCommand command)
    {
        if (book is null || !players.TryGetByConnection(command.ConnectionId, out PlayerState? state))
        {
            return OpStatus.NotFound;
        }

        // A contract can be given up from anywhere.
        if (command.Kind != WorldCommandKind.BountyAbandon && !reach.IsNearLocked(state, command.TileX, command.TileY))
        {
            return OpStatus.OutOfRange;
        }

        int slot = (byte)command.Arg0;
        if (slot >= BountyDay.SlotCount)
        {
            return OpStatus.Invalid;
        }

        Guid characterId = state.SourceCharacter.Id;
        if (command.Kind == WorldCommandKind.BountyAccept)
        {
            OpStatus accepted = book.Accept(characterId, players, command.Arg2, slot);
            if (accepted == OpStatus.Ok)
            {
                chat.QueueSystemNoticeLocked(state.Session.ConnectionId, SystemNoticeKind.BountyAccepted, []);
            }

            return accepted;
        }

        return command.Kind == WorldCommandKind.BountyAbandon
            ? book.GiveUp(characterId, players, command.Arg2, slot)
            : book.Claim(
                characterId, players, command.Arg2, slot, paidWithSave, (payment, state),
                static (claim, contract) => claim.payment.PayLocked(claim.state, in contract));
    }
}
