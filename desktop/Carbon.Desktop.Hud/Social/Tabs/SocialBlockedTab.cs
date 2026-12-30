// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;

namespace Carbon.Desktop.Hud.Social.Tabs;

/// <summary>The blocked page: who is blocked, and the button that lets each one back.</summary>
internal sealed class SocialBlockedTab : ISocialPage
{
    private readonly CachedText _header = new();

    public SocialList List { get; } = new();

    public void Reset() => this.List.Reset();

    public bool Click(in SocialFrame frame, in RectangleF content, Vector2 mouse)
    {
        BlockedLayout layout = BlockedLayout.For(in content);
        if (this.List.Press(layout.List, mouse))
        {
            return true;
        }

        IReadOnlyList<string> blocked = frame.Snapshot.BlockedPlayersOrEmpty;
        if (this.List.Rows(layout.List, blocked.Count).TryHit(mouse, out int index) &&
            this.List.Rows(layout.List, blocked.Count).TryGetRect(index, out RectangleF row) &&
            BlockedLayout.Unblock(in row).Contains(mouse) &&
            frame.ChatSession is { } chat)
        {
            _ = chat.TrySetBlocked(blocked[index], block: false);
        }

        return layout.ListCard.Contains(mouse) || layout.InfoCard.Contains(mouse);
    }

    public void Drag(in SocialFrame frame, in RectangleF content, Vector2 mouse) => this.List.Drag(BlockedLayout.For(in content).List, mouse);

    public bool Wheel(in SocialFrame frame, in RectangleF content, Vector2 mouse, int notches)
    {
        BlockedLayout layout = BlockedLayout.For(in content);
        if (!layout.ListCard.Contains(mouse))
        {
            return false;
        }

        _ = this.List.Rows(layout.List, frame.Snapshot.BlockedPlayersOrEmpty.Count);
        this.List.Wheel(notches);
        return true;
    }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in SocialFrame frame, in RectangleF content)
    {
        BlockedLayout layout = BlockedLayout.For(in content);
        UiSurface.DrawCard(spriteBatch, skin, layout.ListCard);
        UiSurface.DrawCard(spriteBatch, skin, layout.InfoCard);

        IReadOnlyList<string> blocked = frame.Snapshot.BlockedPlayersOrEmpty;
        UiRowList rows = this.List.Rows(layout.List, blocked.Count);
        for (int i = rows.Range.First; rows.TryGetRect(i, out RectangleF row); i++)
        {
            SocialRow.Draw(spriteBatch, skin, in row, frame.Pointer.Over(in row), chosen: false);
            SocialRow.DrawSign(spriteBatch, skin, in row, SocialSign.Blocked);
            RectangleF unblock = BlockedLayout.Unblock(in row);
            SocialControls.Button(spriteBatch, skin, in unblock, UiButtonKind.Secondary, frame.Pointer.State(in unblock));
        }

        this.List.Draw(spriteBatch, skin, layout.List, frame.Pointer.Mouse, frame.Pointer.Down);
    }

    public void DrawText(SpriteBatch spriteBatch, NineSliceUiSkin skin, GameFontSet fonts, in SocialFrame frame, in RectangleF content)
    {
        BlockedLayout layout = BlockedLayout.For(in content);
        IReadOnlyList<string> blocked = frame.Snapshot.BlockedPlayersOrEmpty;
        RectangleF inner = SocialModalLayout.Inner(layout.ListCard);
        SocialControls.Line(
            spriteBatch, fonts.Ui, _header.Format("social.blocked.header", new TextArg("count", blocked.Count)), inner.X, inner.Y, inner.Width,
            UiPalette.TextPrimary);
        if (blocked.Count == 0)
        {
            SocialControls.Hint(spriteBatch, fonts.Ui, GameText.Get("social.empty.blocked"), layout.List);
        }

        UiRowList rows = this.List.Rows(layout.List, blocked.Count);
        for (int i = rows.Range.First; rows.TryGetRect(i, out RectangleF row); i++)
        {
            RectangleF unblock = BlockedLayout.Unblock(in row);
            float x = SocialRow.TextX(in row);
            float width = unblock.X - UiMetrics.Space2 - x;
            float y = row.Y + ((row.Height - (fonts.Ui.LineHeight * UiMetrics.BodyScale)) * 0.5f);
            SocialControls.Line(spriteBatch, fonts.Ui, blocked[i], x, y, width, UiPalette.TextPrimary);
            frame.Pointer.OfferCutText(
                blocked[i], fonts.Ui.MeasureString(blocked[i], TextLayoutOptions.Default, UiMetrics.BodyScale).Width, width, in row);
            UiButton.DrawLabel(spriteBatch, fonts.Ui, GameText.Get("social.blocked.unblock"), in unblock, frame.Pointer.State(in unblock), UiMetrics.CaptionScale);
        }

        RectangleF info = SocialModalLayout.Inner(layout.InfoCard);
        SocialControls.Line(spriteBatch, fonts.Ui, GameText.Get("social.blocked.info_title"), info.X, info.Y, info.Width, UiPalette.TextPrimary);
        SocialControls.Paragraph(
            spriteBatch, fonts.Ui, GameText.Get("social.blocked.info_body"), new RectangleF(info.X, info.Y + 24f, info.Width, info.Height - 24f), UiPalette.TextMuted);
    }
}
