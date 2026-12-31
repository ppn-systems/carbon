// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Abstractions.World.Commerce.Trading;
using Carbon.Application.World;

namespace Carbon.Host.Tests;

/// <summary>A change on the bounty board is a command of the world: it is answered on a tick.</summary>
internal static class BountyRequests
{
    public static async Task<WorldBountyOutcome> AnswerAsync(AuthoritativeWorld world, ValueTask<WorldBountyOutcome> request)
    {
        Task<WorldBountyOutcome> pending = request.AsTask();
        while (!pending.IsCompleted)
        {
            world.StepFixedTick();
            await Task.Yield();
        }

        return await pending.ConfigureAwait(false);
    }
}
