// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;

namespace Carbon.Abstractions.Persistence;

/// <summary>A database holds the schema of another version, so the server does not start on it (ADR-119 D2).</summary>
public sealed class SchemaVersionException : Exception
{
    /// <summary>The process exit code of a host that refused its database; the desktop client knows it.</summary>
    public const int ExitCode = 4;

    /// <summary>Initializes a new instance of the <see cref="SchemaVersionException"/> class.</summary>
    public SchemaVersionException()
    {
    }

    /// <summary>Initializes a new instance of the <see cref="SchemaVersionException"/> class.</summary>
    /// <param name="message">The error message.</param>
    public SchemaVersionException(string message)
        : base(message)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="SchemaVersionException"/> class.</summary>
    /// <param name="message">The error message.</param>
    /// <param name="innerException">The cause.</param>
    public SchemaVersionException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="SchemaVersionException"/> class.</summary>
    /// <param name="database">Which database, as the start of a sentence, without a password.</param>
    /// <param name="found">Its schema version; <see langword="null"/> when it records none.</param>
    /// <param name="needed">The schema version of this build.</param>
    /// <param name="remedy">How to make a new one.</param>
    public SchemaVersionException(string database, long? found, int needed, string remedy)
        : base(string.Create(CultureInfo.InvariantCulture,
            $"{database} has {(found is null ? "no schema version (an older build made it)" : $"schema version {found}")} and this server needs version {needed}. Nothing in it was changed. To start anew, {remedy}."))
    {
    }
}
