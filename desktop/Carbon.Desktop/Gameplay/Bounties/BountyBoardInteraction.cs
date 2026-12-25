// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Bounties;
using Carbon.Desktop.Gameplay.Interaction;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Bounties;
using Carbon.Desktop.Input;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;

namespace Carbon.Desktop.Gameplay.Bounties;

/// <summary>
/// Scene-side controller for the daily bounty board modal (ADR-077): opens the board, closes it when the player
/// walks out of reach or opens another modal, and translates scaled canvas clicks into bounty actions.
/// </summary>
internal sealed class BountyBoardInteraction(IWorldSession session, HudOverlayRenderer hud)
{

    private readonly IWorldSession _session = session ?? throw new ArgumentNullException(nameof(session));
    private readonly HudOverlayRenderer _hud = hud ?? throw new ArgumentNullException(nameof(hud));
    private readonly BountyDayWatch _dayWatch = new(session);
    private readonly AbandonConfirm _abandon = new();

    /// <summary>Queries the server for daily contracts and opens the bounty board modal at (<paramref name="tileX"/>, <paramref name="tileY"/>).</summary>
    public bool Open(int tileX, int tileY)
    {
        _ = _session.Bounties.TryQuery(tileX, tileY);
        _hud.BountyBoardWindow.Open(tileX, tileY);
        return true;
    }

    /// <summary>
    /// Closes the bounty board modal if another modal opened or the player walked out of reach, and follows the game day.
    /// </summary>
    public void Sync()
    {
        _dayWatch.Update(_hud.BountyBoardWindow.IsOpen, _hud.BountyBoardWindow.BoardTile, Stopwatch.GetElapsedTime(0).TotalSeconds);
        if (!_hud.BountyBoardWindow.IsOpen)
        {
            if (_session.Bounties.Board.PendingAbandonSlot is not null)
            {
                _session.Bounties.AskAbandon(null);
            }

            return;
        }

        (int tx, int ty) = _hud.BountyBoardWindow.BoardTile;
        if (_hud.PlayerWindow.IsOpen ||
            _hud.ForgeWindow.IsOpen ||
            _hud.SettingsWindow.IsOpen ||
            _hud.WorldMapWindow.IsOpen ||
            _hud.SocialWindow.IsOpen ||
            _hud.TradeWindow.Trader is not null ||
            _hud.RepairWindow.IsOpen ||
            _hud.FurnaceWindow.Furnace is not null ||
            _hud.ChestWindow.Chest is not null ||
            _hud.PlayerTradeWindow.Trade is not null ||
            !StationWindowReach.CanStillReach(_session, tx, ty, InteractionReach.Of(StructureKind.BountyBoard)))
        {
            _hud.State.Windows.Close(_hud.BountyBoardWindow);
        }
    }

    /// <summary>Handles mouse input for the open bounty board modal once per frame.</summary>
    public void HandleWindowInput(in DesktopInputFrame input, int windowWidth, int windowHeight)
    {
        if (!_hud.BountyBoardWindow.IsOpen || !input.LeftClickPressed || windowWidth <= 0 || windowHeight <= 0)
        {
            return;
        }

        _hud.UiScale.Resize(windowWidth, windowHeight);
        int viewportWidth = _hud.UiScale.CanvasWidth;
        int viewportHeight = _hud.UiScale.CanvasHeight;
        Vector2 mouse = _hud.UiScale.ToCanvas(input.MouseScreenPosition);

        IReadOnlyList<BountyContractView> contracts = _session.Bounties.Board.Contracts;
        BountyBoardTarget target = BountyBoardLayout.HitTest(mouse, viewportWidth, viewportHeight, contracts.Count, out byte slotIndex);
        if (target == BountyBoardTarget.Close || !BountyBoardLayout.Contains(mouse, viewportWidth, viewportHeight))
        {
            _hud.State.Windows.Close(_hud.BountyBoardWindow);
            return;
        }

        if (target == BountyBoardTarget.Action && slotIndex < contracts.Count)
        {
            BountyContractView c = contracts[slotIndex];
            (int tx, int ty) = _hud.BountyBoardWindow.BoardTile;
            switch (c.State)
            {
                case BountySlotState.Available:
                    if (!_session.Bounties.Board.HasActiveContract && _session.Bounties.Board.RemainingDailyTurns > 0)
                    {
                        _ = _session.Bounties.TryAccept(slotIndex, tx, ty);
                    }

                    break;
                case BountySlotState.Completed:
                    _ = _session.Bounties.TryClaim(slotIndex, tx, ty);
                    break;
                case BountySlotState.Accepted:
                    if (c.ObjectiveKind == BountyObjectiveKind.DeliverMaterial)
                    {
                        _ = _session.Bounties.TryClaim(slotIndex, tx, ty);
                    }
                    else
                    {
                        _ = _abandon.Press(
                            _session.Bounties, _session.Bounties.Board.PendingAbandonSlot, slotIndex, (tx, ty), Stopwatch.GetElapsedTime(0).TotalSeconds);
                    }

                    break;
                case BountySlotState.Claimed:
                default:
                    break;
            }
        }
    }
}
