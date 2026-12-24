// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Abstractions.Singleplayer;

/// <summary>The local world is open in another host, so it can be neither started nor deleted.</summary>
public sealed class LocalWorldInUseException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="LocalWorldInUseException"/> class.</summary>
    public LocalWorldInUseException()
        : base("The local world is already open.")
    {
    }

    /// <summary>Initializes a new instance of the <see cref="LocalWorldInUseException"/> class.</summary>
    /// <param name="message">What happened.</param>
    public LocalWorldInUseException(string message)
        : base(message)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="LocalWorldInUseException"/> class.</summary>
    /// <param name="message">What happened.</param>
    /// <param name="innerException">The cause.</param>
    public LocalWorldInUseException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
