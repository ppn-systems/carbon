// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Hud.Reveal;
using Carbon.Items.Definitions;

namespace Carbon.ScreenshotTool.Drivers;

/// <summary>
/// The reveal with a made-up draw (<c>CARBON_CAPTURE_REVEAL=common|rarest</c>), which asks nothing of the server, or a
/// real opening (<c>open</c>) of the first bag in the hotbar. The shot is taken as the reveal starts, so
/// <c>CARBON_CAPTURE_FRAMES</c> films it at 15 frames a second.
/// </summary>
/// <param name="setup">What the drivers are built from.</param>
internal sealed class RevealCaptureDriver(CaptureSetup setup) : CaptureDriver
{
    private const int OpenFrame = 45;
    private const int PressAgain = 30;
    private const int HotbarSlots = 9;

    private readonly string? _draw = setup.Words.Reveal;

    public override void AfterRender(in CaptureFrame view)
    {
        if (_draw is null || view.Frame < OpenFrame)
        {
            return;
        }

        if (string.Equals(_draw, "open", StringComparison.Ordinal))
        {
            if (!setup.Hud.Reveal.Show.IsOpen && (view.Frame - OpenFrame) % PressAgain == 0)
            {
                this.UseBag();
            }
        }
        else if (view.Frame == OpenFrame)
        {
            this.Open();
        }
    }

    public override bool IsCaptureWaiting(in CaptureFrame view) =>
        _draw is not null && (view.Frame < OpenFrame || !setup.Hud.Reveal.Show.IsOpen);

    // As the player does it: the bag in hand, and the use key.
    private void UseBag()
    {
        for (byte slot = 0; slot < HotbarSlots; slot++)
        {
            if (setup.Session.Items.Rules.Items.TryGet(setup.Session.GetInventorySlot(slot).ItemId, out ItemArchetype? item)
                && item.BagPlaces > 0)
            {
                setup.Session.Bag.SelectHotbarSlot(slot);
                _ = setup.Session.TryTriggerPrimaryAction(setup.Session.LocalPlayerInterpolatedPosition);
                return;
            }
        }
    }

    private void Open()
    {
        bool rarest = string.Equals(_draw, "rarest", StringComparison.Ordinal);
        ushort source = this.Id("tower_bag_6");
        ReadOnlySpan<RevealPrize> prizes = rarest
            ?
            [
                new RevealPrize(this.Id("starfall_greatsword"), 1),
                new RevealPrize(this.Id("iron_ingot"), 6),
                new RevealPrize(this.Id("sapphire_3"), 1),
                new RevealPrize(this.Id("wood_log"), 24),
                new RevealPrize(this.Id("enchant_scroll_greater"), 2),
            ]
            : [new RevealPrize(this.Id("wood_log"), 12)];
        ushort[] passing =
        [
            this.Id("iron_ore"), this.Id("crystal_bow"), this.Id("cloth"), this.Id("ruby_4"), this.Id("mana_tonic"),
            this.Id("ember_blade"), this.Id("bread"), this.Id("gold_ingot"),
        ];
        setup.Hud.Reveal.Open(source, setup.Session.Items.GetDisplayName(source), prizes, passing, rarest ? new Again() : null);
    }

    // Shows the button for the next draw; a press would ask nothing.
    private sealed class Again : IRevealRepeat
    {
        public bool CanRepeat => true;

        public void Repeat()
        {
        }
    }

    private ushort Id(string code) => (ushort)setup.Session.Items.Rules.ItemCatalog.ResolveId(code);
}
