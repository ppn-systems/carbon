// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Social;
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
        float second = x + half + Gap;
        float rest = width - half - Gap;

        // Rows from the card's end: handing over and kicking, the party invite, then whisper and the rank change.
        float bottom = card.Bottom - UiMetrics.Space2 - Height;
        float middle = bottom - Gap - Height;
        float top = middle - Gap - Height;
        return new ChosenMemberActions(
            member.Online ? new RectangleF(x, top, half, Height) : default,
            rights.CanPromote || rights.CanDemote ? new RectangleF(second, top, rest, Height) : default,
            member.Online ? new RectangleF(x, middle, width, Height) : default,
            rights.CanTransfer ? new RectangleF(x, bottom, half, Height) : default,
            rights.CanKick ? new RectangleF(second, bottom, rest, Height) : default,
            rights.CanPromote);
    }
}
