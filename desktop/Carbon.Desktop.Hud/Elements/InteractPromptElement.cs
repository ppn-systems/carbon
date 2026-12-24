// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Targeting;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>The interact-key prompt over its one target (doors, traders, forges, ground drops).</summary>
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
            onCanvas = prompt with { ScreenAnchor = surface.Resources.UiScale.ToCanvas(prompt.ScreenAnchor) };
            return true;
        }

        onCanvas = default;
        return false;
    }
}
