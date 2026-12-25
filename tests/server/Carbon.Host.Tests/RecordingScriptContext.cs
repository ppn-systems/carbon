// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Configuration.Modding.Scripting.Ports;

namespace Carbon.Host.Tests;

/// <summary>Keeps what the rules of a script did.</summary>
internal sealed class RecordingScriptContext : IScriptContext
{
    public List<(ulong Connection, string Message)> Replies { get; } = [];

    public int Gold { get; private set; }

    public void Announce(string worldId, string message)
    {
    }

    public void Reply(ulong playerConnectionId, string message) => this.Replies.Add((playerConnectionId, message));

    public void GrantItem(ulong playerConnectionId, string itemCode, int count)
    {
    }

    public void GrantGold(ulong playerConnectionId, int amount) => this.Gold += amount;

    public void GrantXp(ulong playerConnectionId, int amount)
    {
    }

    public void ApplyEffect(ulong playerConnectionId, string effectKey, float durationSeconds, int level)
    {
    }

    public void SummonMonster(string worldId, ulong nearConnectionId, string monsterId, int count)
    {
    }

    public void SetWeather(string worldId, string weather)
    {
    }

    public void SetNightEvent(string worldId, string eventName)
    {
    }
}
