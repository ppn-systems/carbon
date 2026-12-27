// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Social.Guilds;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Social.Guild;

/// <summary>
/// What may be done with the chosen member and where each button stands, asked by their faces, labels and clicks alike. A
/// button that does not apply is empty, and nothing applies to oneself.
/// </summary>
internal readonly record struct ChosenMemberActions(
    RectangleF Whisper, RectangleF Rank, RectangleF Party, RectangleF Transfer, RectangleF Kick, bool Promotes)
{
    private const float Gap = 4f;
    private const float Height = 26f;

    public static ChosenMemberActions For(in RectangleF card, GuildMemberEntry member, GuildRank mine, bool self)
    {
        if (self)
        {
            return default;
        }

        GuildMemberRights rights = GuildMemberRights.Over(mine, member.Rank);
        float x = card.X + UiMetrics.CardInset;
        float width = card.Width - (UiMetrics.CardInset * 2f);
        float half = MathF.Floor((width - Gap) * 0.5f);

        // Rows from the card's end: handing over and kicking, the party invite, then whisper and the rank change.
        float bottom = card.Bottom - UiMetrics.Space2 - Height;
        float middle = bottom - Gap - Height;
        float top = middle - Gap - Height;
        bool ranks = rights.CanPromote || rights.CanDemote;
        RectangleF left = new(x, 0f, half, Height);
        RectangleF right = new(x + half + Gap, 0f, width - half - Gap, Height);
        RectangleF whole = new(x, 0f, width, Height);

        // A button alone in its row takes the whole row.
        return new ChosenMemberActions(
            At(member.Online, ranks ? left : whole, top),
            At(ranks, member.Online ? right : whole, top),
            At(member.Online, whole, middle),
            At(rights.CanTransfer, rights.CanKick ? left : whole, bottom),
            At(rights.CanKick, rights.CanTransfer ? right : whole, bottom),
            rights.CanPromote);
    }

    private static RectangleF At(bool applies, RectangleF column, float y) =>
        applies ? new RectangleF(column.X, y, column.Width, column.Height) : default;
}
