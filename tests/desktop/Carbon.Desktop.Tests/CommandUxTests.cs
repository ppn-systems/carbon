// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Tests.Fakes;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.Commands;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Chat;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Biomes;
using Carbon.Maps.Landmarks;
using Carbon.Graphics.Windowing.Input;
using FluentAssertions;
using NSubstitute;
using Xunit;
using Carbon.Desktop.Hud.Settings;
using Carbon.Desktop.Hud.Chat.Autocomplete;

namespace Carbon.Desktop.Tests;

[Collection("GameText")]
public sealed class CommandUxTests
{
    [Fact]
    public void CommandTreeEntry_TryParse_ExtractsVerbAliasesAndSyntax()
    {
        bool parsed = CommandTreeEntry.TryParse("zone|warp|=<worldId:$world> [player:$players]", out CommandTreeEntry entry);

        parsed.Should().BeTrue();
        entry.Name.Should().Be("zone");
        entry.Aliases.Should().Equal("warp");
        CommandUsageText.Of(entry.Name, entry.Shape!).Should().Be("/zone <worldId> [player]");

        CommandTreeEntry.TryParse("seed", out CommandTreeEntry bare).Should().BeTrue();
        bare.Name.Should().Be("seed");
        bare.Aliases.Should().BeEmpty();
        CommandUsageText.Of(bare.Name, bare.Shape!).Should().Be("/seed");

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
    public void CommandCompletion_SuggestsVerbsSubcommandsAndPlayers()
    {
        List<CommandTreeEntry> serverCommands = WithTeleport(ServerCommandTree.ForOwner());
        CommandCompletionContext context = new(["Alice", "Bob"], [], [], [], [], []);
        List<CommandSuggestion> suggestions = [];
        List<CommandHintPart> hint = [];

        Populate("/t", serverCommands, context, suggestions, hint);
        Line(hint).Should().BeEmpty("the redundant top header bar stays hidden while picking a command verb");
        suggestions.ConvertAll(static s => s.Token).Should().Contain(["time", "tp"]);
        suggestions.Should().OnlyContain(s => !s.Hint.StartsWith("/" + s.Token + " ", StringComparison.OrdinalIgnoreCase));
        suggestions.Find(static s => s.Token == "tp").Hint.Should().Be("[player] <x> <y> | [player] <player|world>");

        Populate("/time s", serverCommands, context, suggestions, hint);
        Line(hint).Should().Be("/time [query] | /time set <day|noon|sunset|night|midnight|time> | /time add <ticks> | /time freeze [on|off]");
        suggestions.ConvertAll(static s => s.Token).Should().Equal("set");

        Populate("/time set ", serverCommands, context, suggestions, hint);
        suggestions.ConvertAll(static s => s.Token).Should().Contain(["day", "noon", "midnight"]);

        Populate("/teleport B", serverCommands, context, suggestions, hint);
        suggestions.ConvertAll(static s => s.Token).Should().Equal("Bob");

        (string applied, _) = CommandCompletion.Apply("/teleport B", "/teleport B".Length, suggestions[0]);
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
    public void WorldSky_SyncWeather_OverridesRainAndTriggersThunderLightning()
    {
        WorldSky atmo = new(12f, 600f, null);
        atmo.Report.Hear(new ServerSky(Weather: WeatherKind.Thunder, RainIntensity: 1f));
        atmo.Update(0.1f);

        atmo.Scene.Light.Rain.Should().Be(1f);

        float maxFlash = 0f;
        for (int i = 0; i < 120; i++)
        {
            atmo.Animate(0.1f);
            if (atmo.Storm.Flash > maxFlash)
            {
                maxFlash = atmo.Storm.Flash;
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
    public void CommandCompletion_SuggestsMinecraftSelectorsAndRelativeCoordinates()
    {
        List<CommandTreeEntry> serverCommands = ServerCommandTree.ForOwner();
        CommandCompletionContext context = new(["Alice", "Bob"], [], [], [], [], []);
        List<CommandSuggestion> suggestions = [];
        List<CommandHintPart> hint = [];

        Populate("/heal @", serverCommands, context, suggestions, hint);
        suggestions.ConvertAll(s => s.Token).Should().Contain(["@s", "@p", "@a", "@r"]);

        Populate("/kill @e", serverCommands, context, suggestions, hint);
        suggestions.ConvertAll(s => s.Token).Should().Contain(["@e", "@e[type=monster]", "@e[type=monster,r=20]", "@e[type=!player]"]);

        Populate("/tp ~", serverCommands, context, suggestions, hint);
        suggestions.ConvertAll(s => s.Token).Should().Contain("~");

        Populate("/tp @a ~", serverCommands, context, suggestions, hint);
        suggestions.ConvertAll(s => s.Token).Should().Contain("~");

        Populate("/tp @a ~ ~", serverCommands, context, suggestions, hint);
        suggestions.ConvertAll(s => s.Token).Should().Contain("~");
    }

    [Fact]
    public void CommandCompletion_SuggestsSyncedCatalogsAliasesAndLocationTargets()
    {
        List<CommandTreeEntry> serverCommands = WithTeleport(ServerCommandTree.ForOwner());

        CommandCompletionContext context = new(
            Players: ["Alice", "Bob"],
            Items: ["iron_sword", "healing_potion"],
            StatusEffects: ["burn", "poison", "regeneration"],
            Enchantments: ["sharpness", "lifesteal"],
            Monsters: ["forest_slime", "shadow_wolf"],
            Worlds: ["overworld", "skyhaven"]);

        List<CommandSuggestion> suggestions = [];
        List<CommandHintPart> hint = [];

        Populate("/te", serverCommands, context, suggestions, hint);
        suggestions.ConvertAll(s => s.Token).Should().Contain("teleport");

        Populate("/give ", serverCommands, context, suggestions, hint);
        suggestions.ConvertAll(s => s.Token).Should().Contain(["iron_sword", "healing_potion", "Alice", "@p"]);

        Populate("/give Alice ", serverCommands, context, suggestions, hint);
        suggestions.ConvertAll(s => s.Token).Should().Equal(["iron_sword", "healing_potion"]);

        Populate("/give iron_sword ", serverCommands, context, suggestions, hint);
        suggestions.Should().BeEmpty();

        Populate("/effect ", serverCommands, context, suggestions, hint);
        suggestions.ConvertAll(s => s.Token).Should().Contain(["clear", "burn", "poison", "regeneration", "Alice"]);
        suggestions.ConvertAll(s => s.Token).Should().NotContain("haste");

        Populate("/effect clear ", serverCommands, context, suggestions, hint);
        suggestions.ConvertAll(s => s.Token).Should().Contain(["Alice", "Bob", "@s"]);

        Populate("/effect Alice ", serverCommands, context, suggestions, hint);
        suggestions.ConvertAll(s => s.Token).Should().Contain(["clear", "burn", "poison", "regeneration"]);

        Populate("/effect burn ", serverCommands, context, suggestions, hint);
        suggestions.Should().BeEmpty();

        Populate("/enchant Alice sh", serverCommands, context, suggestions, hint);
        suggestions.ConvertAll(s => s.Token).Should().Equal("sharpness");

        Populate("/summon ", serverCommands, context, suggestions, hint);
        suggestions.ConvertAll(s => s.Token).Should().Equal(["forest_slime", "shadow_wolf"]);

        Populate("/summon forest_slime ~ ", serverCommands, context, suggestions, hint);
        suggestions.ConvertAll(s => s.Token).Should().Equal("~");

        Populate("/zone ", serverCommands, context, suggestions, hint);
        suggestions.ConvertAll(s => s.Token).Should().Equal(["overworld", "skyhaven"]);

        Populate("/zone overworld ", serverCommands, context, suggestions, hint);
        suggestions.ConvertAll(s => s.Token).Should().Contain(["Alice", "Bob", "@a"]);

        Populate("/tp over", serverCommands, context, suggestions, hint);
        suggestions.ConvertAll(s => s.Token).Should().Equal("overworld");

        Populate("/locate ", serverCommands, context, suggestions, hint);
        List<string> locateTokens = suggestions.ConvertAll(s => s.Token);
        locateTokens.Should().Contain(nameof(PointOfInterestKind.RiverVillage));
        locateTokens.Should().Contain(nameof(BiomeKind.LushPlains));
        locateTokens.Should().Contain("CaveEntrance");
        locateTokens.Should().Contain("CaveExit");
        locateTokens.Should().NotContain(nameof(PointOfInterestKind.None));
        locateTokens.Should().NotContain(["poi", "biome"]);
    }

    [Fact]
    public void CommandCompletion_RestrictsSingleAccountAndUnbanTargets()
    {
        List<CommandTreeEntry> serverCommands = ServerCommandTree.ForOwner();
        CommandCompletionContext context = new(["Alice"], [], [], [], [], []);
        List<CommandSuggestion> suggestions = [];
        List<CommandHintPart> hint = [];

        Populate("/unban ", serverCommands, context, suggestions, hint);
        suggestions.Should().BeEmpty("unban targets offline banned entries rather than online players");

        foreach (string singleVerb in new[] { "ban", "role", "op", "deop" })
        {
            Populate($"/{singleVerb} @", serverCommands, context, suggestions, hint);
            List<string> tokens = suggestions.ConvertAll(s => s.Token);
            tokens.Should().Contain(["@s", "@p", "@r"]);
            tokens.Should().NotContain("@a", $"/{singleVerb} acts on one account/player");
        }
    }

    [Fact]
    public void ChatAutocompleteController_SyncsLivePlayersAndIgnoresSystemNotices()
    {
        IWorldReadModel world = QuietWorld.For<IWorldReadModel>();
        world.ActiveCharacterName.Returns("Hero");
        world.RemoteEntities.Returns(
        [
            new RemoteEntityView(10UL, EntityKind.Player, "AllyInAoi", Vector2.Zero, Vector2.Zero, 12f, 100f, 100f),
            new RemoteEntityView(11UL, EntityKind.Monster, "WildSlime", Vector2.Zero, Vector2.Zero, 12f, 50f, 50f),
        ]);
        world.MonsterIds.Returns(["slime"]);
        world.KnownWorldIds.Returns(["skyhaven", "overworld"]);

        ISocialSession social = Substitute.For<ISocialSession>();
        social.Snapshot.Returns(new SocialSnapshot(
            1,
            [new FriendEntry("FriendOnline", true), new FriendEntry("FriendOffline", false)],
            "TestGuild",
            "TG",
            GuildRank.Member,
            [new GuildMemberEntry("GuildMateOnline", GuildRank.Officer, true)],
            0U));

        ChatAutocompleteController controller = new();
        controller.SyncSessionCommands(ServerCommandTree.ForOwner());
        controller.RecordKnownPlayer("[System]");
        controller.RecordKnownPlayer("ChatSender");
        controller.SyncCompletionSources(world, social);

        ChatPanelState state = new();
        state.BeginCommandTyping();
        state.InputLine.Replace("/tp ");
        controller.RefreshIfNeeded(state);

        List<string> tokens = [];
        for (int i = 0; i < controller.Suggestions.Count; i++)
        {
            tokens.Add(controller.Suggestions[i].Token);
        }

        tokens.Should().Contain(["Hero", "AllyInAoi", "FriendOnline", "GuildMateOnline", "ChatSender"]);
        tokens.Should().NotContain(["WildSlime", "FriendOffline", "[System]"]);
    }

    [Fact]
    public void ChatAutocompleteController_WithTheCaretInsideAWord_OffersUpToTheCaretAndReplacesTheWholeWord()
    {
        ChatAutocompleteController controller = new();
        controller.SyncSessionCommands(ServerCommandTree.ForOwner());
        controller.RecordKnownPlayer("Bobby");
        controller.SyncCompletionSources(world: null, social: null);
        ChatPanelState state = new();
        state.BeginCommandTyping();
        state.InputLine.Replace("/tp Bozz north");
        for (int i = 0; i < "zz north".Length; i++)
        {
            _ = state.InputLine.Press(new EditingKeyPress(EditingKey.Left));
        }

        controller.RefreshIfNeeded(state);
        controller.Suggestions.Select(static s => s.Token).Should().Equal("Bobby");

        controller.TryHandleTypingKeys(state, upPressed: false, downPressed: false, tabPressed: true, shiftHeld: false).Should().BeTrue();

        state.Draft.Text.Should().Be("/tp Bobby north");
        state.Draft.Caret.Should().Be("/tp Bobby ".Length);
    }

    [Fact]
    public void KeyBindings_ChatUsesSlashAndEnterStaysFixed()
    {
        KeyBindings.Default(GameAction.Chat).Should().Be(InputBinding.Of(InputKey.Slash));
        InputBinding.IsReserved(InputKey.Enter).Should().BeTrue();
    }

    [Fact]
    public void LocalChatCommandCatalog_StaysSynchronizedBetweenParserAndSuggestions()
    {
        foreach (LocalChatCommandDefinition spec in LocalChatCommandCatalog.All)
        {
            ChatCommand parsed = ChatCommand.Parse($"/{spec.Verb} target extra", ChatChannel.Nearby, whisperTarget: null, replyTarget: "Ann");
            parsed.Kind.Should().NotBe(ChatCommandKind.ServerCommand, $"/{spec.Verb} is registered as a local chat command");
            parsed.Kind.Should().NotBe(ChatCommandKind.Invalid, $"/{spec.Verb} with arguments should parse cleanly");
        }

        ChatCommand.Parse("/say Hello world", ChatChannel.Nearby, whisperTarget: null).Kind.Should().Be(ChatCommandKind.ServerCommand);
    }

    [Theory]
    [InlineData("en", "/give [player] <item> [count]", "<item>")]
    [InlineData("vi", "/give [người_chơi] <vật_phẩm> [số_lượng]", "<vật_phẩm>")]
    public void CommandLine_NamesTheKindsInThePlayersLanguage_AndAccentsTheArgumentBeingTyped(string language, string line, string accent)
    {
        ILocalizer previous = GameText.Current;
        Localizer localizer = new(LocaleCatalog.Load(LocaleCatalog.TryFindDirectory()!));
        _ = localizer.SetLanguage(language);
        GameText.Current = localizer;

        try
        {
            List<CommandSuggestion> suggestions = [];
            List<CommandHintPart> hint = [];
            CommandCompletionContext context = new(["Alice"], ["iron_sword"], [], [], [], []);

            Populate("/give Alice ", ServerCommandTree.ForOwner(), context, suggestions, hint);

            Line(hint).Should().Be(line);
            hint.FindAll(static part => part.IsAccent).Should().ContainSingle().Which.Text.Should().Be(accent);
        }
        finally
        {
            GameText.Current = previous;
        }
    }

    [Fact]
    public void ModCommand_ShowsItsDescriptionAndCompletesNothing()
    {
        List<CommandTreeEntry> commands = [new("greet", [], Shape: null, Note: "Says hello to <everyone>")];
        List<CommandSuggestion> suggestions = [];
        List<CommandHintPart> hint = [];

        Populate("/greet A", commands, new CommandCompletionContext(["Alice"], [], [], [], [], []), suggestions, hint);

        suggestions.Should().BeEmpty();
        Line(hint).Should().Be("Says hello to <everyone>");
    }

    [Fact]
    public void LinesAboveTheField_GiveEveryFittingFormARow_AndTheListStillHitsItsFirstSuggestion()
    {
        List<CommandTreeEntry> commands = ServerCommandTree.ForOwner();
        CommandCompletionContext context = new(["Alice"], ["iron_sword"], ["forest_slime"], ["burn"], ["sharpness"], ["overworld"]);
        List<CommandSuggestion> suggestions = [];
        List<CommandHintPart> hint = [];
        RectangleF panel = new(10f, 300f, 380f, 300f);

        foreach (CommandTreeEntry entry in commands)
        {
            Populate($"/{entry.Name} ", commands, context, suggestions, hint);
            int rows = ChatAutocompleteOverlay.HintRows(hint);
            int shown = Math.Min(ChatAutocompleteOverlay.SuggestionRows(rows), suggestions.Count);
            RectangleF popup = ChatAutocompleteOverlay.GetPopupRect(in panel, shown, rows);

            rows.Should().Be(hint.Count == 0 ? 0 : 1 + hint.Skip(1).Count(static part => part.StartsRow), $"/{entry.Name}");
            popup.Height.Should().BeLessThanOrEqualTo(ChatAutocompleteOverlay.MaxHeight, $"/{entry.Name}");
            if (shown > 0)
            {
                Vector2 first = new(popup.X + 20f, popup.Bottom - 2f - (shown * ChatAutocompleteOverlay.RowHeight) + 3f);
                ChatAutocompleteOverlay.HitTest(in panel, hint, suggestions, 0, first).Should().Be(0, $"/{entry.Name}");
            }
        }

        Populate("/effect ", commands, context, suggestions, hint);

        Line(hint).Split(" | ").Should().Equal(
            commands.Find(static entry => entry.Name == "effect")!.Shape!.Forms
                .Select(static form => "/" + CommandUsageText.Of("effect", form)[1..]));
        ChatAutocompleteOverlay.HintRows(hint).Should().Be(commands.Find(static entry => entry.Name == "effect")!.Shape!.Forms.Count);
    }

    [Fact]
    public void VerbList_SaysWhatACommandOfTheClientDoes()
    {
        List<CommandSuggestion> suggestions = [];
        List<CommandHintPart> hint = [];

        Populate("/", [], new CommandCompletionContext([], [], [], [], [], []), suggestions, hint);

        foreach (LocalChatCommandDefinition local in LocalChatCommandCatalog.All)
        {
            if (local.AboutKey is { } about)
            {
                suggestions.Find(s => s.Token == local.Verb).Hint.Should().EndWith("— " + GameText.Get(about));
            }
        }
    }

    private static void Populate(
        string input,
        List<CommandTreeEntry> serverCommands,
        CommandCompletionContext context,
        List<CommandSuggestion> suggestions,
        List<CommandHintPart> hint) =>
        CommandCompletion.Populate(input, serverCommands, in context, suggestions, hint);

    // The forms stand on rows of their own; a line joins them to say all of them at once.
    private static string Line(List<CommandHintPart> hint) =>
        string.Concat(hint.Select(static (part, i) => part.StartsRow && i > 0 ? " | " + part.Text : part.Text));

    // The server has no alias of /tp; one is added so that completion through an alias stays proven.
    private static List<CommandTreeEntry> WithTeleport(List<CommandTreeEntry> commands) =>
        commands.ConvertAll(static entry => entry.Name == "tp" ? entry with { Aliases = ["teleport"] } : entry);
}
