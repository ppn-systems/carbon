// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.Social;

/// <summary>A party roster as one member sees it; empty arrays mean no party.</summary>
public sealed record PartyStatusView(string[] Names, bool[] Online, byte LeaderIndex, byte SelfIndex);
