// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Configuration.Modding.Scripting.Model;

/// <summary>Built-in sandboxed actions executable by mod scripts (ADR-069).</summary>
public enum ScriptActionKind : byte
{
    /// <summary>Broadcasts a server system notice to the world.</summary>
    Announce = 0,

    /// <summary>Sends a localized message back to the triggering player.</summary>
    Reply = 1,

    /// <summary>Grants an item stack (<see cref="ScriptAction.Target"/> code, <see cref="ScriptAction.Count"/>) to the triggering player.</summary>
    GrantItem = 2,

    /// <summary>Grants gold (<see cref="ScriptAction.Amount"/>) to the triggering player.</summary>
    GrantGold = 3,

    /// <summary>Grants character XP (<see cref="ScriptAction.Amount"/>) to the triggering player.</summary>
    GrantXp = 4,

    /// <summary>Applies a status effect (<see cref="ScriptAction.Target"/> key, <see cref="ScriptAction.DurationSeconds"/>, <see cref="ScriptAction.Level"/>).</summary>
    ApplyEffect = 5,

    /// <summary>Summons monsters (<see cref="ScriptAction.Target"/> id, <see cref="ScriptAction.Count"/>) near the triggering player.</summary>
    SummonMonster = 6,

    /// <summary>Changes world weather (<see cref="ScriptAction.Target"/>: <c>clear|rain|thunder</c>).</summary>
    SetWeather = 7,

    /// <summary>Toggles nocturnal world event (<see cref="ScriptAction.Target"/>: <c>bloodmoon|clear</c>).</summary>
    SetNightEvent = 8,
}
