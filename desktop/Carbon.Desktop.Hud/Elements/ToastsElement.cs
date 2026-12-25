// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>Fading notification toasts.</summary>
internal sealed class ToastsElement(HudSurface surface, HudColumn column) : HudElementView
{
    /// <summary>Gets the feed itself; other parts of the HUD push their notices into it.</summary>
    public ToastFeedWidget Feed { get; } = new();

    private TrainingWatch? _training;
    private ChatRefusalWatch? _chatRefusals;
    private PetResultWatch? _petResults;
    private ITopBanner[] _banners = [];

    internal override HudElement Element => HudElement.Toasts;

    /// <summary>Sets the top-centre cards the toasts start under while one shows.</summary>
    internal void MakeRoomFor(params ITopBanner[] banners) => _banners = banners;

    /// <summary>
    /// Ages the notices and tells the new ones; once a frame, with the HUD hidden too, so that none shows long after its
    /// time.
    /// </summary>
    internal void Age(IWorldReadModel world, float frameDt)
    {
        this.Feed.ReduceMotion = surface.Settings.Display.ReduceMotion;
        this.Feed.Step(frameDt);
        if (world.IsReady)
        {
            (_training ??= new TrainingWatch(surface.Heroes, this.Feed)).Step(world);
            (_chatRefusals ??= new ChatRefusalWatch(surface.State.Chat, this.Feed)).Step();
            (_petResults ??= new PetResultWatch(this.Feed)).Step(world);
        }
    }

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f)
    {
        (float right, float top) = this.Anchor(f.World, f.ViewportWidth);
        this.Feed.DrawSkin(spriteBatch, f.Skin, f.Fonts.Numeric, right, top);
    }

    internal override void DrawGeometry(in HudFrame f)
    {
        (float right, float top) = this.Anchor(f.World, f.ViewportWidth);
        this.Feed.DrawGeometry(f.Geometry, f.Fonts.Numeric, right, top);
    }

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f)
    {
        (float right, float top) = this.Anchor(f.World, f.ViewportWidth);
        this.Feed.DrawText(spriteBatch, f.Fonts.Numeric, right, top);
    }

    // Over the world the column's cards show, so the toasts stay left of them. Over a window or the death screen they are
    // hidden, and the toasts keep the corner under the column.
    internal (float RightEdge, float Top) Anchor(IWorldReadModel world, int viewportWidth)
    {
        HudUiState state = surface.State;
        bool covered = state.HasActiveModal || state.ModalTransition.IsVisible || (state.DeathPreview ?? world.Death.View) is not null;
        return covered
            ? (viewportWidth - HudColumnLayout.EdgeMargin, HudColumnLayout.GetToastTop(viewportWidth, surface.Settings.Display.ShowMinimap, column.StatusRows, column.StripInset))
            : (HudColumnLayout.GetToastRightBesideCards(viewportWidth), this.TopBesideCards(world));
    }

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
