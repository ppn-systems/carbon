// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Elements.Notices;
using Carbon.App.Hud.Status.Targeting;
using Carbon.Contracts.Maps.Days;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.App.Hud.Elements.Trackers;

/// <summary>
/// The interact-key prompt by its one target (doors, traders, forges, ground drops). It waits while the name of a land of
/// the underworld is on the screen, so the two never lie over each other; the key works meanwhile.
/// </summary>
internal sealed class InteractPromptElement(HudSurface surface, IWorldCombatView combat, DeepArrivalElement arrival) : ElementView
{
    private readonly InteractionPromptWidget _widget = new();

    /// <summary>Gets the room the prompt takes on the canvas; empty when none shows.</summary>
    internal RectangleF Bounds(IHeroPose pose, BitmapFont font) =>
        this.TryGetPrompt(pose, out InteractionPrompt onCanvas) ? _widget.Bounds(font, in onCanvas) : default;

    internal override void DrawSkin(SpriteBatch spriteBatch, in ElementFrame f)
    {
        if (this.TryGetPrompt(combat.Pose, out InteractionPrompt onCanvas))
        {
            _widget.DrawSkin(spriteBatch, f.Skin, f.Font, in onCanvas);
        }
    }

    internal override void DrawText(SpriteBatch spriteBatch, in ElementFrame f)
    {
        if (this.TryGetPrompt(combat.Pose, out InteractionPrompt onCanvas))
        {
            _widget.DrawText(spriteBatch, f.Fonts.Ui, in onCanvas);
        }
    }

    // While the night is offered the interact key sleeps, so no other thing claims it (ADR-200 D5).
    private bool TryGetPrompt(IHeroPose pose, out InteractionPrompt onCanvas)
    {
        if (!arrival.IsNaming && !surface.State.Windows.HasOpen && pose.Sleep.Night.State != NightSleepState.Offered && surface.State.InteractPrompt is InteractionPrompt prompt)
        {
            onCanvas = prompt.OnCanvas(surface.Resources.UiScale);
            return true;
        }

        onCanvas = default;
        return false;
    }
}
