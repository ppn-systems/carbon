// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Configuration.Modding;

/// <summary>
/// Server execution port allowing sandboxed <see cref="ModScriptRuntime"/> actions to safely interact with the game world
/// without dynamic C# reflection or unsafe host access (ADR-069).
/// </summary>
public interface IModScriptContext
{
    /// <summary>Broadcasts a server notice to players in <paramref name="worldId"/>.</summary>
    void Announce(string worldId, string message);

    /// <summary>Replies directly to the triggering player.</summary>
    void Reply(ulong playerConnectionId, string message);

    /// <summary>Grants an item stack to the triggering player.</summary>
    void GrantItem(ulong playerConnectionId, string itemCode, int count);

    /// <summary>Grants gold to the triggering player.</summary>
    void GrantGold(ulong playerConnectionId, int amount);

    /// <summary>Grants experience points to the triggering player.</summary>
    void GrantXp(ulong playerConnectionId, int amount);

    /// <summary>Applies a timed status effect to the triggering player.</summary>
    void ApplyEffect(ulong playerConnectionId, string effectKey, float durationSeconds, int level);

    /// <summary>Summons monsters near the triggering player.</summary>
    void SummonMonster(string worldId, ulong nearConnectionId, string monsterId, int count);

    /// <summary>Updates world weather (<c>clear|rain|thunder</c>).</summary>
    void SetWeather(string worldId, string weather);

    /// <summary>Triggers or clears a night world event (<c>bloodmoon|clear</c>).</summary>
    void SetNightEvent(string worldId, string eventName);
}
