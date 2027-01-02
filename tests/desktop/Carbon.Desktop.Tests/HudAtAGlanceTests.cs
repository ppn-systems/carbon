// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.App.Abstractions.Catalogs;
using Carbon.App.Abstractions.Configuration.Profiles;
using Carbon.App.Abstractions.Configuration.Settings;
using Carbon.App.Abstractions.Configuration.Synced;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.StatusEffects;
using Carbon.App.Abstractions.World.Activities.Runs;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Abstractions.World.Social;
using Carbon.App.Hud.Activities.Bosses;
using Carbon.App.Hud.Activities.Quests;
using Carbon.App.Hud.Banners;
using Carbon.App.Hud.Character.Skills;
using Carbon.App.Hud.Common;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Hud.Crafting.Recipes;
using Carbon.App.Hud.ItemCells.Cards;
using Carbon.App.Hud.Social.Party;
using Carbon.App.Hud.Status.StatusEffects;
using Carbon.App.Hud.Status.Targeting;
using Carbon.App.Hud.Status.Vitals;
using Carbon.App.Ui.Fonts;
using Carbon.App.Ui.Skin;
using Carbon.App.VectorArt;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Adventures.WorldBosses;
using Carbon.Contracts.Items.Inventory;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;
using Carbon.Progression.Quests;
using Carbon.Progression.Skills;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The HUD is read at a glance (prompt 281): one thing per slot and card, nothing cut, nothing covered.</summary>
[Collection(GameTextGroup.Name)]
public sealed class HudAtAGlanceTests : IAsyncDisposable
{
    private const int Width = 1280;
    private const int Height = 720;

    private static readonly DateTimeOffset s_now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private readonly string _language = GameText.Current.Language;
    private readonly BitmapFont _font;
    private readonly GameFontSet _fonts;
    private readonly GraphicsDevice _device = new(HeadlessGl.Create());
    private readonly SpriteBatch _sprites;
    private readonly RecordingWorldSession _world = new();
    private readonly SubstituteWorldSession _window = new();

    public HudAtAGlanceTests()
    {
        _ = GameText.Current.SetLanguage("en");
        _font = Bake("en");
        _fonts = new GameFontSet(_font);
        _sprites = new SpriteBatch(_device);
    }

    public async ValueTask DisposeAsync()
    {
        await _world.DisposeAsync().ConfigureAwait(true);
        await ((IAsyncDisposable)_window).DisposeAsync().ConfigureAwait(true);
        _sprites.Dispose();
        _fonts.Dispose();
        _font.Dispose();
        _device.Dispose();
        _ = GameText.Current.SetLanguage(_language);
    }

    [Fact]
    public void A_waiting_skill_shows_one_number_and_no_cost()
    {
        ushort skill = SkillBookCatalog.Embedded.All.ToArray()[0].Id;
        _window.EquippedSkills[0] = skill;
        _window.Inner.Growth.GetSkillRank(skill).Returns((byte)3);
        _window.Inner.Waits.Cooldown(skill).Returns(4.2f);
        SyncedSkillCatalog skills = new();
        _window.Inner.Skills.Returns(skills);
        SkillBarWidget bar = new();

        int drawn = this.Sprites(() => bar.DrawText(_sprites, _fonts, _window, Width, Height, hoveredSkillId: 0));
        int oneNumber = this.Sprites(() => UiText.DrawCenteredText(_sprites, _fonts.Numeric, "5", new RectangleF(0f, 0f, 48f, 48f), UiPalette.TextPrimary, UiPalette.TextOutline, 1.15f));

        drawn.Should().Be(oneNumber, "no key, no cost and no rank under a wait");
        Number(4.2f).Should().Be("5");
        Number(12f).Should().Be("12");
        Number(0.95f).Should().Be("1");
        Number(0.3f).Should().Be("0.3");
        Number(0.01f).Should().BeEmpty();

        static string Number(float cooldown) => SkillSlotFace.Number(cooldown, stackalloc char[16]).ToString();
    }

