// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Characterization: floating combat numbers and ground loot names moved from inline colours to <see cref="UiPalette"/>
/// tokens with the exact same values.
/// </summary>
public sealed class FeedbackColorTokenTests
{
    [Fact]
    public void ColorFor_EveryKindOfFloatingText_KeepsItsColour()
    {
        Expect(new CombatFeedbackEvent(Vector2.Zero, 12, IsCritical: false, IsHeal: true, Label: "+12 XP"), new ColorRgba(192, 132, 252, 255));
        Expect(new CombatFeedbackEvent(Vector2.Zero, 0, IsCritical: false, IsHeal: false, Label: "SLAIN!"), new ColorRgba(251, 146, 60, 255));
        Expect(new CombatFeedbackEvent(Vector2.Zero, 5, IsCritical: false, IsHeal: true), new ColorRgba(74, 222, 128, 255));
        Expect(new CombatFeedbackEvent(Vector2.Zero, 40, IsCritical: true, IsHeal: false), new ColorRgba(250, 204, 21, 255));
        Expect(new CombatFeedbackEvent(Vector2.Zero, 9, IsCritical: false, IsHeal: false), new ColorRgba(255, 244, 224, 255));
        Expect(new CombatFeedbackEvent(Vector2.Zero, 9, IsCritical: true, IsHeal: false, IsLocalVictim: true), new ColorRgba(255, 90, 90, 255));
    }

    [Fact]
    public void LootNames_KeepTheirColours()
    {
        UiPalette.LootName.Should().Be(new ColorRgba(253, 224, 71, 255));
        UiPalette.LootEnhancedName.Should().Be(new ColorRgba(34, 211, 238, 255));
    }

    private static void Expect(CombatFeedbackEvent ev, ColorRgba color) =>
        CombatFeedbackTracker.ColorFor(in ev).Should().Be(color, $"{ev} is told apart by its colour");
}
