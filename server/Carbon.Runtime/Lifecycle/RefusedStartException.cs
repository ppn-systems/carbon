// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Runtime.Lifecycle;

/// <summary>A start step will not go on: one sentence for standard error and the code the host ends with.</summary>
public sealed class RefusedStartException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="RefusedStartException"/> class.</summary>
    public RefusedStartException()
        : this(ServerExitCode.Faulted, "The start was refused.")
    {
    }

    /// <summary>Initializes a new instance of the <see cref="RefusedStartException"/> class.</summary>
    /// <param name="message">The sentence.</param>
    public RefusedStartException(string message)
        : this(ServerExitCode.Refused, message)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="RefusedStartException"/> class.</summary>
    /// <param name="message">The sentence.</param>
    /// <param name="innerException">The cause.</param>
    public RefusedStartException(string message, Exception innerException)
        : this(ServerExitCode.Refused, message, innerException)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="RefusedStartException"/> class.</summary>
    /// <param name="code">The code the host ends with.</param>
    /// <param name="message">The sentence.</param>
    /// <param name="innerException">The cause, when there is one.</param>
    internal RefusedStartException(ServerExitCode code, string message, Exception? innerException = null)
        : base(message.ReplaceLineEndings(" "), innerException) => this.Code = code;

    /// <summary>Gets the code the host ends with.</summary>
    public ServerExitCode Code { get; }
}
