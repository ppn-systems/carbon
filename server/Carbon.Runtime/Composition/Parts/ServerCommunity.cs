// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.Achievements;
using Carbon.Application.Auction;
using Carbon.Application.Chat;
using Carbon.Application.Chat.Moderation;
using Carbon.Application.Mail;
using Carbon.Application.Parties;
using Carbon.Application.Social;

namespace Carbon.Runtime.Composition.Parts;

/// <summary>The services around the worlds. Closing it closes friends and guilds.</summary>
internal sealed record ServerCommunity : IDisposable
{
    public required ChatParts Chat { get; init; }

    public required ChatEvidenceLog Evidence { get; init; }

    public required ChatRouter Router { get; init; }

    public required SocialParts Social { get; init; }

    public required AchievementLedger Achievements { get; init; }

    public required PartyParts Party { get; init; }

    public required AuctionService Auction { get; init; }

    public required MailService Mail { get; init; }

    public required ServerModding Modding { get; init; }

    public void Dispose() => this.Social.Dispose();
}
