// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.Configuration;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Menu;
using Carbon.Desktop.Tests.Fakes;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The forced language is the language of the start: what the player picks afterwards stays (ADR-023).</summary>
[Collection("GameText")]
public sealed class PickedLanguageTests : IDisposable
{
    public void Dispose() => _ = GameText.Initialize("en");

    [Fact]
    public void A_picked_language_stays_when_packs_change()
    {
        DesktopOptions options = new(TestMachine.Paths(), TestMachine.Resources) { View = new() { Language = "vi" } };
        _ = GameText.Initialize("en", options.View.Language);
        using MenuFlow flow = new MenuFlowBuilder { Options = options }.Build();
        _ = LanguagePreference.Take(flow.Files.Settings, "en");

        flow.Stage.Mods.ReloadLocalModAssets();

        GameText.Current.Language.Should().Be("en");
    }
}
