// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Text;
using System.Text.Json.Nodes;
using Carbon.Configuration;
using Carbon.Configuration.Catalog;
using Carbon.Contracts.Entities.Growth;
using Carbon.Desktop.Abstractions.Catalogs;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Character.Attributes;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Progression.Characters;
using Carbon.Progression.Config;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>ADR-021: the character panel previews stats from the synced progression.json with the server's own math.</summary>
[Collection("GameText")]
public sealed class CharacterStatsPreviewTests
{
    private static readonly byte[] s_progressionJson = File.ReadAllBytes(RepositoryPaths.ConfigFile("progression.json"));
    private static readonly ProgressionConfig s_config = ProgressionConfig.LoadFromJson(System.Text.Encoding.UTF8.GetString(s_progressionJson));
    private static readonly ItemRules s_rules = ItemRules.LoadShippedDefaults();

    [Fact]
    public void Update_HoveringPlus_PreviewEqualsServerComputationWithOneMorePoint()
    {
        CharacterStatsPreview preview = new();

        Run(preview, s_config, 20, 10_000_000, PrimaryAttributeId.MaxHealth, maxHealth: 4, attack: 6).Should().BeTrue();

        CharacterProgressionState expected = new();
        expected.SetAttribute(PrimaryAttributeId.MaxHealth, 5);
        expected.SetAttribute(PrimaryAttributeId.Attack, 6);
        DerivedCharacterStats server = CharacterStatCalculator.Compute(s_rules, s_config, Inventory(), 0, expected);
        preview.Preview.Should().Be(server, "the client preview runs the same calculator the server runs");
        preview.PreviewAttribute.Should().Be(PrimaryAttributeId.MaxHealth);
        (preview.Preview.MaxHealth - preview.Current.MaxHealth).Should().BeApproximately(s_config.Attributes.MaxHealth.MaxHealth, 1e-3f);
        SheetValueTexts texts = new();
        texts.Refresh(preview);
        _ = texts.Get(Index("stat.max_hp"), out bool health);
        _ = texts.Get(Index("stat.crit"), out bool crit);
        health.Should().BeTrue("max health changes with a MaxHealth point");
        crit.Should().BeFalse("crit does not change with MaxHealth");
    }

    [Fact]
    public void Update_HoveringRealmCappedAttribute_BlocksPreviewUntilBreakthrough()
    {
        CharacterStatsPreview preview = new();
        Run(preview, s_config, 20, 10_000_000, PrimaryAttributeId.MaxHealth, maxHealth: 25, power: 100UL).Should().BeTrue();
        preview.PreviewAttribute.Should().BeNull("Tier 1 caps MaxHealth at 25 steps");

        Run(preview, s_config, 20, 10_000_000, PrimaryAttributeId.MaxHealth, maxHealth: 25, power: 10_000UL).Should().BeTrue();
        preview.PreviewAttribute.Should().Be(PrimaryAttributeId.MaxHealth, "Tier 2 raises MaxHealth cap to 50 steps");
    }

    [Fact]
    public void Update_HoveringCappedAttributeAtMax_ShowsNoPreview()
    {
        CharacterStatsPreview preview = new();
        Run(preview, s_config, 20, 10_000_000, PrimaryAttributeId.MaxStamina, maxStamina: 20).Should().BeTrue();

        preview.PreviewAttribute.Should().BeNull("capped attributes at MaxSteps must not preview another step");
        preview.Preview.Should().Be(preview.Current);
    }

    [Fact]
    public void Update_NoUnspentPoints_ShowsNoPreview()
    {
        CharacterStatsPreview preview = new();
        Run(preview, s_config, 20, 0, PrimaryAttributeId.Attack).Should().BeTrue();

        preview.PreviewAttribute.Should().BeNull("the server would reject the point, so nothing is previewed");
        preview.Preview.Should().Be(preview.Current);
    }

    [Fact]
    public void Update_BeforeConfigSync_ReportsNoStats()
    {
        CharacterStatsPreview preview = new();
        Run(preview, null, 5, 3, PrimaryAttributeId.Attack).Should().BeFalse();
        preview.Config.Should().BeNull();
    }

    [Fact]
    public void Gain_ShippedConfig_ListsEveryNonZeroEffect()
    {
        StatText.Gain(s_config.Attributes.Get(PrimaryAttributeId.Attack)!).Should().Contain("%");
        foreach (PrimaryAttributeId attr in CharacterStatsPreview.Attributes)
        {
            StatText.Gain(s_config.Attributes.Get(attr)!).Should().NotBeEmpty($"{attr} must show what a point does");
        }
    }

