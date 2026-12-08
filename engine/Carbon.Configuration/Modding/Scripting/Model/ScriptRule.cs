// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Configuration.Modding.Scripting.Model;

/// <summary>One event-driven behavior rule inside a <see cref="ScriptDocument"/>.</summary>
public sealed class ScriptRule
{
    /// <summary>Rule identifier within the mod.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Event name (<c>on_world_start</c>, <c>on_player_join</c>, <c>on_command</c>, <c>on_monster_killed</c>, <c>on_night_start</c>, <c>on_blood_moon_start</c>).</summary>
    public string Event { get; set; } = string.Empty;

    /// <summary>Slash command name (without leading slash) when <see cref="Event"/> is <c>on_command</c>.</summary>
    public string Command { get; set; } = string.Empty;

    /// <summary>Command description shown in help/command trees.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>Optional RBAC permission node required for <c>on_command</c> rules (defaults to open to all players).</summary>
    public string RequiredPermission { get; set; } = string.Empty;

    /// <summary>Optional guard conditions evaluated before running <see cref="Actions"/>.</summary>
    public ScriptCondition? Condition { get; set; }

    /// <summary>Ordered actions executed when <see cref="Condition"/> passes.</summary>
    public List<ScriptAction> Actions { get; set; } = [];
}
