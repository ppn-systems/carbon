// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Abstractions.World;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Core;
using Carbon.Application.World.Core.Combat;
using Carbon.Application.World.Deeds;
using Carbon.Application.World.Inventory;
using Carbon.Application.World.Inventory.Forge;
using Carbon.Application.World.Players;
using Carbon.Application.World.WorldChat;
using Carbon.Contracts.Common;
using Carbon.Contracts.Social.Notices;
using Carbon.Economy.Gems;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Primitives.Random;
using Carbon.Progression.Quests;

namespace Carbon.Application.World.Sockets;

/// <summary>
/// One socket action at a forge (ADR-093, ADR-099). Only a cut rolls, from the server's secret entropy and its own count
/// of cuts (ADR-026). The frame does not show the look: a socket changes nothing others see.
/// </summary>
internal sealed class SocketWork(
    BagWorkRunner runner, CraftingVenueQuery venues, WorldTables tables, IWorldClock clock, IGameplayEntropy entropy,
    PlayerDeeds deeds, WorldChatService notices)
    : IBagWork<SocketAttempt>, IWorldCommandHandler
{
    private ulong _cuts;

    /// <inheritdoc/>
    public ReadOnlySpan<WorldCommandKind> Kinds => [WorldCommandKind.SocketItem];

    /// <inheritdoc/>
    public WorldMutationOutcome Run(in WorldCommand command) => runner.Run(this, in command);

    /// <summary>A refusal is <see cref="OpStatus.Conflict"/> (or <see cref="OpStatus.OutOfRange"/> without a forge).</summary>
    /// <inheritdoc/>
    public WorkDone<SocketAttempt> DoLocked(PlayerState state, Vector2 position, in WorldCommand command)
    {
        ArgumentNullException.ThrowIfNull(state);
        SocketAction action = (SocketAction)(command.Arg2 & 0xFF);
        if (!venues.IsNearForgeStation(position))
        {
            return WorkDone<SocketAttempt>.Refuse(OpStatus.OutOfRange);
        }

        ulong tick = clock.CurrentTick;
        DeterministicRandom random = GemWorkshop.CreateRandom(entropy.KeyAt(tick), tick, state.Session.PlayerNetworkId, ++_cuts);
        // The second byte is the socket of an insert or removal, and the kind of a combination of all.
        byte second = (byte)((command.Arg2 >> 8) & 0xFF);
        SocketOrder order = new(action, SlotIndex: command.Arg0, SocketIndex: second, GemSlotIndex: command.Arg1, Kind: (GemKind)second);
        SocketAttempt attempt = GemWorkshop.TryApply(tables.ItemRules, state.Wallet, state.Inventory, in order, ref random, tick);
        if (!attempt.IsOk)
        {
            return WorkDone<SocketAttempt>.Refuse(attempt.Error == SocketError.OutOfRange ? OpStatus.OutOfRange : OpStatus.Conflict);
        }

        return new WorkDone<SocketAttempt>(
            new WorldMutationOutcome(OpStatus.Ok, attempt.ResultItemId),
            new BagChange(Recomputes: true, SendsStats: true, PurseChanged: attempt.GoldSpent > 0L),
            attempt);
    }

    /// <inheritdoc/>
    public void MarkedLocked(PlayerState state, in WorldCommand command, in SocketAttempt result)
    {
        ArgumentNullException.ThrowIfNull(state);
        SocketAction action = (SocketAction)(command.Arg2 & 0xFF);
        uint gem = result.ResultItemId;
        if (action == SocketAction.Insert)
        {
            deeds.RecordDeed(state, AchievementDeed.GemSocketed, gem);
            deeds.RecordQuestDeed(state, PlayerDeed.Socket, 0U);
        }

        // The cut is the only random result, so the player is told which gems came out.
        if (action == SocketAction.Cut)
        {
            string[] codes = new string[result.CutItems.Length];
            for (int i = 0; i < codes.Length; i++)
            {
                codes[i] = tables.ItemRules.ItemCatalog.TryGet(result.CutItems[i], out ItemCatalogEntry? item) ? item.Code : string.Empty;
            }

            notices.QueueSystemNoticeLocked(command.ConnectionId, SystemNoticeKind.GemCut, codes);
        }
    }
}
