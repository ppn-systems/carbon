// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Items.Forge;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Crafting.Forge;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Crafting.Enhancing;

/// <summary>Puts the enhance tab together: the anvil's stage, the notes beside it and what stands under it.</summary>
internal sealed class EnhanceView
{
    private readonly ForgeWork _work;
    private readonly EnhanceStageView _stage;
    private readonly EnhanceNotesView _notes;
    private readonly EnhanceFootView _foot;

    private readonly ForgeReceiptView _receiptView = new();
    private readonly ForgeEnhancementVfx _vfx;
    private readonly ForgeReceipt _receipt;

    public EnhanceView(ForgeEnhancementVfx vfx, ForgeWork work, AttemptChoice choice, ForgeReceipt receipt, IWorldInventoryView inventory, IWorldEconomyView economy)
    {
        _work = work;
        _vfx = vfx;
        _receipt = receipt;
        _stage = new EnhanceStageView(vfx, economy);
        _notes = new EnhanceNotesView(vfx, work, inventory, economy);
        _foot = new EnhanceFootView(vfx, choice, inventory);
    }

    public void Forget() => _foot.Forget();

    public void Step(float dt, EnhancePlan plan, bool reduceMotion) => _foot.Step(dt, plan, reduceMotion);

    public void DrawSkin(in ForgeFrame frame, EnhancePlan plan, int choice)
    {
        RectangleF stage = ForgeAnvilLayout.GetStageRect(frame.Forge.Ox, frame.Forge.Oy);
        UiSurface.DrawCard(frame.Window.SpriteBatch, frame.Window.Skin, in stage);
        if (this.ShowsFoot(plan))
        {
            _foot.DrawSkin(in frame, plan, choice);
        }
    }

    public void DrawGeometry(in ForgeFrame frame, EnhancePlan plan)
    {
        ItemSlot item = frame.Forge.Item;
        ForgeSeriesView? series = this.Series(frame.Forge);
        _stage.DrawGeometry(in frame, in item, captioned: series is null);
        if (series is not null)
        {
            _receiptView.DrawGeometry(in frame, series);
        }

        if (this.ShowsFoot(plan))
        {
            _foot.DrawGeometry(in frame, plan);
        }
    }

    public void DrawText(in ForgeFrame frame, UiGlyphQueue signs, EnhancePlan plan, int choice)
    {
        ItemSlot item = frame.Forge.Item;
        ForgeSeriesView? series = this.Series(frame.Forge);
        _stage.DrawText(in frame, in item, captioned: series is null);
        if (series is not null)
        {
            _receiptView.DrawText(in frame, signs, series);
        }

        if (_work.Broken.IsEmpty && item.IsEmpty)
        {
            _ = TwoLineText.Draw(
                frame.Window.SpriteBatch,
                frame.Window.Font,
                GameText.Get("forge.no_gear"),
                ForgeAnvilLayout.GetNoteRect(frame.Forge.Ox, frame.Forge.Oy, 0f, 40f),
                UiPalette.TextMuted,
                scale: UiMetrics.BodyScale);
            return;
        }

        _notes.Draw(in frame, signs, plan, in item);
        if (this.ShowsFoot(plan))
        {
            _foot.DrawText(in frame, signs, plan, choice);
        }
    }

    public bool TryHover(Vector2 mouse, in ForgeContext context, EnhancePlan plan, out ItemSlot item, out RectangleF anchor)
    {
        item = ItemSlot.Empty;
        anchor = default;
        return this.ShowsFoot(plan) && _foot.TryHover(mouse, in context, plan, out item, out anchor);
    }

    private bool ShowsFoot(EnhancePlan plan) => plan.Step is not null && _work.Broken.IsEmpty;

    private ForgeSeriesView? Series(in ForgeContext context) => _receipt.Read(
        in context, _vfx.IsActive && _vfx.PlayingOutcome == EnhancementOutcome.None, !_work.Broken.IsEmpty);
}
