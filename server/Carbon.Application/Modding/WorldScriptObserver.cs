// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Lifecycle;
using Carbon.Configuration.Modding.Scripting;
using Carbon.Configuration.Modding.Scripting.Model;
using Carbon.Configuration.Modding.Scripting.Ports;
using Carbon.Primitives.Random;

namespace Carbon.Application.Modding;

/// <summary>
/// Translates domain <see cref="WorldLifecycleEvent"/> notifications into <see cref="IScriptRuntime"/> rule
/// invocations outside the world lock (ADR-069).
/// </summary>
public sealed class WorldScriptObserver : IWorldLifecycleObserver
{
    private readonly IScriptRuntime _runtime;
    private readonly IScriptContext _context;
    private readonly Func<ulong> _getCurrentTick;
    private readonly ModScriptRolls _rolls;

    /// <summary>Initializes a new instance of the <see cref="WorldScriptObserver"/> class.</summary>
    public WorldScriptObserver(
        IScriptRuntime runtime,
        IScriptContext context,
        Func<ulong> getCurrentTick,
        ModScriptRolls rolls)
    {
        _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _getCurrentTick = getCurrentTick ?? throw new ArgumentNullException(nameof(getCurrentTick));
        _rolls = rolls ?? throw new ArgumentNullException(nameof(rolls));
    }

    /// <inheritdoc/>
    public void OnWorldEvent(in WorldLifecycleEvent worldEvent)
    {
        if (_runtime.RuleCount == 0)
        {
            return;
        }

        ScriptEventKind kind = worldEvent.Kind switch
        {
            WorldLifecycleEventKind.WorldStarted => ScriptEventKind.OnWorldStart,
            WorldLifecycleEventKind.PlayerJoined => ScriptEventKind.OnPlayerJoin,
            WorldLifecycleEventKind.MonsterKilled => ScriptEventKind.OnMonsterKilled,
            WorldLifecycleEventKind.NightStarted => ScriptEventKind.OnNightStart,
            WorldLifecycleEventKind.BloodMoonStarted => ScriptEventKind.OnBloodMoonStart,
            _ => ScriptEventKind.OnWorldStart,
        };

        ScriptEvent data = new(
            WorldId: worldEvent.WorldId,
            IsNight: worldEvent.IsNight,
            IsBloodMoon: worldEvent.IsBloodMoon,
            PlayerConnectionId: worldEvent.PlayerConnectionId,
            PlayerName: worldEvent.PlayerName,
            PlayerLevel: worldEvent.PlayerLevel,
            MonsterId: worldEvent.MonsterId);

        ulong tick = _getCurrentTick();
        DeterministicRandom rng = _rolls.CreateRandom(_rolls.KeyAt(tick), tick, worldEvent.PlayerConnectionId);
        _ = _runtime.ExecuteEvent(kind, in data, _context, ref rng);
    }
}
