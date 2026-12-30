// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Social.Notices;

namespace Carbon.Application.Chat.Notices;

/// <summary>One offer a player can still answer.</summary>
internal sealed record ChatOffer(ulong ConnectionId, SystemNoticeKind Kind, DateTimeOffset ExpiresAt, Action<bool> OnAnswer);
