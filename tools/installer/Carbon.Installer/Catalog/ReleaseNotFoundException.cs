// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Installer.Catalog;

/// <summary>Thrown when no installable Windows release package is available.</summary>
public sealed class ReleaseNotFoundException : Exception
{
    /// <summary>Initializes a new <see cref="ReleaseNotFoundException"/>.</summary>
    public ReleaseNotFoundException(string message)
        : base(message)
    {
    }
}
