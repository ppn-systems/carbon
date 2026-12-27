// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World;
using Carbon.Application.World.Commands;
using Carbon.Contracts.Common;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Carbon.Host.Tests;

/// <summary>A queued command allocates what its handler's completion and its place in the connection's count need.</summary>
public sealed class CommandQueueAllocationTests(ITestOutputHelper output)
{
    private const int Commands = 1_000;
    private const long BytesPerCommand = 136L;

    [Fact]
    public void SubmitAndDrain_SteadyState_StaysWithinItsBudget()
    {
        WorldCommandQueue queue = new();
        WorldMutationOutcome done = new(OpStatus.Ok, 0);

        AllocationResult result = AllocationProbe.Measure(Commands, Commands, i =>
        {
#pragma warning disable CA2012
            _ = queue.SubmitAsync(WorldCommandKind.SortInventory, 7UL, 0);
#pragma warning restore CA2012
            queue.Drain(command => done);
        });

        output.WriteLine(result.ToString());
        result.Bytes.Should().BeLessThanOrEqualTo(Commands * BytesPerCommand, $"a command allocates no more than before the shared queue ({result})");
    }
}
