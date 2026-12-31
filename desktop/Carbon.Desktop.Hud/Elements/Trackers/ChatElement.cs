// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Chat;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements.Trackers;

/// <summary>The chat panel at the bottom-left (ADR-058).</summary>
public sealed class ChatElement : HudElementView
{
    private readonly HudSurface _surface;
    private readonly IWorldEconomyView _economy;
    private readonly ChatPanelWidget _chat;

    internal ChatElement(HudSurface surface, ChatPanelWidget chat, IWorldEconomyView economy)
    {
        _economy = economy;
        _surface = surface;
        _chat = chat;
    }

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (!_surface.State.IsBuildPaletteShown)
        {
            _chat.DrawSkin(spriteBatch, f.Skin, f.Fonts.Ui, f.ViewportWidth, f.ViewportHeight, _surface.Settings.Display.ReduceMotion);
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
            _chat.DrawText(spriteBatch, f.Fonts.Ui, f.Fonts.NumericCaption, f.ViewportWidth, f.ViewportHeight, _economy.LocalPlayerDiamonds);
        }
    }

    internal override PlateKind HitPlate(Vector2 mouse, int windowWidth, int windowHeight)
    {
        if (_surface.State.IsBuildPaletteShown)
        {
            return PlateKind.None;
        }

        (Vector2 point, int width, int height) = _surface.ToCanvas(mouse, windowWidth, windowHeight);
        return _chat.Covers(point, width, height) ? PlateKind.Plate : PlateKind.None;
    }

    /// <summary>Drains pushed chat lines and advances the chat panel (ADR-058).</summary>
    /// <param name="session">Chat session.</param>
    /// <param name="frameDt">Frame seconds.</param>
    /// <param name="mouseWindowPos">Mouse in window pixels, if any.</param>
    /// <param name="windowWidth">Window width.</param>
    /// <param name="windowHeight">Window height.</param>
    /// <param name="world">The world read model, if any, for player and catalog command completions.</param>
    /// <param name="social">The social session, if any, for online friend/guild player command completions.</param>
    public void Update(
        IChatSession session,
        float frameDt,
        Vector2? mouseWindowPos,
        int windowWidth,
        int windowHeight,
        IWorldReadModel? world,
        ISocialSession? social)
    {
        (Vector2 mouse, int width, int height) = _surface.ToCanvas(mouseWindowPos ?? Vector2.Zero, windowWidth, windowHeight);
        bool mouseOverHud = mouseWindowPos is not null && _surface.State.IsVisible && !_surface.State.Windows.HasOpen && !_surface.State.IsBuildPaletteShown;
        _chat.Update(session, frameDt, mouseOverHud ? mouse : null, width, height, world, social);
    }

    /// <summary>Gets whether a chat offer still waits for an answer.</summary>
    public bool HasOpenOffer => _chat.HasOpenOffer;

    /// <summary>Accepts the newest unanswered chat offer (<c>CARBON_PARTY=accept</c>).</summary>
    public bool AcceptOpenOffer(IChatSession session) => _chat.AcceptOpenOffer(session);

    /// <summary>Gives the chat what its commands and name menu reach beyond the chat session.</summary>
    internal void Connect(IChatActions actions) => _chat.Connect(actions);

    /// <summary>Sends or runs the typed chat line (ADR-058).</summary>
    /// <param name="session">Chat session.</param>
    /// <param name="diamonds">The player's diamond balance (for the World fee).</param>
    public void Submit(IChatSession session, long diamonds) => _chat.Submit(session, diamonds);

    /// <summary>Processes Up/Down history &amp; autocomplete selection plus Tab completion while typing (ADR-065).</summary>
    public void HandleTypingKeys(IChatSession session, bool upPressed, bool downPressed, bool tabPressed, bool shiftHeld) =>
        _chat.HandleTypingKeys(session, upPressed, downPressed, tabPressed, shiftHeld);

    /// <summary>Handles a left click on the _chat panel; returns whether the panel used it (ADR-058).</summary>
    public bool HandleChatClick(IChatSession session, Vector2 mouseWindowPos, int windowWidth, int windowHeight)
    {
        if (!_surface.State.IsVisible || _surface.State.Windows.HasOpen || _surface.State.IsBuildPaletteShown)
        {
            return false;
        }

        (Vector2 mouse, int width, int height) = _surface.ToCanvas(mouseWindowPos, windowWidth, windowHeight);
        return _chat.HandleClick(session, mouse, width, height);
    }

    /// <summary>Scrolls the _chat log when the wheel turns over it; returns whether it did (ADR-058).</summary>
    public bool HandleChatScroll(int slotDelta, Vector2 mouseWindowPos, int windowWidth, int windowHeight)
    {
        if (!_surface.State.IsVisible || _surface.State.Windows.HasOpen || _surface.State.IsBuildPaletteShown)
        {
            return false;
        }

        (Vector2 mouse, int width, int height) = _surface.ToCanvas(mouseWindowPos, windowWidth, windowHeight);
        return _chat.HandleScroll(slotDelta, mouse, width, height);
    }
}
