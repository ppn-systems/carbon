// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World;
using Carbon.Configuration.Modding;
using Carbon.Primitives.Random;

namespace Carbon.Application.Modding;

/// <summary>
/// Translates domain <see cref="WorldLifecycleEvent"/> notifications into <see cref="IModScriptRuntime"/> rule
/// invocations outside the world lock (ADR-069).
/// </summary>
public sealed class ModScriptWorldEventAdapter : IWorldLifecycleObserver
{
    private readonly IModScriptRuntime _runtime;
    private readonly IModScriptContext _context;
    private readonly Func<ulong> _getCurrentTick;
    private readonly ulong _worldSeed;

    /// <summary>Initializes a new instance of the <see cref="ModScriptWorldEventAdapter"/> class.</summary>
    public ModScriptWorldEventAdapter(
        IModScriptRuntime runtime,
        IModScriptContext context,
        Func<ulong> getCurrentTick,
        ulong worldSeed)
    {
        _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _getCurrentTick = getCurrentTick ?? throw new ArgumentNullException(nameof(getCurrentTick));
        _worldSeed = worldSeed;
    }

    /// <inheritdoc/>
    public void OnWorldEvent(in WorldLifecycleEvent worldEvent)
    {
        if (_runtime.RuleCount == 0)
        {
            return;
        }

        ModScriptEventKind kind = worldEvent.Kind switch
        {
            WorldLifecycleEventKind.WorldStarted => ModScriptEventKind.OnWorldStart,
            WorldLifecycleEventKind.PlayerJoined => ModScriptEventKind.OnPlayerJoin,
            WorldLifecycleEventKind.MonsterKilled => ModScriptEventKind.OnMonsterKilled,
            WorldLifecycleEventKind.NightStarted => ModScriptEventKind.OnNightStart,
            WorldLifecycleEventKind.BloodMoonStarted => ModScriptEventKind.OnBloodMoonStart,
            _ => ModScriptEventKind.OnWorldStart,
        };

        ModScriptEventData data = new(
            WorldId: worldEvent.WorldId,
            IsNight: worldEvent.IsNight,
            IsBloodMoon: worldEvent.IsBloodMoon,
            PlayerConnectionId: worldEvent.PlayerConnectionId,
            PlayerName: worldEvent.PlayerName,
            PlayerLevel: worldEvent.PlayerLevel,
            MonsterId: worldEvent.MonsterId);

        ulong seed = _getCurrentTick() ^ _worldSeed ^ worldEvent.PlayerConnectionId ^ (ulong)worldEvent.Kind;
        DeterministicRandom rng = new(seed == 0UL ? 1UL : seed);
        _ = _runtime.ExecuteEvent(kind, in data, _context, ref rng);
    }
}
