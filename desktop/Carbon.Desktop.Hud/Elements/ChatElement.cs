// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Chat;
using Carbon.Graphics.Batching.Sprites;

using System.Numerics;
using System;
using Carbon.Contracts.Social;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.World;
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
            _chat.DrawSkin(spriteBatch, f.Skin, f.Fonts.Ui, f.ViewportWidth, f.ViewportHeight, _surface.Settings.ReduceMotion);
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

    /// <summary>Drains pushed chat lines and advances the chat panel (ADR-058).</summary>
    /// <param name="session">Chat session.</param>
    /// <param name="frameDt">Frame seconds.</param>
    /// <param name="mouseWindowPos">Mouse in window pixels, if any.</param>
    /// <param name="windowWidth">Window width.</param>
    /// <param name="windowHeight">Window height.</param>
    /// <param name="world">Optional live world read model for player and catalog command completions.</param>
    /// <param name="social">Optional social session for online friend/guild player command completions.</param>
    public void Update(
        IChatSession session,
        float frameDt,
        Vector2? mouseWindowPos,
        int windowWidth,
        int windowHeight,
        IWorldReadModel? world = null,
        ISocialSession? social = null)
    {
        (Vector2 mouse, int width, int height) = _surface.ToCanvas(mouseWindowPos ?? Vector2.Zero, windowWidth, windowHeight);
        bool mouseOverHud = mouseWindowPos is not null && _surface.State.IsVisible && !_surface.State.HasActiveModal && !_surface.State.IsBuildPaletteShown;
        _chat.Update(session, frameDt, mouseOverHud ? mouse : null, width, height, world, social);
    }

    /// <summary>Sends or runs the typed chat line (ADR-058).</summary>
    /// <param name="session">Chat session.</param>
    /// <param name="diamonds">The player's diamond balance (for the World fee).</param>
    /// <param name="social">Friends and guilds, for <c>/friend</c>, <c>/gcreate</c> and the other social commands (ADR-060).</param>
    /// <param name="duel">Challenges the named player, for <c>/duel</c> (ADR-084).</param>
    /// <param name="war">Challenges the guild with the tag, for <c>/war</c> (ADR-097).</param>
    /// <param name="party">Sends a party request, for <c>/invite</c> and the other party commands (ADR-101).</param>
    public void Submit(IChatSession session, long diamonds, ISocialSession? social = null, Action<string>? duel = null, Action<string>? war = null, Action<PartyAction, string>? party = null) =>
        _chat.Submit(session, diamonds, social, duel, war, party);

    /// <summary>Processes Up/Down history &amp; autocomplete selection plus Tab completion while typing (ADR-065).</summary>
    public void HandleTypingKeys(IChatSession session, bool upPressed, bool downPressed, bool tabPressed, bool shiftHeld) =>
        _chat.HandleTypingKeys(session, upPressed, downPressed, tabPressed, shiftHeld);

    /// <summary>Handles a left click on the _chat panel; returns whether the panel used it (ADR-058).</summary>
    public bool HandleChatClick(IChatSession session, Vector2 mouseWindowPos, int windowWidth, int windowHeight, ISocialSession? social = null, IPlayerTradeSession? trade = null, Action<PartyAction, string>? party = null)
    {
        if (!_surface.State.IsVisible || _surface.State.HasActiveModal || _surface.State.IsBuildPaletteShown)
        {
            return false;
        }

        (Vector2 mouse, int width, int height) = _surface.ToCanvas(mouseWindowPos, windowWidth, windowHeight);
        return _chat.HandleClick(session, mouse, width, height, social, trade, party);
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