    [Fact]
    public void A_pinned_ingredient_shows_its_icon_and_count_uncut()
    {
        _world.Items.Apply(CraftingExplainTests.Catalog("items", "recipes", "enhancement", "repair", "crafting_fees")).Should().BeTrue();
        CraftingRecipe recipe = _world.Items.Rules.Recipes.All.ToArray().OrderByDescending(static r => r.Ingredients.Count).First();
        CharacterMarks marks = new();
        _ = marks.TryTogglePin(recipe.Id);
        PinnedCards cards = new(marks);
        PinnedTrackerWidget tracker = new(cards);
        cards.Step(_world, _world, null);
        VectorArtLibrary art = VectorArtLibrary.LoadOrDefault(TestMachine.Resources)!;
        RightColumnFit fit = new();
        fit.SetPins([tracker.FullHeight(0)]);
        fit.Arrange(100f, 600f, cardAboveTop: 40f);
        using GeometryBatch geometry = new(_device);

        geometry.Begin();
        tracker.DrawGeometry(geometry, art, fit, Width, 100f, time: 0f, GraphicsQuality.High);
        int vertices = BatchContents.VertexCount(geometry);
        geometry.End();

        vertices.Should().BePositive("every cell has its ingredient's icon");
        // A recipe with more ingredients than cells names the rest in its last cell, so none is lost.
        ReadOnlySpan<PinnedIngredient> cells = cards[0].Ingredients.AsSpan(0, cards[0].IngredientCount);
        cells.Length.Should().Be(PinnedCards.MaxCells);
        int hidden = recipe.Ingredients.Count - (PinnedCards.MaxCells - 1);
        cells[^1].Count.Should().Be("+" + hidden.ToString(CultureInfo.InvariantCulture));
        cells[^1].Name.Split('\n').Should().HaveCount(hidden);
        foreach (CraftingRecipe each in _world.Items.Rules.Recipes.All.ToArray())
        {
            foreach (RecipeIngredient ingredient in each.Ingredients)
            {
                // The widest a count gets when met: on one line when short, else the need under what is there.
                string whole = $"{ingredient.Quantity}/{ingredient.Quantity}";
                string line = whole.Length > PinnedIngredient.OneLine ? $"/{ingredient.Quantity}" : whole;
                PinnedTrackerWidget.CountScale(_font, line).Should().BeGreaterThanOrEqualTo(UiMetrics.CaptionScale * 0.95f, "{0} is not shrunk to fit", line);
                art.TryGetItem(ingredient.ItemId, out _).Should().BeTrue("ingredient {0} has a picture", ingredient.ItemId);
            }
        }
    }

    [Fact]
    public void The_longest_quest_title_of_both_languages_fits_two_lines()
    {
        foreach (string language in new[] { "vi", "en" })
        {
            _ = GameText.Current.SetLanguage(language);
            using BitmapFont font = Bake(language);
            QuestCatalog quests = QuestCatalog.Embedded;
            QuestTrackerWidget tracker = new();
            for (int i = 0; i < quests.Count; i++)
            {
                // Met, so that a quest that is handed in also shows the word for it, which must not take the title's room.
                QuestDefinition quest = quests[i];
                IQuestSession session = Substitute.For<IQuestSession>();
                session.Catalog.Returns(quests);
                session.View.Returns(new QuestView(true, i, true, 1_000_000L, true));
                tracker.Prepare(session, ItemRules.LoadShippedDefaults(), font);

                _sprites.Begin();
                tracker.DrawText(_sprites, font, session, Width, 100f);
                List<(RectangleF Bounds, uint Color)> drawn = BatchContents.TintedSprites(_sprites);
                _sprites.End();

                string title = GameText.Get("quest." + quest.Id + ".title");
                string word = quest.Kind == QuestGoalKind.Talk ? string.Empty : GameText.Get("quest.turn_in");
                drawn.Count(static q => q.Color == CardColors.Brass.PackedValue)
                    .Should().Be((title + word).Count(static c => c != ' '), "every letter of \"{0}\" is drawn and none is replaced by dots", title);
            }
        }
    }

