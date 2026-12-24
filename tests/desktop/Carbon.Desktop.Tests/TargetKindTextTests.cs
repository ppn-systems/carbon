// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Targeting;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Fonts.TrueType;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Progression.Actors;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The kind line of the target frame is localized and read whole, for every monster and villager.</summary>
public sealed class TargetKindTextTests
{
    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void EveryMonsterAndVillager_HasAKind_ThatIsWholeOnTheFrame(string code)
    {
        using BitmapFont font = Bake(code);
        Dictionary<string, string> texts = Kinds(code);
        string[] keys = [.. Targets().Select(static t => t.Key).Distinct(StringComparer.Ordinal)];
        Span<char> scratch = stackalloc char[128];

        keys.Should().HaveCount(61, "45 monsters, 15 villagers of the art catalog and the festival keeper");
        List<string> wrong = [];
        foreach (string key in keys)
        {
            string text = texts.GetValueOrDefault(key, string.Empty);
            bool sentenceCase = text.Length > 0 && char.IsUpper(text[0]) && text.Any(char.IsLower);
            if (!sentenceCase || Fit(font, text, scratch) != text)
            {
                wrong.Add($"{key} = '{text}'");
            }
        }

        wrong.Should().BeEmpty("every kind exists, is in sentence case and is read whole");
    }

    [Fact]
    public void Resolve_ReadsTheKindOfEveryTarget_ByTheIdOfItsName()
    {
        TargetKindText kinds = new();

        foreach ((EntityKind kind, ushort archetypeId, string artId, string key) in Targets())
        {
            kinds.Resolve(kind, archetypeId, artId).Should().Be(GameText.Get(key), key);
        }
    }

    [Theory]
    [InlineData(EntityKind.Monster, "hud.target.hostile")]
    [InlineData(EntityKind.Npc, "hud.target.npc")]
    public void Resolve_WithoutAText_FallsBackToTheGenericLabel(EntityKind kind, string key)
    {
        TargetKindText kinds = new();

        kinds.Resolve(kind, ushort.MaxValue, "no_such_entry").Should().Be(GameText.Get(key));
        kinds.Resolve(kind, ushort.MaxValue, null).Should().Be(GameText.Get(key));
    }

    private static string Fit(BitmapFont font, string text, Span<char> scratch) =>
        Ui.Skin.NineSliceUiSkin.TruncateToWidth(font, text, MonsterTargetWidget.KindWidth, scratch, out _, MonsterTargetWidget.KindScale).ToString();

    /// <summary>Every art entry and catalog NPC with the key its kind is expected under.</summary>
    private static List<(EntityKind Kind, ushort ArchetypeId, string ArtId, string Key)> Targets()
    {
        string root = Path.GetDirectoryName(GameFontLoader.TryFindFontsDirectory()!)!;
        using JsonDocument art = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "art", "catalog.cvg.json")));
        List<(EntityKind, ushort, string, string)> targets = [];
        foreach (JsonElement entry in art.RootElement.GetProperty("monsters").EnumerateArray())
        {
            string id = entry.GetProperty("id").GetString()!;
            targets.Add((EntityKind.Monster, entry.GetProperty("archetypeId").GetUInt16(), id, $"monster.{id}.kind"));
        }

        HashSet<ushort> seen = [];
        foreach (JsonElement entry in art.RootElement.GetProperty("npcs").EnumerateArray())
        {
            string id = entry.GetProperty("id").GetString()!;
            ushort archetypeId = entry.GetProperty("archetypeId").GetUInt16();
            _ = seen.Add(archetypeId);
            string key = NpcCatalog.Embedded.TryGetSpec(archetypeId, out NpcArchetypeSpec spec) ? KindKey(spec) : $"npc.{id}.kind";
            targets.Add((EntityKind.Npc, archetypeId, id, key));
        }

        // A catalog NPC without art borrows the guard's rig, never its kind.
        foreach (NpcArchetypeSpec spec in NpcCatalog.Embedded.All)
        {
            if (!seen.Contains(spec.ArchetypeId))
            {
                targets.Add((EntityKind.Npc, spec.ArchetypeId, "village_guard", KindKey(spec)));
            }
        }

        return targets;
    }

    private static string KindKey(NpcArchetypeSpec spec) =>
        EntityNameKeys.NpcKey(spec.Name).Replace(".name", ".kind", StringComparison.Ordinal);

    private static Dictionary<string, string> Kinds(string code)
    {
        string root = Path.GetDirectoryName(GameFontLoader.TryFindFontsDirectory()!)!;
        Dictionary<string, string> texts = new(StringComparer.Ordinal);
        string section = string.Empty;
        foreach (string line in File.ReadLines(Path.Combine(root, "localization", code + ".ini")))
        {
            if (line.StartsWith('['))
            {
                section = line.Trim('[', ']');
                continue;
            }

            int at = line.IndexOf('=', StringComparison.Ordinal);
            if (at > 0)
            {
                texts[$"{section}.{line[..at].Trim()}"] = line[(at + 1)..].Trim();
            }
        }

        return texts;
    }

    private static BitmapFont Bake(string code)
    {
        LocaleInfo locale = GameText.Current.Locales.Single(info => info.Code == code);
        return TrueTypeFontLoader.CreateFont(
            TrueTypeFontLoader.RasterizeAtScale("test", GameFontLoader.LoadFaces(locale, GameFontLoader.TryFindFontsDirectory()!), UnicodeGlyphRanges.LatinFull, 1f),
            Substitute.For<ITexture>(),
            1f);
    }
}
