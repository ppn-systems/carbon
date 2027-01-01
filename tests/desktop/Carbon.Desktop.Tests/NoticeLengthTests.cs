// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.Localization.Text;
using Carbon.App.Hud.Common.Toasts;
using Carbon.App.Ui.Fonts;
using Carbon.Contracts.Identity.Characters;
using Carbon.Contracts.Maps.Travel;
using Carbon.Contracts.Social;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Nothing is said by halves: every notice, with the longest words a player can meet, ends within its two lines.</summary>
[Collection("GameText")]
public sealed partial class NoticeLengthTests
{
    private const float LineWidth = ToastFeedWidget.MaxWidth - ToastFeedWidget.TextX - ToastFeedWidget.TextRight;

    private static readonly string[] s_foughtEnds = ["victory", "defeat", "draw"];

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void EveryNotice_WithItsLongestArguments_EndsWithinTwoLines(string language)
    {
        string previous = GameText.Current.Language;
        _ = GameText.Current.SetLanguage(language);
        try
        {
            LocaleInfo locale = GameText.Current.Locales.Single(l => l.Code == language);
            using BitmapFont font = TestFonts.Bake(new GameFontFiles(GameFontFiles.TryFindDirectory(TestMachine.Resources)!).Faces(locale, GameFontRole.Numeric));
            IReadOnlyCollection<string> told = NoticeTextKeys.Find(LocaleKeys());
            told.Should().HaveCountGreaterThan(200, "the sources name their notices")
                .And.Contain(["duel.invite_sent", "forge.need_station", "net.server_busy", "pets.result.not_yours", "mail.error.inbox_full", "refusal.structure.conflict", "fishing.missed", "treasure.far"]);

            List<string> cut = [];
            foreach (string key in told)
            {
                // The repeat count joins the last line.
                string said = $"{Longest(key, GameText.Get(key))}\u00A0×99";
                ToastFeedWidget toasts = new();
                toasts.Push(said);
                toasts.Arrange(font);
                (string first, string second) = toasts.Lines(0);
                if (Width(font, first) > LineWidth || Width(font, second) > LineWidth)
                {
                    cut.Add($"{key}: {said}");
                }
            }

            string.Join(Environment.NewLine, cut).Should().BeEmpty("a notice is read whole; shorten the text");
        }
        finally
        {
            _ = GameText.Current.SetLanguage(previous);
        }
    }

    private static float Width(BitmapFont font, string line) => font.MeasureString(line, TextLayoutOptions.Default, 1f).Width;

    private static HashSet<string> LocaleKeys()
    {
        HashSet<string> keys = new(StringComparer.Ordinal);
        string section = string.Empty;
        foreach (string line in File.ReadLines(Path.Combine(RepositoryPaths.Root, "resources", "localization", "en.ini")))
        {
            if (line.StartsWith('['))
            {
                section = line.Trim('[', ']', ' ');
            }
            else if (line.IndexOf('=', StringComparison.Ordinal) is > 0 and int equals && !line.StartsWith(';') && !line.StartsWith('#'))
            {
                _ = keys.Add($"{section}.{line[..equals].Trim()}");
            }
        }

        return keys;
    }

    private static string Longest(string key, string text) => Placeholder().Replace(text, hole => Argument(key, hole.Groups[1].Value));

    // The longest a player can meet in each placeholder. A placeholder not listed here fails the test.
    private static string Argument(string key, string name) => name switch
    {
        // Renown is paid by a war that was fought, so only its ends say it.
        "result" when key == "guild_war.ended_renown" => s_foughtEnds
            .Select(static end => GameText.Get($"guild_war.result.{end}"))
            .MaxBy(static text => text.Length)!,
        // The longest name of each kind; a waystone's is the longest a notice can carry.
        "player" => new string('m', CharacterNameRules.MaxLength),
        "name" when key.StartsWith("guild_war.", StringComparison.Ordinal) => new string('m', SocialLimits.MaxGuildNameLength),
        "name" => new string('m', WaystoneLimits.MaxNameLength),
        "tag" => new string('W', SocialLimits.MaxGuildTagLength),
        "item" => LongestText("item.", ".name"),
        "result" => LongestText("guild_war.result.", string.Empty),
        "file" => "2026-12-31_23-59-59_99.png",
        "count" or "held" or "tn" or "power" or "renown" => "999999",
        "id" => "4294967295",
        "seconds" or "minutes" => "3600",
        "hours" => "99",
        "level" or "rank" or "tier" => "99",
        "time" => DurationTextFormatter.Format(3599f),
        _ => throw new InvalidOperationException($"Say what the longest {{{name}}} is."),
    };

    private static string LongestText(string prefix, string suffix) =>
        LocaleKeys()
            .Where(key => key.StartsWith(prefix, StringComparison.Ordinal) && key.EndsWith(suffix, StringComparison.Ordinal))
            .Select(GameText.Get)
            .MaxBy(static text => text.Length)!;

    [GeneratedRegex(@"\{(\w+)\}")]
    private static partial Regex Placeholder();
}
