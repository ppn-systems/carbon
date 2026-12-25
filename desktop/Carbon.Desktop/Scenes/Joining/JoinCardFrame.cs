// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Configuration.Servers;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Menu.Joining;
using Carbon.Desktop.Ui.Menu.Forms;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Scenes.Joining;

/// <summary>
/// What the join cards share: the panel with the server's name, the Back button, and the button a card sends with.
/// </summary>
internal sealed class JoinCardFrame
{
    public const float PanelWidth = 480f;
    private const float PadX = 32f;

    private RectangleF _card;
    private RectangleF _serverRect;

    public MenuButton BackButton { get; } = new(GameText.Get("login.back"), MenuButtonStyle.Secondary);

    public MenuButton PrimaryButton { get; } = new(GameText.Get("server_join.login_enter"), MenuButtonStyle.Primary);

    /// <summary>Places the panel and <paramref name="card"/> in it, and returns the panel.</summary>
    public RectangleF Layout(int width, int height, bool hasStatus, JoinCard card)
    {
        ArgumentNullException.ThrowIfNull(card);
        float statusReserve = hasStatus ? 50f : 18f;
        float panelH = 72f + card.ContentHeight + statusReserve;
        float px = MathF.Floor((width - PanelWidth) * 0.5f);
        float py = MathF.Max(16f, MathF.Floor((height - panelH) * 0.5f));
        _card = new RectangleF(px, py, PanelWidth, panelH);

        float fx = px + PadX;
        float fw = PanelWidth - (PadX * 2f);
        _serverRect = new RectangleF(fx, py + 72f, fw, 20f);
        card.Place(px, fx, py + 100f, fw);
        return _card;
    }

    public void SyncFocus(ServerJoinFocus focus)
    {
        this.PrimaryButton.IsFocused = focus == ServerJoinFocus.Submit;
        this.BackButton.IsFocused = focus == ServerJoinFocus.Back;
    }

    public void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin) => this.BackButton.DrawSkin(spriteBatch, skin);

    public void DrawGeometry(GeometryBatch geometry) => this.BackButton.DrawOverlay(geometry);

    public void DrawTexts(SpriteBatch spriteBatch, BitmapFont font, GameServer server)
    {
        UiText.DrawCenteredText(
            spriteBatch, font, ServerNameWording.Of(server), in _serverRect, UiPalette.TextMuted, UiPalette.TextOutline, 0.92f);
        this.BackButton.DrawText(spriteBatch, font);
    }
}
