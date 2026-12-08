// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Configuration.Modding.Scripting.Model;

/// <summary>Optional condition predicate gating a <see cref="ScriptRule"/>.</summary>
public sealed class ScriptCondition
{
    /// <summary>Minimum triggering player level (0 = no check).</summary>
    public int MinLevel { get; set; }

    /// <summary>Required world zone ID (empty = any world).</summary>
    public string WorldId { get; set; } = string.Empty;

    /// <summary>Optional night-window gate (<c>true</c> = night only, <c>false</c> = day only).</summary>
    public bool? IsNight { get; set; }

    /// <summary>Optional active Blood Moon gate.</summary>
    public bool? IsBloodMoon { get; set; }

    /// <summary>Required killed monster ID for <c>on_monster_killed</c> rules.</summary>
    public string MonsterId { get; set; } = string.Empty;

    /// <summary>Execution probability in <c>[0, 1]</c> (defaults to <c>1</c>).</summary>
    public float Chance { get; set; } = 1f;
}
