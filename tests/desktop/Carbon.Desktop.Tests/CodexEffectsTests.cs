// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Codex;
using Carbon.App.Hud.Codex.Effects;
using Carbon.App.Hud.Common;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Hud.Status.StatusEffects;
using Carbon.App.Networking.Configuration;
using Carbon.App.Networking.Session;
using Carbon.Desktop.Tests.Fakes;
using Carbon.App.Ui.Fonts;
using Carbon.App.Ui.Skin;
using Carbon.App.VectorArt;
using Carbon.Combat.Statuses;
using Carbon.Combat.Statuses.Config;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The status effects of the codex: every effect has a cell, its words and a page, and all are reached (prompt 452).</summary>
[Collection(GameTextGroup.Name)]
public sealed class CodexEffectsTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;

    private static readonly StatusEffectCatalog s_shipped = StatusEffectLoader.ShippedDefaults();

    private readonly GraphicsDevice _device = new(HeadlessGl.Create());
    private readonly SpriteBatch _sprites;
    private readonly GeometryBatch _geometry;
    private readonly NineSliceUiSkin _skin;
    private readonly MultiplayerSession _world = new(new ServerOptions(), TestMachine.Paths());
    private readonly ILocalizer _previous = GameText.Current;
    private readonly IVectorArtLibrary _art = VectorArtLibrary.LoadOrDefault(TestMachine.Resources)!;

    public CodexEffectsTests()
    {
        _sprites = new SpriteBatch(_device);
        _geometry = new GeometryBatch(_device);
        _skin = NineSliceUiSkin.Load(_device, TestMachine.Resources);
        _world.Feature<GameConfigSession>().Apply(ShippedConfig.Catalog(
            "items", "food", "recipes", "enhancement", "repair", "monsters", "progression", "enchantments", "status_effects", "skills"));
    }

    public void Dispose()
    {
        GameText.Current = _previous;
        _skin.Dispose();
        _geometry.Dispose();
        _sprites.Dispose();
        _device.Dispose();
        _world.DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void EveryEffect_HasACell_ItsWords_AndAPageWithNothingLeftEmpty(string code)
    {
        using BitmapFont font = this.Bake(code);
        using GameFontSet fonts = new(font);
        CodexModalWidget codex = this.Codex(_world);
        CodexModalState state = new() { ActiveTab = CodexModalTab.Effects };
        IReadOnlyDictionary<string, string> own = LocaleCatalog.Load(LocaleCatalog.TryFindDirectory(TestMachine.Resources)!).GetTable(code);
        _world.StatusEffectDefinitions.Effects.Select(static e => e.Id).Should().Equal(s_shipped.Effects.Select(static e => e.Id));

        this.Draw(codex, state, fonts);
        codex.Effects.Shown.Should().Equal(_world.StatusEffectDefinitions.Effects);
        foreach (StatusEffectDefinition effect in _world.StatusEffectDefinitions.Effects)
        {
            own.Should().ContainKey("status_effects." + effect.Key + ".name").And.ContainKey("status_effects." + effect.Key + ".desc");
            state.SelectedEffectId = effect.Id;
            this.Draw(codex, state, fonts);

            CodexProseLine[] lines = [.. Enumerable.Range(0, codex.Effects.Prose.Count).Select(i => codex.Effects.Prose[i])];
            lines.Count(static l => l.Length == 0).Should().Be(1, $"{effect.Key} has only the gap under its description");
            lines.Should().Contain(l => l.Label == GameText.Get("codex_effect.label.lasts"), effect.Key);
            lines.Select(static l => l.Text).Should().NotContain(static t => t.Contains('{'), effect.Key);
        }
    }

    [Fact]
    public void Filters_ShowTheGoodOrTheBad_AndChooseTheFirst()
    {
        CodexModalWidget codex = this.Codex(_world);
        CodexModalState state = new() { ActiveTab = CodexModalTab.Effects };
        CodexEffectsLayout layout = new(CodexModalLayout.Compute(Width, Height));

        foreach ((int filter, StatusCategory category) in new[] { (1, StatusCategory.Buff), (2, StatusCategory.Debuff) })
        {
            codex.HandleClick(WindowRecordStage.Middle(layout.FilterRect(filter)), state, Width, Height).Should().BeTrue();

            codex.Effects.Shown.Should().NotBeEmpty().And.OnlyContain(e => e.Category == category);
            state.SelectedEffectId.Should().Be(codex.Effects.Shown[0].Id);
        }
    }

    [Fact]
    public void AnItemAndAMonsterNamedOnAPage_OpenTheirPages()
    {
        using BitmapFont font = this.Bake("en");
        using GameFontSet fonts = new(font);
        IWorldCombatView combat = Substitute.For<IWorldCombatView>();
        combat.StatusEffectDefinitions.Returns(_world.StatusEffectDefinitions);
        combat.Monsters.Returns(_world.Monsters);
        combat.Skills.Returns(_world.Skills);
        combat.IsLocalPlayerCreative.Returns(true);
        CodexModalWidget codex = this.Codex(combat);
        ushort poisoned = s_shipped.Effects.Single(static e => e.Key == "poisoned").Id;
        bool item = false;
        bool monster = false;

        CodexModalState state = new() { ActiveTab = CodexModalTab.Effects, SelectedEffectId = poisoned };
        this.Draw(codex, state, fonts);
        RectangleF text = new CodexEffectsLayout(CodexModalLayout.Compute(Width, Height)).Text;
        CodexProse prose = codex.Effects.Prose;
        for (int i = 0; i < prose.Count; i++)
        {
            CodexProseLine line = prose[i];
            if (!line.IsLink || !prose.TryGetRect(i, in text, 0, out RectangleF row))
            {
                continue;
            }

            state.ActiveTab = CodexModalTab.Effects;
            codex.HandleClick(WindowRecordStage.Middle(row), state, Width, Height);
            if (line.Item != 0)
            {
                state.ActiveTab.Should().Be(CodexModalTab.Compendium);
                state.SelectedCompendiumItemId.Should().Be(line.Item);
                item = true;
            }
            else
            {
                state.ActiveTab.Should().Be(CodexModalTab.Bestiary);
                state.SelectedMonsterArchetypeId.Should().Be(line.Monster);
                monster = true;
            }
        }

        item.Should().BeTrue("the antidote takes poison away");
        monster.Should().BeTrue("some monsters poison");
    }

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void TheSixTabs_FitAndAreReachedByKeyboardAndMouse(string code)
    {
        using BitmapFont font = this.Bake(code);
        CodexModalLayout layout = CodexModalLayout.Compute(Width, Height);
        CodexModalWidget codex = this.Codex(_world);
        CodexModalState state = new();
        FocusTargets targets = new();
        codex.CollectFocus(targets, state, Width, Height);

        Enum.GetValues<CodexModalTab>().Should().HaveCount(CodexModalLayout.Tabs).And.HaveCount(6);
        foreach (CodexModalTab tab in Enum.GetValues<CodexModalTab>())
        {
            string label = GameText.Get("codex.tab." + tab.ToString().ToLowerInvariant());
            font.MeasureString(label, TextLayoutOptions.Default, UiMetrics.BodyScale).Width
                .Should().BeLessThan(layout.TabRect(tab).Width, label);
            targets[(int)tab].Should().Be(layout.TabRect(tab));
            codex.HandleClick(WindowRecordStage.Middle(targets[(int)tab]), state, Width, Height);
            state.ActiveTab.Should().Be(tab);
        }

        // Every effect shown has a stop of its own.
        state.ActiveTab = CodexModalTab.Effects;
        targets.Clear();
        codex.CollectFocus(targets, state, Width, Height);
        targets.Count.Should().BeGreaterThan(CodexModalLayout.Tabs + CodexEffectsLayout.Filters + 1);
    }

    [Fact]
    public void UnchangedFrames_AllocateNothing()
    {
        using BitmapFont font = this.Bake("vi");
        using GameFontSet fonts = new(font);
        CodexModalWidget codex = this.Codex(_world);
        CodexModalState state = new()
        {
            ActiveTab = CodexModalTab.Effects,
            SelectedEffectId = s_shipped.Effects.Single(static e => e.Key == "poisoned").Id,
        };
        CodexEffectsLayout layout = new(CodexModalLayout.Compute(Width, Height));
        Vector2 mouse = WindowRecordStage.Middle(layout.FilterRect(1));

        AllocationProbe.Measure(50, warmupIterations: 50, _ => this.Draw(codex, state, fonts, mouse)).Bytes.Should().Be(0L);
    }

    private BitmapFont Bake(string code)
    {
        Localizer words = new(LocaleCatalog.Load(LocaleCatalog.TryFindDirectory(TestMachine.Resources)!));
        _ = words.SetLanguage(code);
        GameText.Current = words;
        return PriceLineFitTests.Bake(code);
    }

    private CodexModalWidget Codex(IWorldCombatView combat) => new(combat, _world, _world.Codex, _world.Achievements, effectIcons: new CodexStatusIcons());

    private void Draw(CodexModalWidget codex, CodexModalState state, GameFontSet fonts, Vector2? mouse = null) =>
        codex.Render(
            new WindowFrame(_art, _sprites, _geometry, _skin, fonts, Matrix4x4.Identity, Matrix4x4.Identity, Width, Height, mouse, 0f, 1f),
            state,
            pointerDown: false);
}
