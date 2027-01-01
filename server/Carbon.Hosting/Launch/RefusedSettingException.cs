// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Hosting.Launch;

/// <summary>A variable, argument or setting the operator wrote that the server does not take; the message is the whole refusal.</summary>
public sealed class RefusedSettingException : InvalidOperationException
{
    /// <summary>Initializes a new instance of the <see cref="RefusedSettingException"/> class.</summary>
    public RefusedSettingException()
    {
    }

    /// <summary>Initializes a new instance of the <see cref="RefusedSettingException"/> class.</summary>
    /// <param name="message">The sentence that stops the start.</param>
    public RefusedSettingException(string message)
        : base(message)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="RefusedSettingException"/> class.</summary>
    /// <param name="message">The sentence that stops the start.</param>
    /// <param name="innerException">The cause.</param>
    public RefusedSettingException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>The sentence of a variable: its name, what it may be and what stood there.</summary>
    internal static RefusedSettingException Of(string name, string expected, string stood) =>
        new($"{name} must be {expected}, not '{stood}'.");
}