    [Fact]
    public void A_member_who_is_away_shows_it_on_his_own_row()
    {
        PartyView party = new([new PartyMemberView("An", true, 40, 40, 20, 20), new PartyMemberView("Binh", false), new PartyMemberView("Chi", true, 40, 40, 20, 20)], 0, 0);
        PartyFrameWidget widget = new();
        foreach (float rowHeight in new[] { PartyLayout.FullRow, PartyLayout.CompactRow })
        {
            PartyLayout at = new(66f, rowHeight);
            RectangleF row = PartyFrameWidget.RowRect(1, at);

            _sprites.Begin();
            widget.DrawText(_sprites, _font, party, at, progression: null);
            List<(RectangleF Bounds, uint Color)> drawn = BatchContents.TintedSprites(_sprites);
            _sprites.End();

            List<RectangleF> muted = [.. drawn.Where(static q => q.Color == UiPalette.TextMuted.PackedValue).Select(static q => q.Bounds)];
            muted.Should().Contain(b => b.Y >= row.Y - 2f && b.Y < row.Y + 14f && b.X > PartyFrameWidget.Rect(party, at).X + 80f, "the word is at the right of the name");
            (PartyFrameWidget.RowRect(2, at).Y - row.Bottom).Should().BeGreaterThanOrEqualTo(6f, "rows stand apart");
            float mana = PartyFrameWidget.ManaBar(1, at).Bottom;
            if (!at.IsCompact)
            {
                (PartyFrameWidget.RealmTop(1, at) - mana).Should().BeGreaterThanOrEqualTo(3f);
            }
        }
    }

    [Fact]
    public void The_strip_is_as_wide_as_its_icons()
    {
        for (int count = 1; count <= StatusEffectStripLayout.IconsPerRow(Width); count++)
        {
            RectangleF plate = StatusEffectStripLayout.Plate(count, Width, showMinimap: true);
            RectangleF first = StatusEffectStripLayout.Icon(0, Width, showMinimap: true);
            RectangleF last = StatusEffectStripLayout.Icon(count - 1, Width, showMinimap: true);

            plate.X.Should().Be(last.X - 4f);
            plate.Right.Should().Be(first.Right + 4f);
            plate.Width.Should().Be((count * StatusEffectStripLayout.IconSize) + ((count - 1) * StatusEffectStripLayout.Gap) + 8f);
        }
    }

    [Theory]
    [InlineData(WorldBossPhase.Announced)]
    [InlineData(WorldBossPhase.Active)]
    [InlineData(WorldBossPhase.Defeated)]
    [InlineData(WorldBossPhase.Escaped)]
    public void The_boss_card_is_as_high_as_its_lines(WorldBossPhase phase)
    {
        WorldBossView boss = new(phase, "monster.slime", new Vector2(320f, 320f), s_now.AddSeconds(90), 500, 200, 3, 12, true, 40L, 2, 4);
        WorldBossWidget widget = new();
        RectangleF card = WorldBossWidget.Rect(Width, 100f, phase);

        _sprites.Begin();
        widget.DrawText(_sprites, _font, in boss, s_now, 32f, Width, 100f);
        List<RectangleF> drawn = BatchContents.SpriteBounds(_sprites);
        _sprites.End();

        float lowest = drawn.Max(static b => b.Bottom);
        lowest.Should().BeLessThanOrEqualTo(card.Bottom);
        (card.Bottom - lowest).Should().BeLessThanOrEqualTo(14f, "no empty lines under the last one");
    }

