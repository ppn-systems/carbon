// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.World.Exploration;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The dread of the underworld (prompt 477).</summary>
public sealed class DreadTests
{
    private static readonly DreadSurroundings s_deepAndDark = new(true, 500f, 0f, false, false, false);

    [Fact]
    public void After_OutsideTheUnderworld_IsGoneAtOnce()
    {
        Dread frightened = new(0.8f, 100f);

        Dread above = frightened.After(s_deepAndDark with { Underworld = false }, 0.1f);

        Assert.Equal(0f, above.Level);
        Assert.Equal(0f, above.Quiet);
    }

    [Fact]
    public void After_FarFromAWayUp_RisesSlowlyToItsHeight()
    {
        Dread soon = default(Dread).After(s_deepAndDark, 1f);
        Dread late = Pass(default, s_deepAndDark, 600);

        Assert.InRange(soon.Level, 0.001f, 0.02f);
        Assert.Equal(1f, late.Level, 0.001f);
    }

    [Fact]
    public void After_NearerAWayUp_ComesToRestLower()
    {
        float near = Pass(default, s_deepAndDark with { AscentTiles = 30f }, 600).Level;
        float far = Pass(default, s_deepAndDark with { AscentTiles = 200f }, 600).Level;

        Assert.True(near < far - 0.2f, $"{near} against {far}");
    }

    [Theory]
    [InlineData(4f, false, false)]
    [InlineData(500f, true, false)]
    [InlineData(500f, false, true)]
    public void After_AtAWayUpAFireOrByOthers_FallsFast(float ascentTiles, bool byFire, bool company)
    {
        DreadSurroundings relief = s_deepAndDark with { AscentTiles = ascentTiles, ByFire = byFire, Company = company };

        Dread relieved = Pass(new Dread(1f, Dread.LongQuiet), relief, 8);

        Assert.True(relieved.Level <= 0.5f, $"{relieved.Level}");
    }

    [Fact]
    public void After_InAFight_IsHeldAndTheQuietEnds()
    {
        Dread held = Pass(new Dread(0.6f, 100f), s_deepAndDark with { InFight = true, AscentTiles = 0f }, 60);

        Assert.Equal(0.6f, held.Level);
        Assert.Equal(0f, held.Quiet);
    }

    [Fact]
    public void After_SomethingHappening_BeginsTheQuietAnew()
    {
        Dread stirred = new Dread(0.5f, 200f).After(s_deepAndDark with { Happened = true }, 0.1f);

        Assert.Equal(0f, stirred.Quiet);
    }

    private static Dread Pass(Dread dread, DreadSurroundings around, int seconds)
    {
        for (int second = 0; second < seconds; second++)
        {
            dread = dread.After(in around, 1f);
        }

        return dread;
    }
}
