// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>A test that needs what Windows lacks: SIGTERM to another process, or a POSIX shell.</summary>
internal sealed class LinuxAndMacFactAttribute : FactAttribute
{
    public LinuxAndMacFactAttribute()
    {
        if (OperatingSystem.IsWindows())
        {
            this.Skip = "Windows has no SIGTERM to send to another process, and no POSIX shell.";
        }
    }
}
