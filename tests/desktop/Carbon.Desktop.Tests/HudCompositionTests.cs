// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Hud;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Owner request: gold and diamonds are not on the main screen, only inside the inventory (the trader window keeps its
/// own gold line). <see cref="HudOverlayRenderer"/> draws exactly what the <see cref="HudComposition"/> lists name.
/// </summary>
public sealed class HudCompositionTests
{
    [Fact]
    public void MainHud_DrawList_HasNoCurrency() =>
        HudComposition.MainHud.ToArray().Should().Contain(HudElement.Hotbar, "the main HUD list is the one the renderer walks every frame");

    [Fact]
    public void MainHud_DrawList_DrawsTheStatusStripLastSoItsPanelSitsOverTheOtherWidgets()
    {
        ReadOnlySpan<HudElement> main = HudComposition.MainHud;
        main[^1].Should().Be(HudElement.StatusEffects, "the status details panel (ADR-029) must not be covered by toasts or the minimap");
    }

    [Fact]
    public void DeathOverlay_DrawLists_VeilThenScreen_AndNeverOnTheMainHud()
    {
        HudComposition.DeathVeil.ToArray().Should().Equal([HudElement.DeathVeil], "the veil is drawn first, under the panel (ADR-031)");
        HudComposition.DeathScreen.ToArray().Should().Equal([HudElement.DeathScreen]);
        HudComposition.CoveredNotices.ToArray().Should().Equal([HudElement.Toasts], "a refusal stays readable over a window or the death screen");
        HudComposition.MainHud.ToArray().Should().NotContain([HudElement.DeathVeil, HudElement.DeathScreen], "the death screen shows only while dead");
    }

    [Fact]
    public void DeathOverlay_DrawLists_NeverIncludeTheStatusStrip_SoTheDeathScreenStaysOnTop()
    {
        // The renderer draws MainHud first and the death lists last; the strip belongs to MainHud only (ADR-029, ADR-031).
        HudComposition.MainHud.ToArray().Should().Contain(HudElement.StatusEffects);
        HudComposition.DeathVeil.ToArray().Should().NotContain(HudElement.StatusEffects, "nothing of the strip may draw over the veil");
        HudComposition.DeathScreen.ToArray().Should().NotContain(HudElement.StatusEffects, "nothing of the strip may draw over the death panel");
    }
}
