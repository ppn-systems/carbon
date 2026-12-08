// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Configuration.Modding;

/// <summary>Built-in sandboxed actions executable by mod scripts (ADR-069).</summary>
public enum ModScriptActionType : byte
{
    /// <summary>Broadcasts a server system notice to the world.</summary>
    Announce = 0,

    /// <summary>Sends a localized message back to the triggering player.</summary>
    Reply = 1,

    /// <summary>Grants an item stack (<see cref="ModScriptAction.Target"/> code, <see cref="ModScriptAction.Count"/>) to the triggering player.</summary>
    GrantItem = 2,

    /// <summary>Grants gold (<see cref="ModScriptAction.Amount"/>) to the triggering player.</summary>
    GrantGold = 3,

    /// <summary>Grants character XP (<see cref="ModScriptAction.Amount"/>) to the triggering player.</summary>
    GrantXp = 4,

    /// <summary>Applies a status effect (<see cref="ModScriptAction.Target"/> key, <see cref="ModScriptAction.DurationSeconds"/>, <see cref="ModScriptAction.Level"/>).</summary>
    ApplyEffect = 5,

    /// <summary>Summons monsters (<see cref="ModScriptAction.Target"/> id, <see cref="ModScriptAction.Count"/>) near the triggering player.</summary>
    SummonMonster = 6,

    /// <summary>Changes world weather (<see cref="ModScriptAction.Target"/>: <c>clear|rain|thunder</c>).</summary>
    SetWeather = 7,

    /// <summary>Toggles nocturnal world event (<see cref="ModScriptAction.Target"/>: <c>bloodmoon|clear</c>).</summary>
    SetNightEvent = 8,
}
