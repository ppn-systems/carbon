// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.IO;
using System.Linq;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.LoadBots.Tests;

public sealed class WorkflowTests
{
    [Fact]
    public void LoadBotsWorkflow_RunsByHandAndWeeklyOnly()
    {
        string path = Path.Combine(RepositoryPaths.Root, ".github", "workflows", "load-bots.yml");

        string[] triggers = [.. File.ReadAllLines(path)
            .SkipWhile(line => line != "on:")
            .Skip(1)
            .TakeWhile(line => line.Length == 0 || line.StartsWith(' '))
            .Where(line => line.Length > 2 && line[0] == ' ' && line[1] == ' ' && line[2] != ' ')
            .Select(line => line.Trim().TrimEnd(':'))];

        triggers.Should().BeEquivalentTo(["workflow_dispatch", "schedule"], "a five-minute load run never gates a pull request");
    }
}
