// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Chat;
using Carbon.Graphics.Batching.Sprites;

using System.Numerics;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.World.PlayerTrade;
namespace Carbon.Desktop.Hud.Elements;

/// <summary>The chat panel at the bottom-left (ADR-058).</summary>
public sealed class ChatElement : HudElementView
{
    private readonly HudSurface _surface;
    private readonly ChatPanelWidget _chat;

    internal ChatElement(HudSurface surface, ChatPanelWidget chat)
    {
        _surface = surface;
        _chat = chat;
    }

    internal override HudElement Element => HudElement.Chat;

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (!_surface.State.IsBuildPaletteShown)
        {
            _chat.DrawSkin(spriteBatch, f.Skin, f.Fonts.Ui, f.ViewportWidth, f.ViewportHeight);
        }
    }

    internal override void DrawGeometry(in HudFrame f)
    {
        if (!_surface.State.IsBuildPaletteShown)
        {
            _chat.DrawGeometry(f.Geometry, f.Art, f.ViewportWidth, f.ViewportHeight);
        }
    }

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (!_surface.State.IsBuildPaletteShown)
        {
            _chat.DrawText(spriteBatch, f.Fonts.Ui, f.Fonts.NumericCaption, f.ViewportWidth, f.ViewportHeight, f.World.LocalPlayerDiamonds);
        }
    }

    /// <summary>Handles a left click on the _chat panel; returns whether the panel used it (ADR-058).</summary>
    public bool HandleChatClick(IChatSession session, Vector2 mouseWindowPos, int windowWidth, int windowHeight, ISocialSession? social = null, IPlayerTradeSession? trade = null)
    {
        if (!_surface.State.IsVisible || _surface.State.HasActiveModal || _surface.State.IsBuildPaletteShown)
        {
            return false;
        }

        (Vector2 mouse, int width, int height) = _surface.ToCanvas(mouseWindowPos, windowWidth, windowHeight);
        return _chat.HandleClick(session, mouse, width, height, social, trade);
    }

    /// <summary>Scrolls the _chat log when the wheel turns over it; returns whether it did (ADR-058).</summary>
    public bool HandleChatScroll(int slotDelta, Vector2 mouseWindowPos, int windowWidth, int windowHeight)
    {
        if (!_surface.State.IsVisible || _surface.State.HasActiveModal || _surface.State.IsBuildPaletteShown)
        {
            return false;
        }

        (Vector2 mouse, int width, int height) = _surface.ToCanvas(mouseWindowPos, windowWidth, windowHeight);
        return _chat.HandleScroll(slotDelta, mouse, width, height);
    }
}
