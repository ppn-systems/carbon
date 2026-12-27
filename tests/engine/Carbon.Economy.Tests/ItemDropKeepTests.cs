// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Economy.Loot;
using Carbon.Primitives.Random;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

public sealed class ItemDropKeepTests
{
    [Theory]
    [InlineData(100, true)]
    [InlineData(0, false)]
    public void Draw_CertainAnswer_DrawsNothing(int keepPercent, bool kept)
    {
        DeterministicRandom random = new(7UL);
        DeterministicRandom untouched = new(7UL);

        ItemDropKeep.Draw(keepPercent, ref random).Should().Be(kept);

        random.NextULong().Should().Be(untouched.NextULong());
    }

    [Fact]
    public void Draw_PartialPercent_TakesOneDrawBelowIt()
    {
        DeterministicRandom random = new(7UL);
        DeterministicRandom twin = new(7UL);

        for (int i = 0; i < 100; i++)
        {
            ItemDropKeep.Draw(40, ref random).Should().Be(twin.NextInt(0, 100) < 40);
        }
    }

    [Fact]
    public void Draw_WithoutRules_KeepsAndDrawsNothing()
    {
        DeterministicRandom random = new(7UL);
        DeterministicRandom untouched = new(7UL);

        ItemDropKeep.Draw(null, 1, 99, isBoss: false, ref random).Should().BeTrue();

        random.NextULong().Should().Be(untouched.NextULong());
    }
}
