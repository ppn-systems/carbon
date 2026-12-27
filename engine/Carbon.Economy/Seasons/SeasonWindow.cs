// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common.Seasons;

namespace Carbon.Economy.Seasons;

/// <summary>One event window: it runs from <paramref name="StartUnix"/> up to, not including, <paramref name="EndUnix"/>.</summary>
public readonly record struct SeasonWindow(SeasonKind Season, long StartUnix, long EndUnix);
