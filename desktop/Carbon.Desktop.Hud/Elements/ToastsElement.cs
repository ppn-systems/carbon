// Copyright (c) 2026 PPN Systems. All rights reserved.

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

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f) =>
        this.Feed.DrawSkin(spriteBatch, f.Skin, f.Font, f.ViewportWidth, HudLayout.GetToastTop(f.ViewportWidth, surface.Settings.ShowMinimap, column.StatusRows, column.Inset));

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f) =>
        this.Feed.DrawText(spriteBatch, f.Font, f.Fonts.Numeric, f.ViewportWidth, HudLayout.GetToastTop(f.ViewportWidth, surface.Settings.ShowMinimap, column.StatusRows, column.Inset));
}
