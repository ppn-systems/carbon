// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Configuration.Modding.Scripting.Ports;

/// <summary>
/// World control capability port allowing sandboxed mod scripts to summon creatures or adjust weather/night events
/// (ADR-069).
/// </summary>
public interface IScriptWorldControlPort
{
    /// <summary>Summons monsters near the triggering player.</summary>
    void SummonMonster(string worldId, ulong nearConnectionId, string monsterId, int count);

    /// <summary>Updates world weather (<c>clear|rain|thunder</c>).</summary>
    void SetWeather(string worldId, string weather);

    /// <summary>Triggers or clears a night world event (<c>bloodmoon|clear</c>).</summary>
    void SetNightEvent(string worldId, string eventName);
}
