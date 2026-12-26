// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.World.Bounties;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Desktop.Hud.Bounties;
using Carbon.Desktop.Hud.Elements;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>The Daily Bounty Board window (ADR-077).</summary>
public sealed class BountyBoardWindow : HudWindow
{
    private readonly HudSurface _surface;
    private readonly BountyBoardModalWidget _widget = new();

    private readonly AbandonConfirm _abandon = new();
    private BountyDayWatch? _dayWatch;

    internal BountyBoardWindow(HudSurface surface) => _surface = surface;

    /// <summary>Gets the tile of the bounty board the window was opened at.</summary>
    public (int TileX, int TileY) BoardTile { get; private set; }

    /// <summary>Opens the window at the board on a tile and asks the server what hangs on it.</summary>
    public void Open(IWorldSession session, int tileX, int tileY)
    {
        ArgumentNullException.ThrowIfNull(session);
        this.Show(tileX, tileY);
        _ = session.Bounties.TryQuery(tileX, tileY);
    }

    /// <summary>Shows the window at a board without asking for its offers.</summary>
    internal void Show(int tileX, int tileY)
    {
        this.BoardTile = (tileX, tileY);
        this.Registry.Open(this);
    }

    internal override bool StaysOpen(IWorldSession session) =>
        StationWindowReach.CanStillReach(session, this.BoardTile.TileX, this.BoardTile.TileY, InteractionReach.Of(StructureKind.BountyBoard));

    // Follows the game day, puts the board away under the settings or out of reach, and takes back a question it dropped.
    internal override void Sync(IWorldSession session, float dt)
    {
        _dayWatch ??= new BountyDayWatch(session);
        _dayWatch.Update(this.IsOpen, this.BoardTile, Stopwatch.GetElapsedTime(0).TotalSeconds);
        if (!this.IsOpen)
        {
            if (session.Bounties.Board.PendingAbandonSlot is not null)
            {
                session.Bounties.AskAbandon(null);
            }

            return;
        }

        if (this.Registry.IsCovered(this) || !this.StaysOpen(session))
        {
            this.Registry.Close(this);
        }
    }

    internal override void HandleInput(IWorldSession session, in HudWindowInput input)
    {
        if (!input.LeftPressed)
        {
            return;
        }

        IReadOnlyList<BountyContractView> contracts = session.Bounties.Board.Contracts;
        BountyBoardTarget target = BountyBoardLayout.HitTest(input.Mouse, input.ViewportWidth, input.ViewportHeight, contracts.Count, out byte slotIndex);
        if (target == BountyBoardTarget.Close || !BountyBoardLayout.Contains(input.Mouse, input.ViewportWidth, input.ViewportHeight))
        {
            this.Registry.Close(this);
        }
        else if (target == BountyBoardTarget.Action && slotIndex < contracts.Count)
        {
            this.Act(session.Bounties, contracts[slotIndex], slotIndex);
        }
    }

    private void Act(IBountySession bounties, BountyContractView contract, byte slotIndex)
    {
        (int tx, int ty) = this.BoardTile;
        switch (contract.State)
        {
            case BountySlotState.Available:
                if (!bounties.Board.HasActiveContract && bounties.Board.RemainingDailyTurns > 0)
                {
                    _ = bounties.TryAccept(slotIndex, tx, ty);
                }

                break;
            case BountySlotState.Completed:
                _ = bounties.TryClaim(slotIndex, tx, ty);
                break;
            case BountySlotState.Accepted:
                if (contract.ObjectiveKind == BountyObjectiveKind.DeliverMaterial)
                {
                    _ = bounties.TryClaim(slotIndex, tx, ty);
                }
                else
                {
                    _ = _abandon.Press(bounties, bounties.Board.PendingAbandonSlot, slotIndex, (tx, ty), Stopwatch.GetElapsedTime(0).TotalSeconds);
                }

                break;
            case BountySlotState.Claimed:
            default:
                break;
        }
    }

    internal override void Render(in HudWindowFrame f)
    {
        f.DrawScrim(138);
        _widget.Render(f.SpriteBatch, f.Geometry, f.Skin, f.Font, f.ScreenProj, f.World, f.ViewportWidth, f.ViewportHeight, f.Mouse, _surface.State.PointerDown, this.BoardTile);
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height)
    {
        (float ox, float oy) = BountyBoardLayout.Origin(width, height);
        return BountyBoardLayout.CloseRect(ox, oy).Contains(mouse);
    }

    internal override bool Contains(Vector2 mouse, int width, int height) => BountyBoardLayout.Contains(mouse, width, height);

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
        (float ox, float oy) = BountyBoardLayout.Origin(width, height);
        for (int i = 0; i < BountyBoardLayout.MaxSlots; i++)
        {
            targets.Add(BountyBoardLayout.ActionRect(BountyBoardLayout.CardRect(ox, oy, i)));
        }

        targets.Add(BountyBoardLayout.CloseRect(ox, oy));
    }
}
