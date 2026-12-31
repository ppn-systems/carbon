// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Parties;

namespace Carbon.Abstractions.Social.Parties;

/// <summary>A party roster as one member sees it; no members means no party.</summary>
public sealed record PartyStatusView(PartyMemberWire[] Members, byte LeaderIndex, byte SelfIndex);