    [Fact]
    public void SheetValues_EveryOne_HasWordsAValueAndATip()
    {
        CharacterStatsPreview preview = new();
        _ = Run(preview, s_config, 30, 0, null, maxHealth: 20);
        SheetReading reading = new(preview.Current, s_config, preview.Level);

        SheetValues.All.Should().HaveCount(14);
        foreach (SheetValue value in SheetValues.All)
        {
            value.LabelKey.Should().StartWith("stat.");
            value.Write(reading).Should().NotBeEmpty();
            value.Tip(reading).Should().NotBeEmpty();
        }

        SheetValues.All[Index("stat.def")].Write(reading).Should().EndWith("%)", "defense shows its reduction against a same-level monster");
    }

    [Fact]
    public void SyncedProgressionConfigApply_ValidAndInvalidDocuments_KeepsLastGoodConfig()
    {
        SyncedProgressionConfig synced = new();
        synced.Apply(Catalog(s_progressionJson)).Should().BeTrue();
        ProgressionConfig? good = synced.Current;
        good.Should().NotBeNull();

        synced.Apply(Catalog("{\"maxLevel\": 1}"u8.ToArray())).Should().BeFalse();
        synced.Apply(new ConfigCatalog(9, [])).Should().BeFalse();
        synced.Current.Should().BeSameAs(good);
    }

    [Fact]
    public void Sheet_OfAHeroOfAModsRace_ShowsThatRacesNumbers()
    {
        const ushort Drake = 40;
        JsonNode races = JsonNode.Parse(TestRaces.ShippedJson())!;
        JsonNode drake = races["races"]![0]!.DeepClone();
        drake["id"] = Drake;
        drake["code"] = "drake";
        drake["statModifiers"] = new JsonObject { ["maxHealth"] = 250 };
        races["races"]!.AsArray().Add(drake);
        SyncedRaceCatalog synced = TestRaces.Synced(Encoding.UTF8.GetBytes(races.ToJsonString()));
        synced.Current!.FindRace(Drake).Should().NotBeNull();

        float human = MaxHealthOnSheet(synced, 1);
        float ofTheMod = MaxHealthOnSheet(synced, Drake);

        ofTheMod.Should().BeApproximately(human + 250f, 0.5f);
    }

    private static int Index(string key)
    {
        for (int i = 0; i < SheetValues.All.Length; i++)
        {
            if (SheetValues.All[i].LabelKey == key)
            {
                return i;
            }
        }

        throw new ArgumentOutOfRangeException(nameof(key), key, "Not a value of the sheet.");
    }

    private static float MaxHealthOnSheet(SyncedRaceCatalog races, ushort raceId)
    {
        SubstituteWorldSession world = new();
        try
        {
            world.Inner.Races.Returns(races);
            world.Inner.Growth.RaceId.Returns(raceId);
            world.Inner.Items.Returns(new SyncedItemCatalog());
            CharacterStatsPreview preview = new();
            preview.Update(world, world, world, s_config, null).Should().BeTrue();
            return preview.Current.MaxHealth;
        }
        finally
        {
            ((IAsyncDisposable)world).DisposeAsync().AsTask().GetAwaiter().GetResult();
        }
    }

    private static ConfigCatalog Catalog(byte[] json) =>
        new(1, [new ConfigCatalogEntry(ProgressionConfig.DocumentName, ConfigContentHash.Compute(json), 1, json)]);

    private static InventoryContainer Inventory()
    {
        InventoryContainer inv = new(PlayerInventoryLayout.TotalCapacity);
        inv.SetSlot(0, new ItemSlot(StarterGameCatalog.IronSword, 1, 0UL, 200f));
        inv.SetSlot(PlayerInventoryLayout.ChestSlot, new ItemSlot(StarterGameCatalog.IronChestplate, 1, 0UL, 260f));
        return inv;
    }

    private static bool Run(CharacterStatsPreview preview, ProgressionConfig? config, ushort level, uint unspent, PrimaryAttributeId? hovered, uint maxHealth = 0, uint attack = 0, uint maxStamina = 0, ulong power = 200_000_000_000UL)
    {
        // Points in CharacterStatsPreview.Attributes order: MaxHealth, MaxMana, Attack, SpellPower, Defense, MagicResist, MaxStamina, Critical, Agility.
        uint[] points = [maxHealth, 0, attack, 0, 0, 0, maxStamina, 0, 0];
        InventoryContainer inv = Inventory();
        ItemSlot[] slots = new ItemSlot[inv.Capacity];
        for (int i = 0; i < slots.Length; i++)
        {
            slots[i] = inv.GetSlot(i);
        }

        return preview.Update(config, s_rules, level, unspent, points, slots, 0, hovered, power);
    }
}
