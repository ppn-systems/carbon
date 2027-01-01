// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the PC does when the system names no folder for the user's data: no files, but still a log.</summary>
public sealed class PcMachineTests
{
    [Fact]
    public void PlayerFolderIn_NoFolderOfTheSystem_IsRefused()
    {
        Action folder = static () => PcMachine.PlayerFolderIn(string.Empty);

        folder.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void LogFolderIn_NoFolderOfTheSystem_IsInTheTemporaryFolder() =>
        PcMachine.LogFolderIn(string.Empty).Should().Be(Path.Combine(Path.GetTempPath(), "Carbon", "logs"));

    [Fact]
    public void LogFolderIn_AFolderOfTheSystem_IsInThePlayersFolder() =>
        PcMachine.LogFolderIn("data").Should().Be(Path.Combine("data", "Carbon", "logs"));
}
