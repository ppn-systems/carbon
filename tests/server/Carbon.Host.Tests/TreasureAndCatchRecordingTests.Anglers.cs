// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using System.Text;
using System.Threading.Tasks;
using Xunit;
using static Carbon.Testing.TestWorld;

namespace Carbon.Host.Tests;

public sealed partial class TreasureAndCatchRecordingTests
{
    /// <summary>
    /// A cast with somebody looking on, every message to either connection but the periodic ones. What the angler is sent
    /// was recorded before others saw a cast (ADR-153) and stays; the lines to the onlooker are what that added.
    /// </summary>
    [Theory]
    [InlineData("caught")]
    [InlineData("reel_early")]
    [InlineData("let_go")]
    [InlineData("hit")]
    [InlineData("move")]
    public async Task Casts_WithSomebodyLookingOn_AreThoseRecorded(string end)
    {
        StringBuilder text = new();
        Scene s = new(text, partner: true);
        s.Note($"cast {s.Cast()}");
        await s.StepAsync(5, "waiting").ConfigureAwait(true);
        switch (end)
        {
            case "caught":
                await s.StepToBiteAsync().ConfigureAwait(true);
                s.Note($"reel {s.World.TryFishingReel(Conn)}");
                await s.LandAsync().ConfigureAwait(true);
                break;
            case "reel_early":
                s.Note($"reel {s.World.TryFishingReel(Conn)}");
                break;
            case "let_go":
                await s.StepToBiteAsync().ConfigureAwait(true);
                await s.StepAsync(50, "the window").ConfigureAwait(true);
                break;
            case "hit":
                s.SetHealth(99f);
                break;
            default:
                s.Move(s.Stand + new Vector2(0f, 8f));
                break;
        }

        await s.StepAsync(1, "ended").ConfigureAwait(true);
        await s.StepAsync(TickRate, "after").ConfigureAwait(true);
        Verify($"onlooker-{end}", text);
    }
}
