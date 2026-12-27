// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Guilds;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Social.Guilds;

namespace Carbon.Desktop.Hud.Social.Guild;

/// <summary>What one's own rank may do in the guild, one line for each, as the server's rules say.</summary>
internal static class GuildOwnRights
{
    private const float Pitch = 15f;

    public static void Draw(SpriteBatch spriteBatch, BitmapFont font, GuildRank rank, int members, float x, float y, float width)
    {
        Line(spriteBatch, font, "social.guild.may.title", x, y, width, UiPalette.TextPrimary);
        if (GuildPermissions.CanInvite(rank))
        {
            Line(spriteBatch, font, "social.guild.may.invite", x, y += Pitch, width, UiPalette.TextMuted);
        }

        if (GuildPermissions.CanEditNotice(rank))
        {
            Line(spriteBatch, font, "social.guild.may.notice", x, y += Pitch, width, UiPalette.TextMuted);
        }

        if (GuildPermissions.CanKick(rank, GuildRank.Member))
        {
            Line(spriteBatch, font, "social.guild.may.kick", x, y += Pitch, width, UiPalette.TextMuted);
        }

        if (GuildPermissions.CanTransferLead(rank))
        {
            Line(spriteBatch, font, "social.guild.may.ranks", x, y += Pitch, width, UiPalette.TextMuted);
        }

        if (GuildMemberRights.Disbands(rank, members))
        {
            Line(spriteBatch, font, "social.guild.may.disband", x, y + Pitch, width, UiPalette.TextMuted);
        }
        else if (!GuildPermissions.CanInvite(rank))
        {
            Line(spriteBatch, font, "social.guild.may.member", x, y + Pitch, width, UiPalette.TextMuted);
        }
    }

    private static void Line(SpriteBatch spriteBatch, BitmapFont font, string key, float x, float y, float width, ColorRgba color) =>
        SocialControls.Line(spriteBatch, font, GameText.Get(key), x, y, width, color, UiMetrics.CaptionScale);
}
