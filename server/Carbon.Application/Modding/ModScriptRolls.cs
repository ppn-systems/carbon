// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using Carbon.Primitives.Random;

namespace Carbon.Application.Modding;

/// <summary>
/// The chance of mod script rules (ADR-026): a stream of the server's secret entropy, keyed for mods, so nothing a
/// client knows foretells a roll. Each draw counts, so two equal events of one tick roll apart. Thread-safe.
/// </summary>
public sealed class ModScriptRolls
{
    private readonly IGameplayEntropy _entropy;
    private long _drawn;

    /// <summary>Initializes a new instance of the <see cref="ModScriptRolls"/> class.</summary>
    public ModScriptRolls(IGameplayEntropy entropy) =>
        _entropy = entropy ?? throw new ArgumentNullException(nameof(entropy));

    /// <summary>Creates the random source of one event or command.</summary>
    /// <param name="tick">The tick it happens on.</param>
    /// <param name="connectionId">The player it happens to, or <c>0</c>.</param>
    public DeterministicRandom Next(ulong tick, ulong connectionId) =>
        _entropy.KeyAt(tick).CreateRandom(GameplayDomain.ModScript, tick, connectionId, (ulong)Interlocked.Increment(ref _drawn));
}
