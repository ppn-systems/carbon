// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Activities.Runs;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Activities.Bounties;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.ItemCells.Stage;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Building;

namespace Carbon.Desktop.Hud.Windows.Stations;

/// <summary>The Daily Bounty Board window (ADR-077).</summary>
public sealed class BountyBoardWindow : HudWindow
{
    private readonly HudSurface _surface;
    private readonly BountyBoardModalWidget _widget = new();

    private readonly AbandonConfirm _abandon = new();
    private BountyDayWatch? _dayWatch;

    private readonly IBountySession _bounties;
    private readonly IWorldTerrainView _terrain;

    internal BountyBoardWindow(HudSurface surface,
        IBountySession bounties, IWorldTerrainView terrain)
    {
        _surface = surface;
        _bounties = bounties;
        _terrain = terrain;
    }

    /// <summary>Gets the tile of the bounty board the window was opened at.</summary>
    public (int TileX, int TileY) BoardTile { get; private set; }

    /// <summary>Opens the window at the board on a tile and asks the server what hangs on it.</summary>
    public void Open(IBountySession bounties, int tileX, int tileY)
    {
        ArgumentNullException.ThrowIfNull(bounties);
        this.Show(tileX, tileY);
        _ = bounties.TryQuery();
    }

    /// <summary>Shows the window at a board without asking for its offers.</summary>
    internal void Show(int tileX, int tileY)
    {
        this.BoardTile = (tileX, tileY);
        this.Registry.Open(this);
    }

    internal BountyHandIn HandIn { get; } = new();

    internal BountyChoice Choice { get; } = new();

    internal override void OnOpened()
    {
        this.Choice.Reopen();
        this.HandIn.Reset();
    }

    internal override bool StaysOpen(IWorldSession session) =>
        StationWindowReach.CanStillReach(_terrain, this.BoardTile.TileX, this.BoardTile.TileY, InteractionReach.Of(StructureKind.BountyBoard));

    // Follows the game day, puts the board away under the settings or out of reach, and takes back a question it dropped.
    internal override void Sync(IWorldSession session, float dt)
    {
        _dayWatch ??= new BountyDayWatch(_bounties);
        _dayWatch.Update(this.IsOpen, Stopwatch.GetElapsedTime(0).TotalSeconds);
        if (!this.IsOpen)
        {
            if (_bounties.Board.PendingAbandonSlot is not null)
            {
                _bounties.AskAbandon(null);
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

        BountyPage page = this.Page(_bounties);
        RectangleF panel = BountyBoardLayout.Panel(input.ViewportWidth, input.ViewportHeight);
        BountyBoardTarget target = BountyBoardLayout.HitTest(
            input.Mouse, in panel, page.Board.Contracts.Count, page.Button is not null, out byte slot);
        if (target == BountyBoardTarget.Close || !panel.Contains(input.Mouse))
        {
            this.Registry.Close(this);
            return;
        }

        // A press during the moment of a contract handed in ends it, and does nothing else but choose a poster.
        bool ending = this.HandIn.Shown is not null;
        this.HandIn.End();
        if (target == BountyBoardTarget.Poster)
        {
            this.Choose(_bounties, slot);
        }
        else if (!ending && target == BountyBoardTarget.Button && page.Contract is { } contract)
        {
            this.Act(_bounties, contract, page.Pane);
        }
    }

    private BountyPage Page(IBountySession bounties)
    {
        BountyBoardView board = bounties.Board;
        return BountyPage.Of(in board, this.Choice, this.HandIn);
    }

    // A question about giving up belongs to the poster it was asked on.
    private void Choose(IBountySession bounties, byte slot)
    {
        if (bounties.Board.PendingAbandonSlot is byte asked && asked != slot)
        {
            bounties.AskAbandon(null);
        }

        this.Choice.Pick(slot);
    }

    private void Act(IBountySession bounties, BountyContractView contract, BountyPaneKind pane)
    {
        (int tx, int ty) = this.BoardTile;
        byte slot = contract.SlotIndex;
        this.Choice.Pick(slot);
        if (pane == BountyPaneKind.Sealed)
        {
            _ = bounties.TryAccept(slot, tx, ty);
        }
        else if (pane == BountyPaneKind.Ready)
        {
            BountyBoardView board = bounties.Board;
            if (bounties.TryClaim(slot, tx, ty))
            {
                this.HandIn.Asked(contract, in board);
            }
        }
        else if (pane == BountyPaneKind.Active &&
            _abandon.Press(bounties, bounties.Board.PendingAbandonSlot, slot, (tx, ty), Stopwatch.GetElapsedTime(0).TotalSeconds))
        {
            // Given up is not handed in: no seal.
            this.HandIn.Forget();
        }
    }

    internal override void Render(in HudWindowFrame f)
    {
        f.DrawScrim(138);
        BountyBoardView board = _bounties.Board;
        this.HandIn.Follow(in board, f.AnimTime);
        BountyPage page = BountyPage.Of(in board, this.Choice, this.HandIn);
        DisplaySettings display = _surface.Settings.Display;
        ThingStageStyle style = ThingStageStyle.Of(in f, display, _surface.QualityInUse);
        _widget.Render(in f, in page, in style, this.HandIn.Since, _surface.State.PointerDown, this.BoardTile);
    }

    // Enter without a focused control ends the moment, as a press does.
    internal override bool TryGetDefaultConfirm(int width, int height, out Vector2 point)
    {
        point = BountyBoardLayout.Stage(BountyBoardLayout.Panel(width, height)).Center;
        return this.HandIn.Shown is not null;
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height)
    {
        RectangleF panel = BountyBoardLayout.Panel(width, height);
        return BountyBoardLayout.Close(in panel).Contains(mouse);
    }

    internal override bool Contains(Vector2 mouse, int width, int height) => BountyBoardLayout.Contains(mouse, width, height);

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
        BountyPage page = this.Page(_bounties);
        RectangleF panel = BountyBoardLayout.Panel(width, height);
        for (int i = 0; i < Math.Min(page.Board.Contracts.Count, BountyBoardLayout.MaxSlots); i++)
        {
            targets.Add(BountyBoardLayout.Poster(in panel, i));
        }

        if (page.Button is not null)
        {
            targets.Add(BountyBoardLayout.Button(in panel));
        }

        targets.Add(BountyBoardLayout.Close(in panel));
    }
}
