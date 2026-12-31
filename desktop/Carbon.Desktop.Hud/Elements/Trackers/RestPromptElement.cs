// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Status.Targeting;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Elements.Trackers;

/// <summary>The hint at a bed (ADR-206 D1), kept clear of the interact prompt.</summary>
internal sealed class RestPromptElement(HudSurface surface, InteractPromptElement interact, IWorldCombatView combat) : HudElementView
{
    private readonly RestPromptWidget _widget = new();

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (this.TryLayout(in f, out RectangleF box))
        {
            _widget.DrawSkin(spriteBatch, f.Skin, in box);
        }
    }

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (this.TryLayout(in f, out RectangleF box))
        {
            _widget.DrawText(spriteBatch, f.Fonts.Ui, in box);
        }
    }

    private bool TryLayout(in HudFrame f, out RectangleF box)
    {
        if (surface.State.Windows.HasOpen || surface.State.RestPrompt is not RestPrompt prompt)
        {
            box = default;
            return false;
        }

        BitmapFont font = f.Fonts.Ui;
        RestPrompt onCanvas = prompt with { Stand = prompt.Stand.OnCanvas(surface.Resources.UiScale) };
        box = _widget.Layout(font, in onCanvas, interact.Bounds(combat.Pose, font));
        return true;
    }
}
