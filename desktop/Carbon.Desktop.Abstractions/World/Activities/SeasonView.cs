// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common.Seasons;

namespace Carbon.Desktop.Abstractions.World.Activities;

/// <summary>The seasonal event as the server last told it (ADR-109). The client never derives it from its own clock.</summary>
/// <param name="Season">The running event.</param>
/// <param name="EndsAtUnixSeconds">When it ends; 0 when unknown.</param>
/// <param name="MessageKey">Locale key of the last exchange's answer, or <see langword="null"/>.</param>
/// <param name="Answer">Counts the exchange answers, so a window can tell a new one from one it has already left behind.</param>
public readonly record struct SeasonView(SeasonKind Season, long EndsAtUnixSeconds, string? MessageKey, int Answer = 0);