    [Fact]
    public void Poison_does_not_hide_low_health()
    {
        IWorldReadModel world = Substitute.For<IWorldReadModel>();
        world.StatusEffectDefinitions.Returns(StatusEffectLoader.ShippedDefaults());
        world.LocalStatusEffects.Returns([new LocalStatusEffect(1, 1, 5f, 10f, 0.5f, 1, 0)]);
        world.LocalPlayerHealth.Returns(5f);
        world.LocalPlayerMaxHealth.Returns(100f);
        DamageVignetteWidget widget = new();
        using GeometryBatch geometry = new(_device);

        geometry.Begin();
        LowHealthWatch watch = new();
        watch.Step(world, 0f, inMenu: false, new DisplaySettings());
        widget.DrawGeometry(geometry, world, Width, Height, animTime: 0f, watch.Alpha);
        VertexColor[] drawn = BatchContents.Vertices(geometry).ToArray();
        geometry.End();

        uint edge = drawn[0].Color;
        (edge & 0xFFu).Should().BeGreaterThan((edge >> 8) & 0xFFu, "the outer band is red under the poison");
        drawn.Should().Contain(v => ((v.Color >> 8) & 0xFFu) > (v.Color & 0xFFu), "the poison still shows inside");
    }

    [Fact]
    public void An_item_is_not_compared_with_itself()
    {
        SyncedItemCatalog items = new();
        ItemArchetype chest = items.Rules.Items.All.ToArray().First(static d => d.Category == ItemCategory.Armor && d.EquipSlot == EquipmentSlotKind.Chest);
        ItemSlot[] slots = new ItemSlot[PlayerInventoryLayout.TotalCapacity];
        slots[0] = new ItemSlot(chest.Id, 1, Durability: chest.MaxDurability);
        slots[PlayerInventoryLayout.ChestSlot] = slots[0];
        ItemCard card = new();
        ItemSlot[] bare = [.. slots];
        bare[PlayerInventoryLayout.ChestSlot] = default;
        ItemCard alone = new();
        alone.Fill(items, null, in bare[0], 0, bare, -1);
        string[] lines = Lines(alone);

        card.Fill(items, null, in slots[PlayerInventoryLayout.ChestSlot], PlayerInventoryLayout.ChestSlot, slots, -1);
        card.Content.Compares.Should().BeFalse();
        Lines(card).Should().Equal(lines, "the worn piece is not set against itself");

        card.Fill(items, null, in slots[0], 0, slots, -1);
        card.Content.Compares.Should().BeFalse("a piece the same as the worn one has no column of differences");
        Lines(card).Should().HaveCount(lines.Length + 1, "another piece with the same stats says whose they are");

        // A card that does not know its slot, showing what is worn: the same piece, not another one.
        card.Fill(items, null, in slots[0], -1, slots, -1);
        Lines(card).Should().Equal(lines);

        // What a card says about the piece, but not how much of its set is worn: that is the only thing wearing it changes.
        static string[] Lines(ItemCard of) => [.. of.Content.Rows.ToArray().Select(static r => r.Text).Where(static t => !t.Contains("/4)", StringComparison.Ordinal))];
    }

    [Fact]
    public void The_bar_and_the_edge_warn_of_low_health_together()
    {
        IWorldReadModel world = Substitute.For<IWorldReadModel>();
        world.StatusEffectDefinitions.Returns(StatusEffectLoader.ShippedDefaults());
        world.LocalStatusEffects.Returns([]);
        world.LocalPlayerMaxHealth.Returns(100f);
        world.LocalPlayerMaxMana.Returns(100f);
        world.LocalPlayerMaxStamina.Returns(100f);
        LowHealthWatch watch = new();
        DamageVignetteWidget edge = new();
        VitalsClusterWidget bar = new();
        using GeometryBatch geometry = new(_device);

        (bool Edge, int Bar) At(float health)
        {
            world.LocalPlayerHealth.Returns(health);
            watch.Step(world, 0f, inMenu: false, new DisplaySettings());
            geometry.Begin();
            edge.DrawGeometry(geometry, world, Width, Height, animTime: 0f, watch.Alpha);
            bool drawn = BatchContents.VertexCount(geometry) > 0;
            geometry.End();
            geometry.Begin();
            bar.DrawGeometry(geometry, world, feedback: null, 0f, 0f, watch.Alpha, reduceMotion: false, reduceFlashes: false);
            int vertices = BatchContents.VertexCount(geometry);
            geometry.End();
            return (drawn, vertices);
        }

        (bool fresh, int plain) = At(27f);
        (bool low, int glowing) = At(20f);
        (bool held, int stillGlowing) = At(27f);

        fresh.Should().BeFalse();
        low.Should().BeTrue();
        held.Should().BeTrue("it stops above three tenths only");
        glowing.Should().BeGreaterThan(plain);
        stillGlowing.Should().BeGreaterThan(plain, "the bar holds as long as the edge does");
    }

