// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Primitives.Random;

namespace Carbon.Infrastructure.Configuration;

/// <summary>What gameplay rolls are keyed with (ADR-026).</summary>
public sealed record GameplayEntropySettings
{
    /// <summary>
    /// Gets the injected gameplay secret, for tests and replays; <see langword="null"/> is the one kept in the database.
    /// </summary>
    public GameplayKey? Secret { get; init; }

    /// <summary>Gets the injected per-boot salt, for replays; <see langword="null"/> is a fresh one on every start.</summary>
    public ulong? BootSalt { get; init; }

    /// <summary>Gets the key rotation period in seconds of server time.</summary>
    public required int EpochSeconds { get; init; }

    /// <summary>Everything but what is secret.</summary>
    public override string ToString() => $"{nameof(GameplayEntropySettings)} {{ EpochSeconds = {this.EpochSeconds} }}";
}
