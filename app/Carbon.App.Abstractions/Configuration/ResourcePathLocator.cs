// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;

namespace Carbon.App.Abstractions.Configuration;

/// <summary>
/// Walks application base and working directory ancestors to locate files or directories under <c>resources/</c>.
/// </summary>
public static class ResourcePathLocator
{
    /// <summary>The places the PC searched before the machine handed them in.</summary>
    public static ResourceRoots Machine() => new(AppContext.BaseDirectory, Directory.GetCurrentDirectory());
}
