// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.Localization.Text;
using Carbon.Maps.Biomes;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Behavior of the ADR-023 client localizer: templates, plurals, fallback and language selection.</summary>
[Collection("GameText")]
public sealed class LocalizerTests
{
    [Fact]
    public void TextTemplate_WithNamedPlaceholders_SubstitutesByName()
    {
        TextTemplate.TryParse("{name} picked up {count} coins", out TextTemplate template, out string? error).Should().BeTrue(error);

        string text = template.Format(NumberText.English, new TextArg("count", 12), new TextArg("name", "Hero"));

        text.Should().Be("Hero picked up 12 coins");
        template.Placeholders.Should().Equal(["name", "count"]);
    }

    [Fact]
    public void TextTemplate_WithEscapedBraces_RendersLiteralBraces()
    {
        TextTemplate.TryParse("{{not}} a {value}", out TextTemplate template, out _).Should().BeTrue();

        template.Format(NumberText.English, new TextArg("value", "slot")).Should().Be("{not} a slot");
    }

    [Fact]
    public void TextTemplate_WithoutPlaceholders_ReturnsCachedLiteralWithoutAllocating()
    {
        TextTemplate.TryParse("Not enough Mana!", out TextTemplate template, out _).Should().BeTrue();

        template.LiteralText.Should().Be("Not enough Mana!");
        template.Format(NumberText.English).Should().BeSameAs(template.LiteralText, "a placeholder-free value is returned as the string stored at load");
    }

    [Fact]
    public void TextTemplate_WithMissingArgument_KeepsPlaceholderVisible()
    {
        TextTemplate.TryParse("Hello {name}", out TextTemplate template, out _).Should().BeTrue();

        template.Format(NumberText.English).Should().Be("Hello {name}");
    }

    [Theory]
    [InlineData("broken {name")]
    [InlineData("stray } brace")]
    [InlineData("bad {Name}")]
    [InlineData("empty {}")]
    public void TextTemplate_WithInvalidSyntax_FailsToParse(string source)
    {
        TextTemplate.TryParse(source, out _, out string? error).Should().BeFalse();
        error.Should().NotBeNullOrEmpty();
    }

    [Theory]
    [InlineData("en", 1, "one")]
    [InlineData("en", 0, "other")]
    [InlineData("en", 2, "other")]
    [InlineData("vi", 1, "other")]
    [InlineData("vi", 5, "other")]
    public void PluralRules_Select_FollowsLanguageRule(string language, long count, string expected) =>
        PluralRules.Select(language, count).Should().Be(expected);

    [Fact]
    public void Plural_InEnglishAndVietnamese_PicksFormAndBindsCount()
    {
        Localizer localizer = CreateLocalizer(out _);

        localizer.Plural("hud.coins", 1).Should().Be("1 coin");
        localizer.Plural("hud.coins", 3).Should().Be("3 coins");

        localizer.SetLanguage("vi").Should().BeTrue();
        localizer.Plural("hud.coins", 1).Should().Be("1 xu");
    }

    [Fact]
    public void Text_WhenKeyMissingInActiveLanguage_FallsBackToEnglishAndReportsOnce()
    {
        Localizer localizer = CreateLocalizer(out List<string> reports);
        localizer.SetLanguage("vi").Should().BeTrue();

        localizer.Text("hud.only_english").Should().Be("Only English");
        localizer.Text("hud.only_english").Should().Be("Only English");

        reports.Should().ContainSingle("a missing key is logged once per language, not every frame");
    }

    [Fact]
    public void Text_WhenKeyMissingEverywhere_ReturnsKeyAndReportsOnce()
    {
        Localizer localizer = CreateLocalizer(out List<string> reports);

        localizer.Text("hud.unknown_key").Should().Be("hud.unknown_key");
        localizer.Text("hud.unknown_key").Should().BeSameAs(localizer.Text("hud.unknown_key"));
        reports.Should().ContainSingle();
        localizer.TryGet("hud.unknown_key", out _).Should().BeFalse();
    }

