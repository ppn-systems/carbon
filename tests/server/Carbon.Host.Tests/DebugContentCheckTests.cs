// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Configuration;
using Carbon.Runtime.Composition.Accounts;
using Carbon.Runtime.Composition.Steps;
using Carbon.Runtime.Configuration;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>The Debug overrides that only the gameplay content can judge.</summary>
public sealed class DebugContentCheckTests
{
    private static readonly Lazy<ServerGameConfig> s_content = new(static () =>
        ServerGameConfig.Load(GameConfigStore.Load(RepositoryPaths.ConfigDirectory, ContentStep.ServerOnlyDocuments).Catalog));

    [Theory]
    [InlineData("poisoned:1000:1;slowed:500:2")]
    [InlineData("v1;poisoned:1000:1:2")]
    [InlineData("")]
    public void Apply_KnownStatusEffects_Pass(string text)
    {
        Action check = () => Apply(new WorldDebugOverrides { StatusEffects = text });

        check.Should().NotThrow();
    }

    [Theory]
    [InlineData("poisned:1000:1")]
    [InlineData("v1;poisoned:1000:1:2;nothing:1000:1:1")]
    [InlineData("v1;poisoned:1000:1")]
    [InlineData("v2;poisoned:1000:1:2")]
    [InlineData("poisoned:0:1")]
    [InlineData("v1")]
    [InlineData(";")]
    public void Apply_AStatusEntryThatWouldBeSkipped_RefusesTheStart(string text)
    {
        Action check = () => Apply(new WorldDebugOverrides { StatusEffects = text });

        check.Should().Throw<InvalidOperationException>().WithMessage($"CARBON_DEBUG_STATUS_EFFECTS must be *'{text}'*");
    }

    [Fact]
    public void Apply_AnItemTheGameDoesNotHave_RefusesTheStart()
    {
        Action check = () => Apply(new WorldDebugOverrides { StarterItems = [new DebugStarterItem(3, 1, 0), new DebugStarterItem(999_999, 1, 0)] });

        check.Should().Throw<InvalidOperationException>().WithMessage("CARBON_DEBUG_STARTER_ITEMS must be *'999999'*");
    }

    private static void Apply(WorldDebugOverrides overrides) =>
        DebugContentCheck.Apply(overrides, s_content.Value.StatusEffects, s_content.Value.Economy.ItemRules);
}
