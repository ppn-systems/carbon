// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using FluentAssertions;
using Xunit;

namespace Carbon.LoadBots.Tests;

public sealed class HostProcessTests
{
    [Fact]
    public void StartInfo_TellsTheHostToLeaveWithTheTool()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory("carbon-load-test-");
        try
        {
            ProcessStartInfo start = HostProcess.StartInfo(directory.FullName, warmupSeconds: 60, tcpPort: 1234);

            start.Environment["CARBON_PARENT_PID"].Should().Be(Environment.ProcessId.ToString(CultureInfo.InvariantCulture));
            start.Environment["CARBON_MAX_REGISTRATIONS_PER_ADDRESS"].Should().Be("0", "every bot has the same address");
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
