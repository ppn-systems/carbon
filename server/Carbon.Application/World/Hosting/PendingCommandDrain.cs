// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using Carbon.Abstractions.Auction;
using Carbon.Abstractions.Mail;
using Carbon.Abstractions.Social;
using Carbon.Application.World.Admin;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Duels;
using Carbon.Application.World.LuckyWheel;
using Carbon.Application.World.Persistence;
using Carbon.Application.World.Players;
using Carbon.Application.World.PlayerTrade;
using Carbon.Application.World.Smelting;
using Carbon.Application.World.Storage;
using Carbon.Application.World.Tower;
using Carbon.Application.World.Treasure;
using Carbon.Application.World.War;
using Carbon.Application.World.WorldChat;
using Carbon.Contracts.Common;

namespace Carbon.Application.World.Hosting;

/// <summary>Drains and closes pending command queues and in-flight commits on host shutdown (ADR-017 D4).</summary>
internal sealed class PendingCommandDrain(
    Lock gate,
    WorldCommandQueue commands,
    TradeService trade,
    FurnaceService furnaces,
    ChestService chests,
    HandoverSteps<GuildVaultTicket> guildVault,
    HandoverSteps<AuctionTicket> auction,
    HandoverSteps<MailTicket> mail,
    PlayerTradeService playerTrade,
    DuelService duels,
    WarfieldService warfield,
    TreasurePrize prize,
    LingerService linger,
    LuckyWheelQueue luckyWheel,
    TowerKeeperService towerKeeper,
    WorldChatService chat,
    WorldAdminService admin)
{
    private readonly Lock _gate = gate;
    private readonly WorldCommandQueue _commands = commands;
    private readonly TradeService _trade = trade;
    private readonly FurnaceService _furnaces = furnaces;
    private readonly ChestService _chests = chests;
    private readonly HandoverSteps<GuildVaultTicket> _guildVault = guildVault;
    private readonly HandoverSteps<AuctionTicket> _auction = auction;
    private readonly HandoverSteps<MailTicket> _mail = mail;
    private readonly PlayerTradeService _playerTrade = playerTrade;
    private readonly DuelService _duels = duels;
    private readonly WarfieldService _warfield = warfield;
    private readonly TreasurePrize _prize = prize;
    private readonly LingerService _linger = linger;
    private readonly LuckyWheelQueue _luckyWheel = luckyWheel;
    private readonly TowerKeeperService _towerKeeper = towerKeeper;
    private readonly WorldChatService _chat = chat;
    private readonly WorldAdminService _admin = admin;

    /// <summary>Completes every queued command and pending commit with a shutdown failure.</summary>
    public void FailAll()
    {
        _commands.FailAll(OpStatus.Conflict);
        _trade.FailPendingCommands();
        _furnaces.FailPendingCommands();
        _chests.FailPendingCommands();
        lock (_gate)
        {
            _guildVault.Commits.CloseLocked();
            _auction.Commits.CloseLocked();
            _mail.Commits.CloseLocked();
        }

        _playerTrade.FailPendingCommands();
        _duels.FailPendingCommands();
        _warfield.War?.Inbox.FailPendingCommands();
        lock (_gate)
        {
            // No more ticks: nothing is won any more, then end duels so the final flush saves restored players, and let
            // the lingering leave.
            _prize.CloseLocked();
            _duels.CancelAllLocked();
            _linger.CloseLocked();
        }

        _luckyWheel.FailPending();
        _towerKeeper.FailPendingTowerPayments();
        _chat.FailPendingRequests();
        _admin.FailPending();
    }
}
