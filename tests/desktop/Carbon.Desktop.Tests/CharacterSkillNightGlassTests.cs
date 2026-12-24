// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Progression.Config;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The character and skill windows on the shared frame (docs/art/hud-ui.md).</summary>
public sealed class CharacterSkillNightGlassTests
{
    private const int Width = 1280;
    private const int Height = 720;

    [Fact]
    public void CloseCross_IsHitWhereTheFrameDrawsIt()
    {
        PlayerModalLayout sheet = PlayerModalTabs.ComputeCompactLayout(Width, Height);
        PlayerModalLayout skills = PlayerModalTabs.ComputeSkillsLayout(Width, Height);
        Vector2 sheetCorner = Corner(Close(in sheet));
        Vector2 skillsCorner = Corner(Close(in skills));

        CharacterSheetModalWidget.TryHitTestCloseButton(sheetCorner, Width, Height).Should().BeTrue();
        ClassSkillsModalWidget.TryHitTestCloseButton(skillsCorner, Width, Height).Should().BeTrue();
        SkillMasterModalWidget.TryHitTestCloseButton(skillsCorner, Width, Height).Should().BeTrue();
    }

    [Fact]
    public void BackToBagButton_DoesNotCoverTheCloseCross()
    {
        PlayerModalLayout sheet = PlayerModalTabs.ComputeCompactLayout(Width, Height);
        PlayerModalLayout skills = PlayerModalTabs.ComputeSkillsLayout(Width, Height);

        PlayerModalTabs.GetBackToInventoryButtonRect(in sheet).Right.Should().BeLessThanOrEqualTo(Close(in sheet).X);
        PlayerModalTabs.GetBackToInventoryButtonRect(in skills).Right.Should().BeLessThanOrEqualTo(Close(in skills).X);
    }

    [Fact]
    public void SkillMasterTrainButtons_SitUnderTheTextRowsAndTheCardsClearTheStrip()
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeSkillsLayout(Width, Height);
        RectangleF card = ClassSkillsLayout.GetCardRect(in layout, 0);
        RectangleF button = ClassSkillsLayout.GetTrainButtonRect(in layout, 0);

        button.Y.Should().BeGreaterThanOrEqualTo(card.Y + 38f, "the name and summary rows use the card's whole width");
        button.Bottom.Should().BeLessThanOrEqualTo(card.Bottom);
        button.Right.Should().BeLessThanOrEqualTo(card.Right);
        ClassSkillsLayout.GetCardRect(in layout, ClassSkillsLayout.MaxRenderedCards - 1).Bottom
            .Should().BeLessThanOrEqualTo(ClassSkillsLayout.GetBarStripRect(in layout).Y);
    }

    [Fact]
    public void AttributeRow_IsMarked_WhenPotentialOrRealmIsMissing()
    {
        ProgressionConfig cfg = ProgressionConfig.LoadShippedDefaults();
        const PrimaryAttributeId Attack = PrimaryAttributeId.Attack;
        ulong cost = cfg.GetAttributeCost(Attack).ComputeBatchCost(0U, 1);
        uint realmCap = cfg.GetEffectiveMaxSteps(PrimaryAttributeId.MaxStamina, 100UL);

        CharacterSheetModalWidget.LacksRequirement(cfg, Attack, 0U, 100UL, cost - 1UL).Should().BeTrue();
        CharacterSheetModalWidget.LacksRequirement(cfg, Attack, 0U, 100UL, cost).Should().BeFalse();
        CharacterSheetModalWidget.LacksRequirement(cfg, PrimaryAttributeId.MaxStamina, realmCap, 100UL, ulong.MaxValue).Should().BeTrue();
    }

    [Theory]
    [InlineData(300f, 150f)]
    [InlineData(40f, 40f)]
    public void CharacterSheet_ALongNameGivesWay_SoTheTitleIsReadWhole(float nameWidth, float shown) =>
        CharacterSheetModalWidget.HeroNameWidth(nameWidth, separatorWidth: 10f, titleWidth: 80f, lineWidth: 240f).Should().Be(shown);

    private static RectangleF Close(in PlayerModalLayout layout) =>
        UiWindowFrame.CloseRect(new RectangleF(layout.Ox, layout.Oy, layout.PanelW, layout.PanelH), layout.Scale);

    // A point just inside the frame's cross, outside the smaller buttons the windows drew before.
    private static Vector2 Corner(RectangleF r) => new(r.X + 1f, r.Y + 1f);
}
