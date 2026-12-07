// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Social;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Chat;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Graphics.Batching.Common;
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

        CommandSuggestionProvider.Populate("/t", serverCommands, players, suggestions, out string verbHeader);
        verbHeader.Should().BeEmpty("the redundant top header bar stays hidden while picking a command verb");
        suggestions.ConvertAll(static s => s.Token).Should().Contain(["time", "tp"]);
        suggestions.Should().OnlyContain(s => !s.Hint.StartsWith("/" + s.Token + " ", StringComparison.OrdinalIgnoreCase));
        suggestions.Find(static s => s.Token == "tp").Hint.Should().Be("[player] <x> <y>");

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

    [Fact]
    public void SettingsModalWidget_SingleplayerOptions_ShowsAndHitsAllowCheatsToggle()
    {
        SettingsModalWidget widget = new();
        UiSettings settings = new();
        widget.SelectTab(SettingsPage.Options);

        RectangleF cheatsRect = SettingsModalWidget.GetLocalCheatsButtonRectForTesting(1280, 720);
        Vector2 cheatsCenter = new(cheatsRect.X + (cheatsRect.Width * 0.5f), cheatsRect.Y + (cheatsRect.Height * 0.5f));

        // Multiplayer/Title Screen Options keeps the compact 420px frame and must not respond to Allow Cheats.
        widget.HandleClick(cheatsCenter, settings, 1280, 720, isSingleplayer: false).Should().Be(SettingsModalAction.None);

        // Singleplayer Options expands cleanly to accommodate the Allow Cheats toggle and shifted Done button.
        widget.ContainsPoint(cheatsCenter, 1280, 720, isSingleplayer: true).Should().BeTrue();

        // First-time activation opens the Minecraft-style confirmation dialog before enabling cheats.
        widget.HandleClick(cheatsCenter, settings, 1280, 720, isSingleplayer: true, localCheatsEnabled: false, localCheatsUsed: false)
            .Should().Be(SettingsModalAction.SettingChanged);
        widget.IsConfirmingLocalCheats.Should().BeTrue();

        // Cancel or Escape dismisses the confirmation without enabling cheats.
        RectangleF cancelRect = SettingsModalWidget.GetCheatsConfirmCancelRectForTesting(1280, 720);
        Vector2 cancelCenter = new(cancelRect.X + (cancelRect.Width * 0.5f), cancelRect.Y + (cancelRect.Height * 0.5f));
        widget.HandleClick(cancelCenter, settings, 1280, 720, isSingleplayer: true, localCheatsEnabled: false, localCheatsUsed: false)
            .Should().Be(SettingsModalAction.SettingChanged);
        widget.IsConfirmingLocalCheats.Should().BeFalse();

        // Second click opens confirmation again; clicking Continue commits ToggleLocalCheats.
        _ = widget.HandleClick(cheatsCenter, settings, 1280, 720, isSingleplayer: true, localCheatsEnabled: false, localCheatsUsed: false);
        widget.IsConfirmingLocalCheats.Should().BeTrue();
        RectangleF acceptRect = SettingsModalWidget.GetCheatsConfirmAcceptRectForTesting(1280, 720);
        Vector2 acceptCenter = new(acceptRect.X + (acceptRect.Width * 0.5f), acceptRect.Y + (acceptRect.Height * 0.5f));
        widget.HandleClick(acceptCenter, settings, 1280, 720, isSingleplayer: true, localCheatsEnabled: false, localCheatsUsed: false)
            .Should().Be(SettingsModalAction.ToggleLocalCheats);
        widget.IsConfirmingLocalCheats.Should().BeFalse();

        // Once cheats have been activated at least once (localCheatsUsed: true), subsequent toggles apply directly without re-prompting.
        widget.HandleClick(cheatsCenter, settings, 1280, 720, isSingleplayer: true, localCheatsEnabled: false, localCheatsUsed: true)
            .Should().Be(SettingsModalAction.ToggleLocalCheats);
        widget.IsConfirmingLocalCheats.Should().BeFalse();

        RectangleF spDone = SettingsModalWidget.GetDoneButtonRectForTesting(1280, 720, controlsPage: false, isSingleplayer: true);
        Vector2 doneCenter = new(spDone.X + (spDone.Width * 0.5f), spDone.Y + (spDone.Height * 0.5f));
        widget.ContainsPoint(doneCenter, 1280, 720, isSingleplayer: true).Should().BeTrue();
        widget.HandleClick(doneCenter, settings, 1280, 720, isSingleplayer: true).Should().Be(SettingsModalAction.SettingChanged);
        widget.CurrentPage.Should().Be(SettingsPage.Menu);
    }

    [Fact]
    public void CommandSuggestionProvider_SuggestsMinecraftSelectorsAndRelativeCoordinates()
    {
        List<CommandTreeEntry> serverCommands =
        [
            ParseTree("tp||/tp [player] <x> <y> | /tp [player] <target>"),
            ParseTree("kill||/kill [player|monsters]"),
            ParseTree("heal||/heal [player]"),
        ];
        List<string> players = ["Alice", "Bob"];
        List<CommandSuggestion> suggestions = [];

        CommandSuggestionProvider.Populate("/heal @", serverCommands, players, suggestions, out _);
        suggestions.ConvertAll(s => s.Token).Should().Contain(["@s", "@p", "@a", "@r"]);

        CommandSuggestionProvider.Populate("/kill @e", serverCommands, players, suggestions, out _);
        suggestions.ConvertAll(s => s.Token).Should().Contain(["@e", "@e[type=monster]", "@e[type=monster,r=20]", "@e[type=!player]"]);

        CommandSuggestionProvider.Populate("/tp ~", serverCommands, players, suggestions, out _);
        suggestions.ConvertAll(s => s.Token).Should().Contain("~");

        CommandSuggestionProvider.Populate("/tp @a ~", serverCommands, players, suggestions, out _);
        suggestions.ConvertAll(s => s.Token).Should().Contain("~");

        CommandSuggestionProvider.Populate("/tp @a ~ ~", serverCommands, players, suggestions, out _);
        suggestions.ConvertAll(s => s.Token).Should().Contain("~");
    }

    [Fact]
    public void LocalChatCommandCatalog_StaysSynchronizedBetweenParserAndSuggestions()
    {
        foreach (LocalChatCommandSpec spec in LocalChatCommandCatalog.All)
        {
            ChatCommand parsed = ChatCommand.Parse($"/{spec.Verb} target extra", ChatChannel.Nearby, whisperTarget: null);
            parsed.Kind.Should().NotBe(ChatCommandKind.ServerCommand, $"/{spec.Verb} is registered as a local chat command");
            parsed.Kind.Should().NotBe(ChatCommandKind.Invalid, $"/{spec.Verb} with arguments should parse cleanly");
        }

        ChatCommand.Parse("/say Hello world", ChatChannel.Nearby, whisperTarget: null).Kind.Should().Be(ChatCommandKind.ServerCommand);
    }

    private static CommandTreeEntry ParseTree(string raw)
    {
        CommandTreeEntry.TryParse(raw, out CommandTreeEntry entry).Should().BeTrue();
        return entry;
    }
}
