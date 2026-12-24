// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Bounties;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Bounties;
using Carbon.Desktop.Input;
using Carbon.Maps.Building;

namespace Carbon.Desktop.Gameplay.Bounties;

/// <summary>
/// Scene-side controller for the daily bounty board modal (ADR-077): opens the board, closes it when the player
/// walks out of reach or opens another modal, and translates scaled canvas clicks into bounty actions.
/// </summary>
internal sealed class BountyBoardInteraction(IWorldSession session, HudOverlayRenderer hud)
{
    private const float CloseSlackTiles = 0.5f;

    private readonly IWorldSession _session = session ?? throw new ArgumentNullException(nameof(session));
    private readonly HudOverlayRenderer _hud = hud ?? throw new ArgumentNullException(nameof(hud));
    private readonly BountyDayWatch _dayWatch = new(session);
    private readonly AbandonConfirm _abandon = new();

    /// <summary>Queries the server for daily contracts and opens the bounty board modal at (<paramref name="tileX"/>, <paramref name="tileY"/>).</summary>
    public bool Open(int tileX, int tileY)
    {
        _ = _session.Bounties.TryQuery(tileX, tileY);
        _hud.State.BountyBoardTile = (tileX, tileY);
        _hud.State.ShowBountyBoardModal = true;
        return true;
    }

    /// <summary>
    /// Closes the bounty board modal if another modal opened or the player walked out of reach, and follows the game day.
    /// </summary>
    public void Sync()
    {
        _dayWatch.Update(_hud.State.ShowBountyBoardModal, _hud.State.BountyBoardTile, Stopwatch.GetElapsedTime(0).TotalSeconds);
        if (!_hud.State.ShowBountyBoardModal)
        {
            if (_session.BountyBoard.PendingAbandonSlot is not null)
            {
                _session.Bounties.AskAbandon(null);
            }

            return;
        }

        (int tx, int ty) = _hud.State.BountyBoardTile;
        if (_hud.State.ShowPlayerModal ||
            _hud.State.ShowForgeModal ||
            _hud.State.ShowSettingsModal ||
            _hud.State.ShowWorldMapModal ||
            _hud.State.ShowSocialModal ||
            _hud.State.Trader is not null ||
            _hud.State.Repair.IsOpen ||
            _hud.State.Furnace is not null ||
            _hud.State.Chest is not null ||
            _hud.State.PlayerTrade is not null ||
            !this.IsNear(tx, ty))
        {
            _hud.State.ShowBountyBoardModal = false;
        }
    }

    /// <summary>Handles mouse input for the open bounty board modal once per frame.</summary>
    public void HandleWindowInput(in DesktopInputFrame input, int windowWidth, int windowHeight)
    {
        if (!_hud.State.ShowBountyBoardModal || !input.LeftClickPressed || windowWidth <= 0 || windowHeight <= 0)
        {
            return;
        }

        _hud.UiScale.Resize(windowWidth, windowHeight);
        int viewportWidth = _hud.UiScale.CanvasWidth;
        int viewportHeight = _hud.UiScale.CanvasHeight;
        Vector2 mouse = _hud.UiScale.ToCanvas(input.MouseScreenPosition);

        IReadOnlyList<BountyContractView> contracts = _session.BountyBoard.Contracts;
        BountyBoardTarget target = BountyBoardLayout.HitTest(mouse, viewportWidth, viewportHeight, contracts.Count, out byte slotIndex);
        if (target == BountyBoardTarget.Close || !BountyBoardLayout.Contains(mouse, viewportWidth, viewportHeight))
        {
            _hud.State.ShowBountyBoardModal = false;
            return;
        }

        if (target == BountyBoardTarget.Action && slotIndex < contracts.Count)
        {
            BountyContractView c = contracts[slotIndex];
            (int tx, int ty) = _hud.State.BountyBoardTile;
            switch (c.State)
            {
                case BountySlotState.Available:
                    if (!_session.BountyBoard.HasActiveContract && _session.BountyBoard.RemainingDailyTurns > 0)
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
                            _session.Bounties, _session.BountyBoard.PendingAbandonSlot, slotIndex, (tx, ty), Stopwatch.GetElapsedTime(0).TotalSeconds);
                    }

                    break;
                case BountySlotState.Claimed:
                default:
                    break;
            }
        }
    }

    private bool IsNear(int tileX, int tileY)
    {
        float tile = _session.ChunkWorld.TileSize;
        Vector2 me = _session.LocalPlayerInterpolatedPosition;
        float reach = StationReach.StructureTiles + CloseSlackTiles;
        return MathF.Abs((me.X / tile) - (tileX + 0.5f)) <= reach &&
               MathF.Abs((me.Y / tile) - (tileY + 0.5f)) <= reach &&
               StationReach.CanReachTile(_session.ChunkWorld.Buildings, me, tile, tileX, tileY, (int)MathF.Ceiling(reach));
    }
}
