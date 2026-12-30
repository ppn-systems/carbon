// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Configuration;
using Carbon.Configuration.Catalog;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Character.Attributes;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A shortfall is never told by colour alone (hud-ui rule 11).</summary>
public sealed class CharacterSheetCrossTests : IDisposable
{
    private readonly SubstituteWorldSession _session = new();
    private readonly SyncedProgressionConfig _progression = new();

    public CharacterSheetCrossTests()
    {
        byte[] bytes = File.ReadAllBytes(RepositoryPaths.ConfigFile("progression.json"));
        _ = _progression.Apply(new ConfigCatalog(1, [new ConfigCatalogEntry("progression", ConfigContentHash.Compute(bytes), 1, bytes)]));
        _session.Inner.Progression.Returns(_progression);
        _session.Inner.LocalPlayerPower.Returns(1_000_000UL);
    }

    public void Dispose() => ((IAsyncDisposable)_session).DisposeAsync().AsTask().GetAwaiter().GetResult();

    [Fact]
    public void APriceThatCannotBePaid_HasItsCross()
    {
        using BitmapFont font = PriceLineFitTests.Bake("en");
        CharacterSheetLayout layout = CharacterSheetLayout.For(1280, 720);
        AttributeList list = new();

        _session.Inner.LocalPlayerPotential.Returns(0UL);
        list.LackingMark(font, _session, 0, in layout).Should().NotBeNull();
        PotentialHeader.PaysForNothing(_session).Should().BeTrue();

        _session.Inner.LocalPlayerPotential.Returns(10_000_000UL);
        list.LackingMark(font, _session, 0, in layout).Should().BeNull();
        PotentialHeader.PaysForNothing(_session).Should().BeFalse();
    }
}
