// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Carbon.App.Abstractions.Localization;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Biomes;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The name in the catalogue is the name: quests, hints and notices call a thing what the game calls it.</summary>
public sealed partial class WordingTests
{
    /// <summary>Names that only a single line ever used, and the catalogue's name to say instead.</summary>
    private static readonly (string Retired, string Instead)[] s_retired =
    [
        ("heo gai", "Lợn Rừng Lưng Gai"),
        ("dơi máu", "Dơi Huyết Nha"),
        ("bình mana", "Thuốc Bổ Mana"),
        ("thuốc mana", "Thuốc Bổ Mana"),
        ("bụi phép", "Bụi Bí Thuật"),
        ("bàn chế tạo", "Bàn Chế Tác"),
        ("rừng cổ(?! thụ)", "Rừng Cổ Thụ"),
        ("khe nứt", "vết nứt"),
        ("báo bóng(?! đêm)", "Báo Bóng Đêm"),
        ("cuộn cường hóa", "Cuộn Phù Phép Lớn"),
        ("cuộn đổi dòng", "Cuộn Đổ Lại"),
        ("người giữ đền", "Người Giữ Điện"),
        ("thủ lĩnh \\{target\\}", "the target's own name"),
        ("skyhaven", "Vân Thành"),
        ("thiên giới", "Vân Thành"),
        ("đại lục", "Hạ Giới"),
    ];

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void EveryQuestGoal_ContainsTheNameOfItsTarget(string language)
    {
        Localizer text = WordingLines.In(language);
        List<string> wrong = [];
        int checkedGoals = 0;
        foreach (JsonElement quest in Quests())
        {
            if (!quest.TryGetProperty("target", out JsonElement target))
            {
                continue;
            }

            string id = quest.GetProperty("id").GetString()!;
            string key = TargetKey(quest.GetProperty("kind").GetString()!, target.GetString()!);
            text.TryGet(key, out string name).Should().BeTrue("{0} must have a name", key);
            string goal = text.Text($"quest.{id}.goal");
            checkedGoals++;
            if (!goal.Contains(name, StringComparison.OrdinalIgnoreCase))
            {
                wrong.Add($"{id}: \"{goal}\" does not name \"{name}\"");
            }
        }

        checkedGoals.Should().BeGreaterThan(30);
        wrong.Should().BeEmpty();
    }

    [Theory]
    [InlineData("Skyhaven", "Vân Thành")]
    [InlineData("Overworld", "Hạ Giới")]
    public void EveryLineThatNamesAWorld_UsesItsOneVietnameseName(string english, string vietnamese)
    {
        IReadOnlyDictionary<string, string> vi = WordingLines.Written("vi");
        string[] named = [.. WordingLines.Written("en").Where(line => Regex.IsMatch(line.Value, $@"\b{english}\b")).Select(static line => line.Key)];

        named.Should().NotBeEmpty();
        named.Where(key => !vi[key].Contains(vietnamese, StringComparison.Ordinal))
            .Select(key => $"{key}: {vi[key]}").Should().BeEmpty();
    }

    [Fact]
    public void NoVietnameseLine_UsesANameTheGameNeverShows()
    {
        (from line in WordingLines.Written("vi")
         from name in s_retired
         where Regex.IsMatch(line.Value, name.Retired, RegexOptions.IgnoreCase)
         select $"{line.Key}: say {name.Instead} in \"{line.Value}\"").Should().BeEmpty();
    }

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void NoLine_NamesAKeyByHand(string language)
    {
        WordingLines.Written(language).Where(static line => HandNamedKey().IsMatch(line.Value))
            .Select(static line => $"{line.Key}: {line.Value}").Should().BeEmpty("a key placeholder names the bound key");
    }

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void TheSocketQuest_AsksForTheFirstTierThatHasASocket(string language)
    {
        using JsonDocument gems = Config("gems");
        int[] sockets = [.. gems.RootElement.GetProperty("socketsByTier").EnumerateArray().Select(static n => n.GetInt32())];
        int firstTier = Array.FindIndex(sockets, static n => n > 0) + 1;

        string said = WordingLines.In(language).Text("quest.mastery_gem.text");

        said.Should().Contain($"{(language == "en" ? "tier" : "bậc")} {firstTier}");
    }

    [Theory]
    [InlineData("en", "bag")]
    [InlineData("vi", "túi")]
    public void NoCraftingGoal_SendsThePlayerToTheBag(string language, string bag)
    {
        Localizer text = WordingLines.In(language);

        Quests().Where(static q => q.GetProperty("kind").GetString() == "Craft")
            .Select(q => text.Text($"quest.{q.GetProperty("id").GetString()}.goal"))
            .Where(goal => goal.Contains(bag, StringComparison.OrdinalIgnoreCase))
            .Should().BeEmpty("the bag has no crafting");
    }

    [Fact]
    public void LeatherBoots_PromiseNoHealth_AndNoEnglishLineSaysBxh()
    {
        IReadOnlyDictionary<string, string> en = WordingLines.Written("en");

        en["item.leather_boots.hint"].Should().NotContain("HP");
        WordingLines.Written("vi")["item.leather_boots.hint"].Should().NotContain("HP");
        en.Where(static line => line.Value.Contains("BXH", StringComparison.Ordinal)).Should().BeEmpty();
    }

    [GeneratedRegex(@"(?i)(?<![\p{L}{])(press|hold|tap|bấm|nhấn|giữ)\s+(phím\s+)?((?-i:[A-Z])|F\d+|Tab|Space|Shift|Ctrl|Enter)(?![\p{L}\d_])|\[([A-Z0-9]|Tab|Space|Enter)\]")]
    private static partial Regex HandNamedKey();

    private static string TargetKey(string kind, string target) => kind switch
    {
        "Gather" or "Craft" => $"item.{target}.name",
        "Kill" or "Boss" => $"monster.{target}.name",
        "Talk" => $"npc.{target}.name",
        "Build" => GameText.StructureKey(Enum.Parse<StructureKind>(target)),
        "Reach" => GameText.BiomeKey(Enum.Parse<BiomeKind>(target)),
        "Sleep" when target == "inn" => "world_map.legend_inn",
        _ => throw new InvalidOperationException($"Teach this test where the name of a {kind} target lives."),
    };

    private static IEnumerable<JsonElement> Quests()
    {
        using JsonDocument quests = Config("quests");
        return [.. quests.RootElement.GetProperty("quests").EnumerateArray().Select(static q => q.Clone())];
    }

    private static JsonDocument Config(string name) => JsonDocument.Parse(File.ReadAllText(RepositoryPaths.ConfigFile(name + ".json")));
}
