// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Diagnostics.CodeAnalysis;
using System.Threading.Tasks;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

// Recorded on the code before prompt 343 moved the order of a save into classes of its own.
public sealed partial class WorldSaveOrderTests
{
    public static TheoryData<string?, string> Overworld => new()
    {
        {
            null,
            """
                tower Alda 3
                trader 7
                hunt.upsert Alda
                hunt.delete Bren
                rows plots[-22,24] chunks[-1,0] characters[Alda Bren Cade] boards[Alda]
                rights.grant
                boards [Bren]
                codex Alda
                -- save 1: ok
                -- save 2: ok
                -- save 3: ok
                """
        },
        {
            "tower",
            """
                tower Alda 3 failed
                trader 7
                hunt.upsert Alda
                hunt.delete Bren
                rows plots[-22,24] chunks[-1,0] characters[Alda Bren Cade] boards[Alda]
                rights.grant
                boards [Bren]
                codex Alda
                -- save 1: ok
                tower Alda 3
                -- save 2: ok
                -- save 3: ok
                """
        },
        {
            "trader",
            """
                tower Alda 3
                trader 7 failed
                hunt.upsert Alda
                hunt.delete Bren
                rows plots[-22,24] chunks[-1,0] characters[Alda Bren Cade] boards[Alda]
                rights.grant
                boards [Bren]
                codex Alda
                -- save 1: IOException
                trader 7
                -- save 2: ok
                -- save 3: ok
                """
        },
        {
            "hunt",
            """
                tower Alda 3
                trader 7
                hunt.upsert Alda failed
                rows plots[-22,24] chunks[-1,0] characters[Bren Cade] boards[]
                rights.grant
                boards [Bren]
                codex Alda
                -- save 1: IOException
                hunt.upsert Alda
                hunt.delete Bren
                rows plots[] chunks[] characters[Alda] boards[Alda]
                -- save 2: ok
                -- save 3: ok
                """
        },
        {
            "rows",
            """
                tower Alda 3
                trader 7
                hunt.upsert Alda
                hunt.delete Bren
                rows plots[-22,24] chunks[-1,0] characters[Alda Bren Cade] boards[Alda] failed
                rights.grant
                boards [Bren]
                codex Alda
                -- save 1: IOException
                rows plots[-22,24] chunks[-1,0] characters[Alda Bren Cade] boards[Alda]
                -- save 2: ok
                -- save 3: ok
                """
        },
        {
            "rights",
            """
                tower Alda 3
                trader 7
                hunt.upsert Alda
                hunt.delete Bren
                rows plots[-22,24] chunks[-1,0] characters[Alda Bren Cade] boards[Alda]
                rights.grant failed
                boards [Bren]
                codex Alda
                -- save 1: IOException
                rights.grant
                -- save 2: ok
                -- save 3: ok
                """
        },
        {
            "boards",
            """
                tower Alda 3
                trader 7
                hunt.upsert Alda
                hunt.delete Bren
                rows plots[-22,24] chunks[-1,0] characters[Alda Bren Cade] boards[Alda]
                rights.grant
                boards [Bren] failed
                codex Alda
                -- save 1: IOException
                boards [Bren]
                -- save 2: ok
                -- save 3: ok
                """
        },
        {
            "codex",
            """
                tower Alda 3
                trader 7
                hunt.upsert Alda
                hunt.delete Bren
                rows plots[-22,24] chunks[-1,0] characters[Alda Bren Cade] boards[Alda]
                rights.grant
                boards [Bren]
                codex Alda failed
                -- save 1: ok
                codex Alda
                -- save 2: ok
                -- save 3: ok
                """
        },
    };

    public static TheoryData<string?, string> Rift => new()
    {
        {
            null,
            """
                tower Alda 3
                trader 7
                rift Alda
                hunt.upsert Alda
                hunt.delete Bren
                rows plots[] chunks[0,0] characters[Alda Bren] boards[Alda]
                rights.grant
                boards [Bren]
                codex Alda
                -- save 1: ok
                -- save 2: ok
                -- save 3: ok
                """
        },
        {
            "trader",
            """
                tower Alda 3
                trader 7 failed
                rift Alda
                hunt.upsert Alda
                hunt.delete Bren
                rows plots[] chunks[0,0] characters[Alda Bren] boards[Alda]
                rights.grant
                boards [Bren]
                codex Alda
                -- save 1: IOException
                trader 7
                -- save 2: ok
                -- save 3: ok
                """
        },
        {
            "rift",
            """
                tower Alda 3
                trader 7
                rift Alda failed
                hunt.upsert Alda
                hunt.delete Bren
                rows plots[] chunks[0,0] characters[Bren] boards[]
                rights.grant
                boards [Bren]
                codex Alda
                -- save 1: ok
                rift Alda
                rows plots[] chunks[] characters[Alda] boards[Alda]
                -- save 2: ok
                -- save 3: ok
                """
        },
        {
            "hunt",
            """
                tower Alda 3
                trader 7
                rift Alda
                hunt.upsert Alda failed
                rows plots[] chunks[0,0] characters[Bren] boards[]
                rights.grant
                boards [Bren]
                codex Alda
                -- save 1: IOException
                hunt.upsert Alda
                hunt.delete Bren
                rows plots[] chunks[] characters[Alda] boards[Alda]
                -- save 2: ok
                -- save 3: ok
                """
        },
        {
            "rows",
            """
                tower Alda 3
                trader 7
                rift Alda
                hunt.upsert Alda
                hunt.delete Bren
                rows plots[] chunks[0,0] characters[Alda Bren] boards[Alda] failed
                rights.grant
                boards [Bren]
                codex Alda
                -- save 1: IOException
                rows plots[] chunks[0,0] characters[Alda Bren] boards[Alda]
                -- save 2: ok
                -- save 3: ok
                """
        },
    };

    [Theory]
    [MemberData(nameof(Overworld))]
    public async Task Save_OfAnOverworld_WritesInOrderAndKeepsWhatAStoreRefused(string? failing, [NotNull] string expected)
    {
        string recorded = await RecordAsync(failing).ConfigureAwait(true);

        recorded.Should().Be(expected.ReplaceLineEndings("\n"));
    }

    [Fact]
    public async Task Save_WhoseHuntOfATraderIsRefused_KeepsTheBagsAndChunksBack()
    {
        string recorded = await RecordAsync("hunt", traded: true).ConfigureAwait(true);

        recorded.Should().Be(
            """
            tower Alda 3
            trader 7
            hunt.upsert Alda failed
            rows plots[-22,24] chunks[] characters[] boards[]
            rights.grant
            boards [Bren]
            codex Alda
            -- save 1: IOException
            hunt.upsert Alda
            hunt.delete Bren
            rows plots[] chunks[-1,0] characters[Alda Bren Cade] boards[Alda]
            -- save 2: ok
            -- save 3: ok
            """.ReplaceLineEndings("\n"));
    }

    [Theory]
    [MemberData(nameof(Rift))]
    public async Task Save_OfARiftWorld_WritesWhatARunEarnedBeforeTheBags(string? failing, [NotNull] string expected)
    {
        Scene scene = await Scene.RiftAsync().ConfigureAwait(true);
        scene.ChangeEverything(traded: false);

        string recorded = await scene.SaveThreeTimesAsync(failing).ConfigureAwait(true);

        recorded.Should().Be(expected.ReplaceLineEndings("\n"));
    }
}
