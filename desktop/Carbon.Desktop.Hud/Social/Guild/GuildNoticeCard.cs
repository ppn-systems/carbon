// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Social.Guilds;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Hud.Social.Tabs;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Social.Guilds;

namespace Carbon.Desktop.Hud.Social.Guild;

/// <summary>The guild's notice, and its editor for a rank that may change it.</summary>
internal sealed class GuildNoticeCard
{
    private const float TitleTop = 10f;

    private readonly NoticeLines _lines = new();

    /// <summary>Sends the edited notice; the editor stays open when it could not be sent.</summary>
    public void Save(ISocialSession social, SocialModalState state)
    {
        if (social.TryGuild(GuildAction.SetNotice, string.Empty, notice: state.NoticeInput.Text))
        {
            state.IsEditingNotice = false;
            state.BlurAllInputs();
        }
    }

    /// <summary>Takes a press on the editor or its button, before the other fields lose the focus.</summary>
    public bool Press(in SocialFrame frame, in GuildLayout layout, Vector2 mouse)
    {
        SocialModalState state = frame.State;
        if (!GuildPermissions.CanEditNotice(frame.Snapshot.MyRank))
        {
            return false;
        }

        if (state.IsEditingNotice && layout.NoticeInput.Contains(mouse))
        {
            state.FocusInput(state.NoticeInput);
            return true;
        }

        if (!layout.NoticeEdit.Contains(mouse))
        {
            return false;
        }

        if (state.IsEditingNotice)
        {
            this.Save(frame.Social, state);
        }
        else
        {
            state.IsEditingNotice = true;
            state.NoticeInput.SetText(frame.Snapshot.GuildNotice);
            state.FocusInput(state.NoticeInput);
        }

        return true;
    }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in SocialFrame frame, in GuildLayout layout)
    {
        SocialModalState state = frame.State;
        UiSurface.DrawCard(spriteBatch, skin, layout.NoticeCard);
        if (!GuildPermissions.CanEditNotice(frame.Snapshot.MyRank))
        {
            return;
        }

        RectangleF edit = layout.NoticeEdit;
        SocialControls.Button(spriteBatch, skin, in edit, state.IsEditingNotice ? UiButtonKind.Primary : UiButtonKind.Secondary, frame.Pointer.State(in edit));
        if (state.IsEditingNotice)
        {
            RectangleF input = layout.NoticeInput;
            UiTextField.Draw(spriteBatch, skin, input, state.NoticeInput, frame.Pointer.Over(in input));
        }
    }

    public void DrawText(SpriteBatch spriteBatch, NineSliceUiSkin skin, GameFontSet fonts, in SocialFrame frame, in GuildLayout layout)
    {
        SocialModalState state = frame.State;
        SocialSnapshot snapshot = frame.Snapshot;
        bool edits = GuildPermissions.CanEditNotice(snapshot.MyRank);
        RectangleF text = layout.NoticeText;
        SocialControls.Line(
            spriteBatch, fonts.Ui, GameText.Get("social.guild.notice_title"), text.X, layout.NoticeCard.Y + TitleTop,
            layout.NoticeEdit.X - UiMetrics.Space2 - text.X, UiPalette.TextPrimary);
        if (edits)
        {
            RectangleF edit = layout.NoticeEdit;
            UiButton.DrawLabel(
                spriteBatch, fonts.Ui, GameText.Get(state.IsEditingNotice ? "social.guild.notice_save" : "social.guild.notice_edit"), in edit,
                frame.Pointer.State(in edit), UiMetrics.CaptionScale);
        }

        if (edits && state.IsEditingNotice)
        {
            UiTextField.DrawText(spriteBatch, skin, fonts.Ui, layout.NoticeInput, state.NoticeInput, GameText.Get("social.guild.notice_placeholder"));
            return;
        }

        bool any = snapshot.GuildNotice.Length > 0;
        string notice = any ? snapshot.GuildNotice : GameText.Get("social.guild.notice_empty");
        if (_lines.Draw(spriteBatch, fonts.Ui, notice, in text, any ? UiPalette.TextPrimary : UiPalette.TextMuted))
        {
            frame.Pointer.OfferCutText(notice, 1f, 0f, layout.NoticeCard);
        }
    }
}
