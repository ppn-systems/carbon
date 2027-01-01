// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using Carbon.Contracts.Config.Documents.S2C;
using Carbon.Economy;
using Carbon.Runtime.Composition.Steps;
using Carbon.Runtime.Configuration;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>What the server keeps to itself is not named to a client.</summary>
public sealed class ServerOnlyManifestTests
{
    [Fact]
    public void Manifest_ForAClient_DoesNotNameTheChancesOfRareFinds()
    {
        GameConfigStore config = GameConfigStore.Load(GameEconomy.FindConfigDirectory(System.AppContext.BaseDirectory)!, ContentStep.ServerOnlyDocuments);

        using ConfigManifestChangedEvent manifest = config.CreateManifest();

        manifest.Documents.Select(static d => d.Name).Should().NotContain(["props", "village_chests"]);
    }
}
