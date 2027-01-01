// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Runtime.Configuration.Reload;

/// <summary>The answer of <see cref="GameConfigStore.Reload"/>: the files were taken over, or refused and nothing changed.</summary>
/// <param name="Change">What changed; after a refusal, nothing, at the version that stays.</param>
/// <param name="Refusal">Why the files were refused, or <see langword="null"/> when they were taken.</param>
/// <param name="Faults">
/// Errors raised while the prepared parts were swapped in or announced. They are faults of the program, not of a file.
/// </param>
public sealed record ConfigReloadOutcome(ConfigManifestChange Change, ConfigReloadRefusal? Refusal, IReadOnlyList<Exception> Faults)
{
    /// <summary>Gets a value indicating whether the files on disk are the ones the server now runs.</summary>
    public bool IsTaken => this.Refusal is null;
}
