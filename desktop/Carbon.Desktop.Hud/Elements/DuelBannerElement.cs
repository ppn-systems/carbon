// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using System;
using System.Collections.Generic;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Duels;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>A duel from the countdown on: the banner at the top centre, the calls and the ending (ADR-084).</summary>
internal sealed class DuelBannerElement(HudSurface surface) : HudElementView, ITopBanner
{
    private const float EnterSlide = 24f;

    private readonly DuelEndingPainter _ending = new();

    private DuelBoard Board => surface.State.DuelBoard;

    internal override HudElement Element => HudElement.DuelBanner;

    /// <summary>Gets the banner's place in the top stack.</summary>
    public TopCard CardOf() => this.Board.IsShown && !surface.State.IsSingleplayer
        ? new TopCard(DuelBannerLayout.Width, DuelBannerLayout.Height + (this.Board.Ending != DuelResult.None ? DuelBannerLayout.EndingHeight : 0f))
        : default;

    public float GetVisibleBottom(IWorldReadModel world)
    {
        TopCard card = this.CardOf();
        return card.Height > 0f ? surface.TopStack.Duel + card.Height : 0f;
    }

    // The banner has something to press only while the fight can be given up.
    internal override PlateKind HitPlate(IWorldReadModel world, Vector2 mouse, int windowWidth, int windowHeight)
    {
        (Vector2 point, int width) = surface.ToCanvas(mouse, windowWidth);
        return !surface.State.IsSingleplayer && this.Board.CanGiveUp && DuelBannerLayout.Banner(width, surface.TopStack.Duel).Contains(point)
            ? PlateKind.Plate
            : PlateKind.None;
    }

    /// <summary>Follows the duel by one frame.</summary>
    internal override void Prepare(in HudStep step)
    {
        HudUiState state = surface.State;
        DuelBoard board = state.DuelBoard;
        if (state.IsSingleplayer)
        {
            board.Clear();
            return;
        }

        IWorldReadModel world = step.World;
        board.Step(
            state.Duel,
            state.DuelEnding,
            world.ActiveCharacterName,
            world.LocalPlayerMaxHealth > 0f ? world.LocalPlayerHealth / world.LocalPlayerMaxHealth : 1f,
            state.Duel is { } duel ? ShareOf(world.RemoteEntities, duel.OpponentNetworkId) : null,
            step.FrameDt,
            state.FrameTime);
    }

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (!this.Board.IsShown)
        {
            return;
        }

        RectangleF banner = this.Rect(f.ViewportWidth);
        DuelBannerPainter.DrawSkin(spriteBatch, f.Skin, in banner, this.Board, f.BackgroundMouse, surface.State.PointerDown);
        DuelEndingPainter.DrawSkin(spriteBatch, f.Skin, in banner, this.Board);
        DuelCallPainter.DrawSkin(spriteBatch, f.Skin, this.Board, f.ViewportWidth, f.ViewportHeight);
    }

    internal override void DrawGeometry(in HudFrame f)
    {
        if (!this.Board.IsShown)
        {
            return;
        }

        RectangleF banner = this.Rect(f.ViewportWidth);
        DuelBannerPainter.DrawGeometry(f.Geometry, in banner, this.Board);
        DuelEndingPainter.DrawGeometry(f.Geometry, f.Fonts.Display, in banner, this.Board, surface.Settings.Display.ReduceMotion);
    }

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (!this.Board.IsShown)
        {
            return;
        }

        RectangleF banner = this.Rect(f.ViewportWidth);
        DuelBannerPainter.DrawText(spriteBatch, f.Fonts.Ui, in banner, this.Board, f.BackgroundMouse);
        _ending.DrawText(spriteBatch, f.Fonts.Ui, f.Fonts.Display, in banner, this.Board);
        DuelCallPainter.DrawText(spriteBatch, f.Fonts.Ui, f.Fonts.Display, f.Fonts.Wordmark, this.Board, f.ViewportWidth, f.ViewportHeight, surface.Settings.Display.ReduceMotion);
    }

    // The banner drops in from above and leaves the way it came; with ReduceMotion it only fades.
    private RectangleF Rect(int viewportWidth)
    {
        RectangleF place = DuelBannerLayout.Banner(viewportWidth, surface.TopStack.Duel);
        if (surface.Settings.Display.ReduceMotion)
        {
            return place;
        }

        DuelBoard board = this.Board;
        float away = board.Leaving > 0f
            ? UiMotion.EaseInCubic(board.Leaving)
            : 1f - UiMotion.EaseOutBack(board.Age / DuelBoard.EnterSeconds);
        return new RectangleF(place.X, place.Y - MathF.Round(away * EnterSlide), place.Width, place.Height);
    }

    private static float? ShareOf(IReadOnlyList<RemoteEntityView> remotes, ulong networkId)
    {
        for (int i = 0; i < remotes.Count; i++)
        {
            RemoteEntityView remote = remotes[i];
            if (remote.NetworkId == networkId && remote.Kind == EntityKind.Player && remote.MaxHealth > 0f)
            {
                return remote.CurrentHealth / remote.MaxHealth;
            }
        }

        return null;
    }
}
