// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Configuration.Modding.Scripting.Model;

/// <summary>One bounded action step inside a <see cref="ScriptRule"/>.</summary>
public sealed class ScriptAction
{
    /// <summary>Action type name (<c>announce</c>, <c>reply</c>, <c>grant_item</c>, <c>grant_gold</c>, <c>grant_xp</c>, <c>apply_effect</c>, <c>summon_monster</c>, <c>set_weather</c>, <c>set_night_event</c>).</summary>
    public string Type { get; set; } = string.Empty;

    /// <summary>Message text for <c>announce</c> or <c>reply</c>.</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>Target item code, monster ID, effect key, weather name, or event name.</summary>
    public string Target { get; set; } = string.Empty;

    /// <summary>Count for <c>grant_item</c> or <c>summon_monster</c>.</summary>
    public int Count { get; set; } = 1;

    /// <summary>Numeric amount for <c>grant_gold</c> or <c>grant_xp</c>.</summary>
    public int Amount { get; set; }

    /// <summary>Duration in seconds for <c>apply_effect</c>.</summary>
    public float DurationSeconds { get; set; } = 10f;

    /// <summary>Effect level for <c>apply_effect</c>.</summary>
    public int Level { get; set; } = 1;
}
