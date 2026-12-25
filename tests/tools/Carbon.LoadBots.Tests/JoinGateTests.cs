// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using FluentAssertions;
using Xunit;

namespace Carbon.LoadBots.Tests;

/// <summary>Bots that join together are all let through by the last one, and by no earlier one.</summary>
public sealed class JoinGateTests
{
    [Fact]
    public void Arrive_TheLastBot_LetsEveryoneThrough()
    {
        JoinGate gate = new(3);

        Task first = gate.Arrive();
        Task second = gate.Arrive();
        first.IsCompleted.Should().BeFalse();

        Task last = gate.Arrive();

        first.IsCompletedSuccessfully.Should().BeTrue();
        second.IsCompletedSuccessfully.Should().BeTrue();
        last.IsCompletedSuccessfully.Should().BeTrue();
    }

    [Fact]
    public void TryParse_JoinTogether_TakesNoValue()
    {
        LoadBotsOptions.TryParse(["--join-together", "--bots", "200"], out LoadBotsOptions options, out string error)
            .Should().BeTrue(error);

        options.JoinTogether.Should().BeTrue();
        options.Bots.Should().Be(200);
    }
}
