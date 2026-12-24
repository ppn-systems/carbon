// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Abstractions.Singleplayer;

/// <summary>The local server refused the world's database: another version of the game made it (ADR-119).</summary>
public sealed class LocalWorldOutdatedException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="LocalWorldOutdatedException"/> class.</summary>
    public LocalWorldOutdatedException()
        : base("Another version of the game made this world.")
    {
    }

    /// <summary>Initializes a new instance of the <see cref="LocalWorldOutdatedException"/> class.</summary>
    /// <param name="message">The error message.</param>
    public LocalWorldOutdatedException(string message)
        : base(message)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="LocalWorldOutdatedException"/> class.</summary>
    /// <param name="message">The error message.</param>
    /// <param name="innerException">The cause.</param>
    public LocalWorldOutdatedException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