    [Fact]
    public void SetLanguage_WithKnownCode_SwitchesTextAndBumpsVersion()
    {
        Localizer localizer = CreateLocalizer(out _);
        int changes = 0;
        localizer.LanguageChanged += () => changes++;

        localizer.SetLanguage("VI").Should().BeTrue("codes are case-insensitive");

        localizer.Language.Should().Be("vi");
        localizer.Text("settings.language").Should().Be("Ngôn ngữ");
        localizer.Version.Should().Be(1);
        changes.Should().Be(1);
    }

    [Fact]
    public void SetLanguage_WithUnknownCode_KeepsCurrentLanguage()
    {
        Localizer localizer = CreateLocalizer(out _);

        localizer.SetLanguage("xx").Should().BeFalse();

        localizer.Language.Should().Be("en");
        localizer.Version.Should().Be(0);
    }

    [Fact]
    public void SelectLanguage_ForcedLanguage_WinsOverSavedSetting()
    {
        Localizer localizer = CreateLocalizer(out _);

        string language = GameText.SelectLanguage(localizer, savedLanguage: "en", forcedLanguage: "vi");

        language.Should().Be("vi");
    }

    [Fact]
    public void SelectLanguage_WithoutAForcedLanguage_UsesSavedSettingThenDefault()
    {
        Localizer saved = CreateLocalizer(out _);
        Localizer fresh = CreateLocalizer(out _);

        GameText.SelectLanguage(saved, "vi").Should().Be("vi");
        GameText.SelectLanguage(fresh, null).Should().Be("en");
    }

    [Theory]
    [InlineData(BiomeKind.LushPlains, "biome.lush_plains")]
    [InlineData(BiomeKind.DeepOcean, "biome.deep_ocean")]
    [InlineData(BiomeKind.Savanna, "biome.savanna")]
    public void BiomeKey_DerivesSnakeCaseKeyFromEnumName(BiomeKind biome, string expected) =>
        GameText.BiomeKey(biome).Should().Be(expected);

    [Fact]
    public void CachedText_WithUnchangedInputs_ReturnsTheSameInstance()
    {
        Localizer localizer = CreateLocalizer(out _);
        CachedText cache = new(localizer);

        string first = cache.Format("hud.coins.other", new TextArg("count", 3));
        string second = cache.Format("hud.coins.other", new TextArg("count", 3));

        second.Should().BeSameAs(first, "per-frame labels must not allocate while nothing changed");
    }

    [Fact]
    public void CachedText_WhenArgumentOrLanguageChanges_Reformats()
    {
        Localizer localizer = CreateLocalizer(out _);
        CachedText cache = new(localizer);

        cache.Format("hud.coins.other", new TextArg("count", 3)).Should().Be("3 coins");
        cache.Format("hud.coins.other", new TextArg("count", 1)).Should().Be("1 coins");

        localizer.SetLanguage("vi").Should().BeTrue();
        cache.Format("hud.coins.other", new TextArg("count", 1)).Should().Be("1 xu", "a language switch bumps ILocalizer.Version");
    }

    [Fact]
    public void TextArg_SameAs_ComparesNameAndValueWithoutBoxing()
    {
        new TextArg("count", 2).SameAs(new TextArg("count", 2)).Should().BeTrue();
        new TextArg("count", 2).SameAs(new TextArg("count", 3)).Should().BeFalse();
        new TextArg("name", "Hero").SameAs(new TextArg("name", "Hero")).Should().BeTrue();
        new TextArg("name", "Hero").SameAs(new TextArg("item", "Hero")).Should().BeFalse();
        new TextArg("count", 2).SameAs(new TextArg("count", "2")).Should().BeFalse();
    }

