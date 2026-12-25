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

    /// <summary>Creates the random source of one event or command, and counts the draw.</summary>
    /// <param name="key">The secret key of the tick, from <see cref="KeyAt"/>.</param>
    /// <param name="tick">The tick it happens on.</param>
    /// <param name="connectionId">The player it happens to, or <c>0</c>.</param>
    public DeterministicRandom CreateRandom(in GameplayKey key, ulong tick, ulong connectionId) =>
        key.CreateRandom(GameplayDomain.ModScript, tick, connectionId, (ulong)Interlocked.Increment(ref _drawn));

    /// <summary>Gets the secret key that keys the draws of <paramref name="tick"/>.</summary>
    public GameplayKey KeyAt(ulong tick) => _entropy.KeyAt(tick);
}
