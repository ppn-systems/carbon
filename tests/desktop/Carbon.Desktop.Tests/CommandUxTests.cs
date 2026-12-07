// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Social;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Chat;
using Carbon.Desktop.Rendering.Atmospherics;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

[Collection("GameText")]
public sealed class CommandUxTests
{
    [Fact]
    public void CommandTreeEntry_TryParse_ExtractsVerbAliasesAndSyntax()
    {
        bool parsed = CommandTreeEntry.TryParse("zone|warp|/zone <worldId> [player]", out CommandTreeEntry entry);

        parsed.Should().BeTrue();
        entry.Name.Should().Be("zone");
        entry.Aliases.Should().Equal("warp");
        entry.Syntax.Should().Be("/zone <worldId> [player]");

        CommandTreeEntry.TryParse("seed", out CommandTreeEntry bare).Should().BeTrue();
        bare.Name.Should().Be("seed");
        bare.Aliases.Should().BeEmpty();
        bare.Syntax.Should().Be("/seed");

        CommandTreeEntry.TryParse(string.Empty, out _).Should().BeFalse();
        CommandTreeEntry.TryParse("|alias|/cmd", out _).Should().BeFalse();
    }

    [Fact]
    public void ChatHistoryBuffer_CapsAt50Entries_AndPreservesDraftOnDownNavigation()
    {
        ChatHistoryBuffer history = new();
        for (int i = 0; i < 60; i++)
        {
            history.Record($"/cmd {i}");
        }

        history.Count.Should().Be(ChatHistoryBuffer.MaxEntries);
        history[0].Should().Be("/cmd 10");
        history[^1].Should().Be("/cmd 59");

        history.TryStepPrevious("/unfinished", out string prev1).Should().BeTrue();
        prev1.Should().Be("/cmd 59");

        history.TryStepPrevious("/cmd 59", out string prev2).Should().BeTrue();
        prev2.Should().Be("/cmd 58");

        history.TryStepNext(out string forward1).Should().BeTrue();
        forward1.Should().Be("/cmd 59");

        history.TryStepNext(out string backToDraft).Should().BeTrue();
        backToDraft.Should().Be("/unfinished");
        history.IsNavigating.Should().BeFalse();
    }

    [Fact]
    public void CommandSuggestionProvider_SuggestsVerbsSubcommandsAndPlayers()
    {
        CommandTreeEntry[] serverCommands =
        [
            new("time", [], "/time <query|set|add|freeze> [value]"),
            new("tp", ["teleport"], "/tp [player] <x> <y>"),
            new("weather", [], "/weather <clear|rain|thunder>"),
            new("role", [], "/role <accountOrPlayer> <roleId>"),
        ];
        string[] players = ["Alice", "Bob"];
        List<CommandSuggestion> suggestions = [];

        CommandSuggestionProvider.Populate("/t", serverCommands, players, suggestions, out _);
        suggestions.ConvertAll(static s => s.Token).Should().Contain(["time", "tp"]);

        CommandSuggestionProvider.Populate("/time s", serverCommands, players, suggestions, out string syntax);
        syntax.Should().Be("/time <query|set|add|freeze> [value]");
        suggestions.ConvertAll(static s => s.Token).Should().Equal("set");

        CommandSuggestionProvider.Populate("/time set ", serverCommands, players, suggestions, out _);
        suggestions.ConvertAll(static s => s.Token).Should().Contain(["day", "noon", "midnight"]);

        CommandSuggestionProvider.Populate("/teleport B", serverCommands, players, suggestions, out _);
        suggestions.ConvertAll(static s => s.Token).Should().Equal("Bob");

        string applied = CommandSuggestionProvider.ApplySuggestion("/teleport B", suggestions[0]);
        applied.Should().Be("/teleport Bob ");
    }

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void CommandFeedbackFormatter_FormatsAllNonNoneCodesWithoutUnresolvedPlaceholders(string language)
    {
        ILocalizer previous = GameText.Current;
        Localizer localizer = new(LocaleCatalog.Load(LocaleCatalog.TryFindDirectory()!));
        _ = localizer.SetLanguage(language);
        GameText.Current = localizer;

        try
        {
            string[] sampleArgs = ["arg0", "arg1", "arg2", "arg3"];
            foreach (CommandFeedbackCode code in Enum.GetValues<CommandFeedbackCode>())
            {
                if (code == CommandFeedbackCode.None)
                {
                    continue;
                }

                string text = CommandFeedbackFormatter.Format(code, sampleArgs);
                text.Should().NotBeNullOrWhiteSpace($"code {code} must localize in {language}");
                text.Should().NotContain("{", $"code {code} in {language} left an unresolved placeholder: {text}");
                text.Should().NotStartWith("cmd.", $"code {code} in {language} fell back to raw key: {text}");
            }
        }
        finally
        {
            GameText.Current = previous;
        }
    }

    [Fact]
    public void Atmosphere_SyncWeather_OverridesRainAndTriggersThunderLightning()
    {
        Atmosphere atmo = new(12f, 600f, null);
        atmo.SyncWeather(WeatherKind.Thunder, 1f);
        atmo.Update(0.1f);

        atmo.Rain.Should().Be(1f);

        float maxFlash = 0f;
        for (int i = 0; i < 120; i++)
        {
            atmo.Animate(0.1f);
            if (atmo.LightningFlash > maxFlash)
            {
                maxFlash = atmo.LightningFlash;
            }
        }

        maxFlash.Should().BeGreaterThan(0.1f);
    }
}