    [Theory]
    [InlineData(1.5, 1, "1.5")]
    [InlineData(12.0, 1, "12")]
    [InlineData(0.25, 2, "0.25")]
    [InlineData(3.0, 0, "3")]
    public void TextArg_FixedPoint_FormatsWithInvariantCulture(double value, int decimals, string expected)
    {
        TextTemplate.TryParse("CD {cd}s", out TextTemplate template, out _).Should().BeTrue();

        template.Format(NumberText.English, new TextArg("cd", value, decimals)).Should().Be($"CD {expected}s");
        new TextArg("cd", value, decimals).ToString().Should().Be(expected);
    }

    [Fact]
    public void TextArg_FixedPoint_ComparesByScaledValue()
    {
        new TextArg("cd", 1.5, 1).SameAs(new TextArg("cd", 1.5, 1)).Should().BeTrue();
        new TextArg("cd", 1.5, 1).SameAs(new TextArg("cd", 1.6, 1)).Should().BeFalse();
        new TextArg("cd", 1.5, 1).SameAs(new TextArg("cd", 15)).Should().BeFalse("the scale is part of the value");
    }

    [Fact]
    public void DerivedKeys_ResolveHitFallbackAndLongIds_WithoutAllocatingOnLocalizer()
    {
        LocaleManifest manifest = new()
        {
            DefaultLocale = "en",
            Locales = [new LocaleInfo { Code = "en", NativeName = "English" }],
        };
        Dictionary<string, IReadOnlyDictionary<string, string>> tables = new(StringComparer.Ordinal)
        {
            ["en"] = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["item.wood_axe.name"] = "Wood Axe",
                ["item.wood_axe.hint"] = "Chop trees",
                ["monster.slime.name"] = "Green Slime",
                ["item." + new string('x', 130) + ".name"] = "Very Long Item",
            },
        };
        Localizer localizer = new(LocaleCatalog.FromTables(manifest, tables));
        ILocalizer previous = GameText.Current;
        GameText.Current = localizer;
        try
        {
            GameText.ItemName("wood_axe", "Fallback").Should().Be("Wood Axe");
            GameText.ItemHint("wood_axe", "Fallback Hint").Should().Be("Chop trees");
            GameText.MonsterName("slime", "Fallback Monster").Should().Be("Green Slime");

            GameText.ItemName("missing_item", "Missing Name").Should().Be("Missing Name");
            GameText.ItemHint("missing_item", "Missing Hint").Should().Be("Missing Hint");
            GameText.MonsterName("missing_monster", "Missing Monster").Should().Be("Missing Monster");

            string longId = new('x', 130);
            GameText.ItemName(longId, "Long Fallback").Should().Be("Very Long Item");

            AllocationResult window = AllocationProbe.Measure(100, warmupIterations: 100, call =>
            {
                _ = GameText.ItemName("wood_axe", "Fallback");
                _ = GameText.ItemHint("wood_axe", "Fallback Hint");
                _ = GameText.MonsterName("slime", "Fallback Monster");
                _ = GameText.ItemName("missing_item", "Missing Name");
            });

            window.Bytes.Should().Be(0, "steady-state derived lookups on Localizer use stackalloc + AlternateLookup ({0})", window);

            GameText.Current = new StubLocalizer();
            GameText.ItemName("wood_axe", "Fallback").Should().Be("stub:item.wood_axe.name");
            GameText.ItemName("unknown", "Fallback").Should().Be("Fallback");
        }
        finally
        {
            GameText.Current = previous;
        }
    }

    [Fact]
    public void Text_ManyMissingKeysFromManyThreadsAtOnce_ReportsEachOnceAndAlwaysGivesTheSameText()
    {
        const int Threads = 8;
        const int Keys = 2_000;

        // Half of the keys are in no language, half only in English: both ways of missing write.
        Dictionary<string, string> english = new(StringComparer.Ordinal);
        for (int k = 1; k < Keys; k += 2)
        {
            english[$"hud.key_{k}"] = $"English {k}";
        }

        LocaleManifest manifest = new()
        {
            Locales = [new LocaleInfo { Code = "en", NativeName = "English" }, new LocaleInfo { Code = "vi", NativeName = "Tiếng Việt" }],
        };
        ConcurrentQueue<string> reports = new();
        Localizer localizer = new(
            LocaleCatalog.FromTables(manifest, new Dictionary<string, IReadOnlyDictionary<string, string>> { ["en"] = english }),
            reports.Enqueue);
        localizer.SetLanguage("vi").Should().BeTrue();

        string[][] texts = new string[Threads][];
        ConcurrentQueue<Exception> faults = new();
        using Barrier start = new(Threads);
        Thread[] askers = new Thread[Threads];
        for (int t = 0; t < Threads; t++)
        {
            int asker = t;
            string[] keys = [.. Enumerable.Range(0, Keys).Select(k => $"hud.key_{k}")]; // its own strings, as a caller would have
            askers[t] = new Thread(() =>
            {
                try
                {
                    string[] got = new string[Keys];
                    start.SignalAndWait();
                    for (int k = 0; k < Keys; k++)
                    {
                        got[k] = localizer.Text(keys[k]);
                    }

                    texts[asker] = got;
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    faults.Enqueue(ex);
                }
            });
            askers[t].Start();
        }

        foreach (Thread asker in askers)
        {
            asker.Join(TimeSpan.FromSeconds(30)).Should().BeTrue("a lookup never waits for long");
        }

        faults.Should().BeEmpty();
        reports.Should().HaveCount(Keys).And.OnlyHaveUniqueItems("each key is reported once");
        for (int k = 0; k < Keys; k++)
        {
            string expected = k % 2 == 0 ? $"hud.key_{k}" : $"English {k}";
            for (int t = 0; t < Threads; t++)
            {
                texts[t][k].Should().Be(expected).And.BeSameAs(texts[0][k]);
            }
        }

        AllocationResult known = AllocationProbe.Measure(100, warmupIterations: 100, call =>
        {
            _ = localizer.Text("hud.key_0");
            _ = localizer.Text("hud.key_1");
        });
        known.Bytes.Should().Be(0, "a key asked for before is only read ({0})", known);
    }

    private sealed class StubLocalizer : ILocalizer
    {
        public event Action? LanguageChanged { add { } remove { } }
        public string Language => "en";
        public LocaleInfo Locale => new() { Code = "en", NativeName = "English" };
        public LocaleFontFace? Wordmark => null;
        public IReadOnlyList<LocaleInfo> Locales => [this.Locale];
        public int Version => 0;
        public bool SetLanguage(string code) => false;
        public string Text(string key) => key;
        public bool TryGet(string key, out string text)
        {
            if (key == "item.wood_axe.name")
            {
                text = "stub:" + key;
                return true;
            }

            text = key;
            return false;
        }
        public string Format(string key, params ReadOnlySpan<TextArg> args) => key;
        public string Plural(string key, long count, params ReadOnlySpan<TextArg> args) => key;
    }

    private static Localizer CreateLocalizer(out List<string> reports)
    {
        LocaleManifest manifest = new()
        {
            DefaultLocale = "en",
            Locales =
            [
                new LocaleInfo { Code = "en", NativeName = "English" },
                new LocaleInfo { Code = "vi", NativeName = "Tiếng Việt" },
            ],
        };

        Dictionary<string, IReadOnlyDictionary<string, string>> tables = new(StringComparer.Ordinal)
        {
            ["en"] = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["settings.language"] = "Language",
                ["hud.only_english"] = "Only English",
                ["hud.coins.one"] = "{count} coin",
                ["hud.coins.other"] = "{count} coins",
            },
            ["vi"] = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["settings.language"] = "Ngôn ngữ",
                ["hud.coins.one"] = "{count} xu",
                ["hud.coins.other"] = "{count} xu",
            },
        };

        List<string> sink = [];
        reports = sink;
        return new Localizer(LocaleCatalog.FromTables(manifest, tables), sink.Add);
    }
}
