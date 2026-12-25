// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Hud.Targeting;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>The interact-key prompt by its one target (doors, traders, forges, ground drops).</summary>
internal sealed class InteractPromptElement(HudSurface surface) : HudElementView
{
    private readonly InteractionPromptWidget _widget = new();

    internal override HudElement Element => HudElement.InteractPrompt;

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (this.TryGetPrompt(out InteractionPrompt onCanvas))
        {
            _widget.DrawSkin(spriteBatch, f.Skin, f.Font, in onCanvas);
        }
    }

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (this.TryGetPrompt(out InteractionPrompt onCanvas))
        {
            _widget.DrawText(spriteBatch, f.Fonts.Ui, in onCanvas);
        }
    }

    private bool TryGetPrompt(out InteractionPrompt onCanvas)
    {
        if (!surface.State.HasActiveModal && surface.State.InteractPrompt is InteractionPrompt prompt)
        {
            onCanvas = prompt with { Thing = this.ToCanvas(prompt.Thing), Hero = this.ToCanvas(prompt.Hero) };
            return true;
        }

        onCanvas = default;
        return false;
    }

    private RectangleF ToCanvas(RectangleF window)
    {
        Vector2 min = surface.Resources.UiScale.ToCanvas(new Vector2(window.X, window.Y));
        Vector2 max = surface.Resources.UiScale.ToCanvas(new Vector2(window.X + window.Width, window.Y + window.Height));
        return new RectangleF(min.X, min.Y, max.X - min.X, max.Y - min.Y);
    }
}
