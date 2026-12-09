// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Configuration.Modding.Scripting.Model;

/// <summary>Lifecycle events raised to declarative mod script rules (ADR-069).</summary>
public enum ScriptEventKind : byte
{
    /// <summary>Fired once when an authoritative world initializes.</summary>
    OnWorldStart = 0,

    /// <summary>Fired when a player enters a world.</summary>
    OnPlayerJoin = 1,

    /// <summary>Fired when a player runs a mod-registered slash command (<c>/&lt;command&gt;</c>).</summary>
    OnCommand = 2,

    /// <summary>Fired when a player kills a monster.</summary>
    OnMonsterKilled = 3,

    /// <summary>Fired when night falls (<c>19:00</c>).</summary>
    OnNightStart = 4,

    /// <summary>Fired when a Blood Moon activates at nightfall.</summary>
    OnBloodMoonStart = 5,
}