    [Fact]
    public void One_who_is_down_gets_no_low_health_warning()
    {
        // A downed war fighter has one health and no death screen.
        IWorldReadModel world = Substitute.For<IWorldReadModel>();
        world.LocalPlayerHealth.Returns(1f);
        world.LocalPlayerMaxHealth.Returns(100f);
        world.Death.IsDown.Returns(true);
        LowHealthWatch watch = new();

        watch.Step(world, 0f, inMenu: false, new DisplaySettings());

        watch.Alpha.Should().Be(0f);
    }

    [Fact]
    public void No_bar_touches_a_button()
    {
        const float top = 66f;
        RectangleF bar = PlayerTargetWidget.HealthRect(top);
        for (int i = 0; i < PlayerTargetWidget.Icons.Length; i++)
        {
            RectangleF button = PlayerTargetWidget.IconRect(i, top);

            (button.Y - bar.Bottom).Should().BeGreaterThanOrEqualTo(4f);
            button.Bottom.Should().BeLessThanOrEqualTo(PlayerTargetWidget.CardRect(top).Bottom);
        }
    }

    [Fact]
    public void The_column_allocates_nothing_in_a_frame()
    {
        _world.Items.Apply(CraftingExplainTests.Catalog("items", "recipes", "enhancement", "repair", "crafting_fees")).Should().BeTrue();
        CraftingRecipe recipe = _world.Items.Rules.Recipes.All.ToArray().OrderByDescending(static r => r.Ingredients.Count).First();
        CharacterMarks marks = new();
        _ = marks.TryTogglePin(recipe.Id);
        PinnedCards cards = new(marks);
        PinnedTrackerWidget pinned = new(cards);
        WorldBossWidget boss = new();
        WorldBossView view = new(WorldBossPhase.Active, "monster.slime", default, s_now.AddSeconds(90), 500, 200, 3, 12, true, 40L, 2, 4);
        RightColumnFit fit = new();
        VectorArtLibrary art = VectorArtLibrary.LoadOrDefault(TestMachine.Resources)!;
        using NineSliceUiSkin skin = NineSliceUiSkin.Load(_device, TestMachine.Resources);
        using GeometryBatch geometry = new(_device);
        Vector2 hover = Vector2.Zero;

        void Frame(int _)
        {
            cards.Step(_world, _world, null);
            fit.SetPins([pinned.FullHeight(0)]);
            fit.Arrange(100f, 600f, cardAboveTop: 40f);
            hover = PinnedTrackerWidget.CellRect(Width, 100f + PinnedTrackerWidget.Padding, 0).Center;
            _sprites.Begin();
            pinned.DrawSkin(_sprites, skin, _font, fit, hover, Width, 100f);
            boss.DrawText(_sprites, _font, in view, s_now, 32f, Width, 300f);
            pinned.DrawText(_sprites, _font, fit, Width, 100f);
            _sprites.End();
            geometry.Begin();
            pinned.DrawGeometry(geometry, art, fit, Width, 100f, 0f, GraphicsQuality.High);
            geometry.End();
        }

        AllocationResult window = AllocationProbe.Measure(100, warmupIterations: 200, Frame);

        window.Bytes.Should().Be(0L);
    }

    private static BitmapFont Bake(string language) =>
        TestFonts.Bake(new GameFontFiles(GameFontFiles.TryFindDirectory(TestMachine.Resources)!).Faces(GameText.Current.Locales.Single(l => l.Code == language)));

    private int Sprites(Action draw)
    {
        _sprites.Begin();
        draw();
        int count = BatchContents.SpriteCount(_sprites);
        _sprites.End();
        return count;
    }
}
