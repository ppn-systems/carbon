// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Hud.Social.Tabs;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Social.Guilds;

namespace Carbon.Desktop.Hud.Social.Guild;

/// <summary>Inviting somebody by name, for a rank that may.</summary>
internal sealed class GuildInviteCard
{
    /// <summary>Sends the invite. The name stays until the server accepts it, so a wrong one can be corrected.</summary>
    public void Submit(ISocialSession social, SocialModalState state)
    {
        string target = state.InviteMemberInput.Text.Trim();
        if (target.Length > 0)
        {
            _ = social.GuildRequests.TryInvite(target);
        }
    }

    /// <summary>Takes a press on the name field, before the other fields lose the focus.</summary>
    public bool PressField(in SocialFrame frame, in GuildLayout layout, Vector2 mouse)
    {
        if (!layout.InviteInput.Contains(mouse))
        {
            return false;
        }

        frame.State.FocusInput(frame.State.InviteMemberInput);
        return true;
    }

    public bool Press(in SocialFrame frame, in GuildLayout layout, Vector2 mouse)
    {
        if (!layout.InviteButton.Contains(mouse))
        {
            return false;
        }

        this.Submit(frame.Social, frame.State);
        return true;
    }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in SocialFrame frame, in GuildLayout layout)
    {
        if (!GuildPermissions.CanInvite(frame.Snapshot.MyRank))
        {
            return;
        }

        TextFieldBuffer field = frame.State.InviteMemberInput;
        UiSurface.DrawCard(spriteBatch, skin, layout.InviteCard);
        RectangleF input = layout.InviteInput;
        UiTextField.Draw(spriteBatch, skin, input, field, frame.Pointer.Over(in input));
        RectangleF invite = layout.InviteButton;
        SocialControls.Button(spriteBatch, skin, in invite, UiButtonKind.Secondary, frame.Pointer.State(in invite, field.Text.Trim().Length > 0));
    }

    public void DrawText(SpriteBatch spriteBatch, NineSliceUiSkin skin, GameFontSet fonts, in SocialFrame frame, in GuildLayout layout)
    {
        if (!GuildPermissions.CanInvite(frame.Snapshot.MyRank))
        {
            return;
        }

        TextFieldBuffer field = frame.State.InviteMemberInput;
        UiTextField.DrawText(spriteBatch, skin, fonts.Ui, layout.InviteInput, field, GameText.Get("social.guild.invite_placeholder"));
        RectangleF invite = layout.InviteButton;
        UiButton.DrawLabel(
            spriteBatch, fonts.Ui, GameText.Get("social.guild.invite_btn"), in invite,
            frame.Pointer.State(in invite, field.Text.Trim().Length > 0), UiMetrics.CaptionScale);
    }
}
