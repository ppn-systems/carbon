// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>Fading notification toasts.</summary>
internal sealed class ToastsElement(HudSurface surface, HudColumn column) : HudElementView
{
    /// <summary>Gets the feed itself; other parts of the HUD push their notices into it.</summary>
    public ToastFeedWidget Feed { get; } = new();

    private TrainingWatch? _training;

    internal override HudElement Element => HudElement.Toasts;

    internal override void Step(in HudStep step)
    {
        (_training ??= new TrainingWatch(surface.Settings, this.Feed)).Step(step.World);
        this.Feed.Step(step.FrameDt);
    }

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f)
    {
        (float right, float top) = this.Anchor(f.World, f.ViewportWidth);
        this.Feed.DrawSkin(spriteBatch, f.Skin, f.Font, right, top);
    }

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f)
    {
        (float right, float top) = this.Anchor(f.World, f.ViewportWidth);
        this.Feed.DrawText(spriteBatch, f.Font, f.Fonts.Numeric, right, top);
    }

    // Over the world the column's cards show, so the toasts stay left of them. Over a window or the death screen they are
    // hidden, and the toasts keep the corner under the column.
    internal (float RightEdge, float Top) Anchor(IWorldReadModel world, int viewportWidth)
    {
        HudUiState state = surface.State;
        bool covered = state.HasActiveModal || state.ModalTransition.IsVisible || (state.DeathPreview ?? world.LocalDeath) is not null;
        return covered
            ? (viewportWidth - HudLayout.CardMargin, HudLayout.GetToastTop(viewportWidth, surface.Settings.ShowMinimap, column.StatusRows, column.Inset))
            : (HudLayout.GetToastRightBesideCards(viewportWidth), HudLayout.ToastBesideCardsTop);
    }
}
