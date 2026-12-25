// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Abstractions.Security;

/// <summary>
/// What an account keeps to check its password with (ADR-131): one value that carries everything the check needs, its cost
/// included. Only <see cref="IPasswordHasher"/> makes one and reads one; everybody else passes it on and compares it.
/// </summary>
public sealed class PasswordVerifier : IEquatable<PasswordVerifier>
{
    /// <summary>Initializes a new instance of the <see cref="PasswordVerifier"/> class.</summary>
    /// <param name="stored">The text a store keeps. Any text is accepted here; a damaged one opens nothing.</param>
    public PasswordVerifier(string stored) => this.Stored = stored ?? throw new ArgumentNullException(nameof(stored));

    /// <summary>Gets the text a store writes and reads. Nothing but a store and the hasher has a use for it.</summary>
    public string Stored { get; }

    /// <inheritdoc/>
    public bool Equals(PasswordVerifier? other) => other is not null && string.Equals(this.Stored, other.Stored, StringComparison.Ordinal);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => this.Equals(obj as PasswordVerifier);

    /// <inheritdoc/>
    public override int GetHashCode() => this.Stored.GetHashCode(StringComparison.Ordinal);

    /// <summary>Says what it is and nothing of what it holds, so that it cannot reach a log.</summary>
    public override string ToString() => "PasswordVerifier(hidden)";
}
