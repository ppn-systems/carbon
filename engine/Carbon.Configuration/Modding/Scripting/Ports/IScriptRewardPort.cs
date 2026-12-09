// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Configuration.Modding.Scripting.Ports;

/// <summary>
/// Player reward and status capability port exposed to sandboxed mod script actions (ADR-069).
/// </summary>
public interface IScriptRewardPort
{
    /// <summary>Grants an item stack to the triggering player.</summary>
    void GrantItem(ulong playerConnectionId, string itemCode, int count);

    /// <summary>Grants gold to the triggering player.</summary>
    void GrantGold(ulong playerConnectionId, int amount);

    /// <summary>Grants experience points to the triggering player.</summary>
    void GrantXp(ulong playerConnectionId, int amount);

    /// <summary>Applies a timed status effect to the triggering player.</summary>
    void ApplyEffect(ulong playerConnectionId, string effectKey, float durationSeconds, int level);
}
