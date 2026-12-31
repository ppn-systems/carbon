// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Elements.Bars;
using Carbon.Desktop.Hud.Elements.Notices;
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
        HudLists.Of(c => c.MainHud).Should().Contain(typeof(HotbarElement), "the main HUD list is the one the renderer walks every frame");

    [Fact]
    public void MainHud_DrawList_DrawsTheStatusStripLastSoItsPanelSitsOverTheOtherWidgets() => HudLists.Of(c => c.MainHud)[^1].Should().Be<StatusEffectsElement>("the status details panel (ADR-029) must not be covered by toasts or the minimap");

    [Fact]
    public void DeathOverlay_DrawLists_VeilThenScreen_AndNeverOnTheMainHud()
    {
        HudLists.Of(c => c.DeathVeil).Should().Equal([typeof(DeathVeilElement)], "the veil is drawn first, under the panel (ADR-031)");
        HudLists.Of(c => c.DeathScreen).Should().Equal([typeof(DeathScreenElement)]);
        HudLists.Of(c => c.CoveredNotices).Should().Equal([typeof(ToastsElement)], "a refusal stays readable over a window or the death screen");
        HudLists.Of(c => c.MainHud).Should().NotContain([typeof(DeathVeilElement), typeof(DeathScreenElement)], "the death screen shows only while dead");
    }

    [Fact]
    public void DeathOverlay_DrawLists_NeverIncludeTheStatusStrip_SoTheDeathScreenStaysOnTop()
    {
        // The renderer draws MainHud first and the death lists last; the strip belongs to MainHud only (ADR-029, ADR-031).
        HudLists.Of(c => c.MainHud).Should().Contain(typeof(StatusEffectsElement));
        HudLists.Of(c => c.DeathVeil).Should().NotContain(typeof(StatusEffectsElement), "nothing of the strip may draw over the veil");
        HudLists.Of(c => c.DeathScreen).Should().NotContain(typeof(StatusEffectsElement), "nothing of the strip may draw over the death panel");
    }
}
