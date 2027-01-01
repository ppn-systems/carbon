// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Chat;

namespace Carbon.Runtime.Composition.Community;

/// <summary>The three parts of chat that players' packets reach.</summary>
internal sealed record ChatRequestPorts(IChatService Lines, IChatBlockRequests Blocks, IOfferAnswers Offers);
