// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Party;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>The party frame on the left (ADR-101).</summary>
internal sealed class PartyFrameElement(HudSurface surface) : HudElementView
{
    private readonly PartyFrameWidget _widget = new();

    internal override HudElement Element => HudElement.Party;

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (!surface.State.IsSingleplayer && surface.State.Party is { } party)
        {
            PartyFrameWidget.DrawSkin(spriteBatch, f.Skin, party, f.BackgroundMouse);
        }
    }

    internal override void DrawGeometry(in HudFrame f)
    {
        if (!surface.State.IsSingleplayer && surface.State.Party is { } party)
        {
            PartyFrameWidget.DrawGeometry(f.Geometry, party);
        }
    }

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (!surface.State.IsSingleplayer && surface.State.Party is { } party)
        {
            _widget.DrawText(spriteBatch, f.Fonts.Ui, party, f.World.Progression?.Current);
        }
    }
}
