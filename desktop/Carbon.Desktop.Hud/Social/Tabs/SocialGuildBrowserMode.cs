// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Social.Tabs;

/// <summary>Sub-view when opening the Guild tab while not belonging to any guild (ADR-066).</summary>
public enum SocialGuildBrowserMode : byte
{
    /// <summary>Searchable guild directory and leaderboard (BXH) with join applications.</summary>
    Directory = 0,

    /// <summary>In-modal guild creation form.</summary>
    Create = 1,
}
