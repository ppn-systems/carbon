// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Common.Toasts;
using Carbon.Desktop.Hud.Elements.Trackers;
using Carbon.Desktop.Hud.Social.Mail;
using Carbon.Desktop.Rendering.World.Fishing;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements.Notices;

/// <summary>Fading notification toasts.</summary>
internal sealed class ToastsElement(HudSurface surface, HudColumn column, ToastFeedWidget feed) : HudElementView
{
    /// <summary>Gets the feed itself; other parts of the HUD push their notices into it.</summary>
    public ToastFeedWidget Feed { get; } = feed;

    private TrainingWatch? _training;
    private ChatRefusalWatch? _chatRefusals;
    private PetResultWatch? _petResults;
    private ITopBanner[] _banners = [];

    // Seconds since the line in the water came up with something, and whether it still says so.
    private float _sinceCatch;
    private bool _caught;

    /// <summary>Sets the top-centre cards the toasts start under while one shows.</summary>
    internal void MakeRoomFor(params ITopBanner[] banners) => _banners = banners;

    /// <summary>
    /// Ages the notices and tells the new ones; once a frame, with the HUD hidden too, so that none shows long after its
    /// time.
    /// </summary>
    internal void Age(ICharacterProfile profile, IWorldCombatView combat, IWorldTerrainView terrain, IPetSession pets, float frameDt)
    {
        this.Feed.ReduceMotion = surface.Settings.Display.ReduceMotion;
        this.Feed.Step(frameDt);
        if (terrain.IsReady)
        {
            bool caught = terrain.Fishing.View.Phase == FishingPhase.Caught;
            _sinceCatch = caught && _caught ? _sinceCatch + frameDt : 0f;
            _caught = caught;
            (_training ??= new TrainingWatch(surface.Heroes, this.Feed)).Step(profile, combat, terrain);
            (_chatRefusals ??= new ChatRefusalWatch(surface.State.Chat, this.Feed)).Step();
            (_petResults ??= new PetResultWatch(this.Feed)).Step(pets);
        }
    }

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f)
    {
        (float right, float top) = this.Anchor(f.World, f.ViewportWidth, f.ViewportHeight);
        this.Feed.DrawSkin(spriteBatch, f.Skin, f.Fonts.Numeric, right, top);
    }

    internal override void DrawGeometry(in HudFrame f)
    {
        (float right, float top) = this.Anchor(f.World, f.ViewportWidth, f.ViewportHeight);
        this.Feed.DrawGeometry(f.Geometry, f.Fonts.Numeric, right, top);
    }

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f)
    {
        (float right, float top) = this.Anchor(f.World, f.ViewportWidth, f.ViewportHeight);
        this.Feed.DrawText(spriteBatch, f.Fonts.Numeric, right, top);
    }

    // Over the world the column's cards show, so the toasts stay left of them. Over a window or the death screen they are
    // hidden, and the toasts keep the corner under the column.
    internal (float RightEdge, float Top) Anchor(IWorldReadModel world, int viewportWidth, int viewportHeight)
    {
        HudUiState state = surface.State;
        bool covered = state.Windows.IsCovering || (state.DeathPreview ?? world.Death.View) is not null;
        float corner = HudColumnLayout.GetToastTop(viewportWidth, surface.Settings.Display.ShowMinimap, column.StatusRows, column.StripInset);
        if (covered)
        {
            return (viewportWidth - HudColumnLayout.EdgeMargin, corner);
        }

        // The plate over a catch stands over the hero, so above the middle of the screen, and the gain of that catch is
        // told at the same time: meanwhile the toasts start in the lower half, under the column.
        return _caught && _sinceCatch < CastStory.LiftSeconds + CastStory.HoldSeconds
            ? (viewportWidth - HudColumnLayout.EdgeMargin, MathF.Max(corner, viewportHeight * 0.5f))
            : (GetRightBesideCards(viewportWidth), this.TopBesideCards(world));
    }

    // Left of the cards, and of the mail icon beside the clock.
    private static float GetRightBesideCards(int viewportWidth) =>
        MailIconWidget.Rect(HudColumnLayout.GetClockRect(viewportWidth, showMinimap: true)).X - HudColumnLayout.Gap;

    // A long toast reaches under the centred banners, so while one shows the stack starts below it.
    private float TopBesideCards(IWorldReadModel world)
    {
        // The war, target, rift and link cards are in the same stack, so its foot counts too.
        float stack = surface.TopStack.Bottom;
        float top = stack > 0f ? MathF.Max(HudColumnLayout.ToastBesideCardsTop, stack + HudColumnLayout.Gap) : HudColumnLayout.ToastBesideCardsTop;
        foreach (ITopBanner banner in _banners)
        {
            float bottom = banner.GetVisibleBottom(world);
            if (bottom > 0f)
            {
                top = MathF.Max(top, bottom + HudColumnLayout.Gap);
            }
        }

        return top;
    }
}
