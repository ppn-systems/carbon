// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Ports;
using System;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Abstractions.World.Activities.Runs;
using Carbon.Desktop.Hud.Activities.Bounties.Rendering;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.ItemCells.Stage;
using Carbon.Desktop.Hud.Status.Villages;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Activities.Bounties;

/// <summary>
/// The daily bounty board (ADR-077): a wall of eight posters and the pane of the chosen one. A creature stays sealed until
/// its contract is taken.
/// </summary>
internal sealed class BountyBoardModalWidget
{
    private readonly IWorldTerrainView _terrain;
    private readonly IBountySession _bounties;

    internal BountyBoardModalWidget(IWorldCombatView combat, IWorldTerrainView terrain, IBountySession bounties)
    {
        _terrain = terrain;
        _bounties = bounties;
        _pane = new BountyPanePainter(combat);
    }

    private readonly CachedText _title = new();
    private readonly CachedText _turns = new();
    private readonly BountyDayText _day = new();
    private readonly BountyPosterPainter[] _posters = CreatePosters();
    private readonly BountyStagePainter _stage = new();
    private readonly BountyPanePainter _pane;
    private readonly BountyRewardRow _reward = new();

    /// <summary>Draws the board without its scrim, which the window draws.</summary>
    /// <param name="f">The frame.</param>
    /// <param name="page">The board as this frame reads it.</param>
    /// <param name="style">The player's settings for the stage.</param>
    /// <param name="paidSince">When the moment of a contract handed in started.</param>
    /// <param name="pointerDown">Whether the pointer is held.</param>
    /// <param name="tile">The tile the board stands on, to name its village.</param>
    public void Render(in HudWindowFrame f, in BountyPage page, in ThingStageStyle style, float paidSince, bool pointerDown, (int TileX, int TileY)? tile = null)
    {
        RectangleF panel = BountyBoardLayout.Panel(f.ViewportWidth, f.ViewportHeight);
        this.DrawSkin(in f, in page, in panel, pointerDown);
        this.DrawGeometry(in f, in page, in panel, in style, paidSince);
        this.DrawText(in f, in page, in panel, pointerDown, tile);
    }

    private static BountyPosterPainter[] CreatePosters()
    {
        BountyPosterPainter[] posters = new BountyPosterPainter[BountyBoardLayout.MaxSlots];
        for (int i = 0; i < posters.Length; i++)
        {
            posters[i] = new BountyPosterPainter();
        }

        return posters;
    }

    private static int Hung(in BountyPage page) => Math.Min(page.Board.Contracts.Count, BountyBoardLayout.MaxSlots);

    private void DrawSkin(in HudWindowFrame f, in BountyPage page, in RectangleF panel, bool pointerDown)
    {
        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        RectangleF close = BountyBoardLayout.Close(in panel);
        UiWindowFrame.Draw(f.SpriteBatch, f.Skin, in panel, UiButton.Resolve(in close, f.Mouse, pointerDown));
        for (int i = 0; i < Hung(in page); i++)
        {
            BountyPosterPainter.DrawSkin(in f, in page, page.Board.Contracts[i], BountyBoardLayout.Poster(in panel, i), i == page.Chosen);
        }

        if (page.Contract is not null)
        {
            RectangleF stage = BountyBoardLayout.Stage(in panel);
            ThingStage.DrawWell(f.SpriteBatch, f.Skin, in stage);
            BountyPanePainter.DrawSkin(in f, in page, in panel, pointerDown);
        }

        f.SpriteBatch.End();
    }

    private void DrawGeometry(in HudWindowFrame f, in BountyPage page, in RectangleF panel, in ThingStageStyle style, float paidSince)
    {
        f.Geometry.Begin(f.ScreenProj);
        for (int i = 0; i < Hung(in page); i++)
        {
            BountyPosterPainter.DrawGeometry(in f, in page, page.Board.Contracts[i], BountyBoardLayout.Poster(in panel, i));
        }

        if (page.Contract is { } c)
        {
            RectangleF stage = BountyBoardLayout.Stage(in panel);
            _stage.DrawGeometry(in f, in page, c, in stage, in style, paidSince);
            _reward.DrawGeometry(in f, c, BountyBoardLayout.Reward(in panel));
        }

        UiWindowFrame.DrawCloseGlyph(f.Geometry, in panel);
        f.Geometry.End();
    }

    private void DrawText(in HudWindowFrame f, in BountyPage page, in RectangleF panel, bool pointerDown, (int TileX, int TileY)? tile)
    {
        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        this.DrawHeader(in f, in page, in panel, tile);
        for (int i = 0; i < Hung(in page); i++)
        {
            _posters[i].DrawText(in f, in page, page.Board.Contracts[i], BountyBoardLayout.Poster(in panel, i));
        }

        if (page.Contract is { } c)
        {
            _pane.DrawText(in f, in page, in panel, pointerDown);
            _reward.DrawText(in f, c, BountyBoardLayout.RewardCaption(in panel), BountyBoardLayout.Reward(in panel));
        }

        f.SpriteBatch.End();
    }

    private void DrawHeader(in HudWindowFrame f, in BountyPage page, in RectangleF panel, (int TileX, int TileY)? tile)
    {
        ColorRgba outline = UiPalette.TextOutline;
        BountyBoardView board = page.Board;
        string title = _title.Format("bounty.title", TextArg.Ungrouped("day", board.DayNumber));
        float left = panel.X + UiMetrics.WindowInset;
        UiWindowFrame.DrawTitle(f.SpriteBatch, f.Font, title, left, panel.Y, BountyBoardLayout.Close(in panel).X - left - UiMetrics.Space2);
        if (tile is { } at && VillageLookup.NameAt(_terrain, at.TileX, at.TileY) is { } village)
        {
            RectangleF line = BountyBoardLayout.Village(in panel);
            f.SpriteBatch.DrawOutlinedString(f.Font, village, new System.Numerics.Vector2(line.X, line.Y + UiMetrics.Space1), UiPalette.TextWarm, outline, UiMetrics.CaptionScale);
        }

        if (board.Contracts.Count > 0)
        {
            string turns = _turns.Format("bounty.turns_left", new TextArg("left", board.RemainingDailyTurns), new TextArg("max", board.EffectiveMaxTurns));
            RectangleF line = BountyBoardLayout.Turns(in panel);
            float width = f.Font.MeasureString(turns, TextLayoutOptions.Default, UiMetrics.CaptionScale).Width;
            f.SpriteBatch.DrawOutlinedString(
                f.Font, turns, new System.Numerics.Vector2(MathF.Floor(line.Right - width), line.Y + UiMetrics.Space1),
                board.RemainingDailyTurns <= 0 ? UiPalette.DangerText : UiPalette.TextMuted, outline, UiMetrics.CaptionScale);
        }

        // A refusal takes the footer until the next answer, as the tower's window does.
        string? said = board.Refusal != BountyRefusal.None
            ? BountyTextFormatter.RefusalText(board.Refusal)
            : _day.For(board.HasActiveContract, _bounties.ClockHour);
        if (said is not null)
        {
            RectangleF footer = BountyBoardLayout.Footer(in panel);
            UiText.DrawCenteredText(
                f.SpriteBatch, f.Font, said, in footer, board.Refusal != BountyRefusal.None ? UiPalette.TextWarm : UiPalette.TextMuted, outline,
                UiMetrics.CaptionScale);
        }
    }
}
