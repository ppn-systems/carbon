// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>Puts the enhance tab together: the anvil's stage, the notes beside it and what stands under it.</summary>
internal sealed class EnhanceView
{
    private readonly ForgeWork _work;
    private readonly EnhanceStageView _stage;
    private readonly EnhanceNotesView _notes;
    private readonly EnhanceFootView _foot;

    public EnhanceView(ForgeEnhancementVfx vfx, ForgeWork work)
    {
        _work = work;
        _stage = new EnhanceStageView(vfx);
        _notes = new EnhanceNotesView(vfx, work);
        _foot = new EnhanceFootView(vfx);
    }

    public void Forget() => _foot.Forget();

    public void Step(float dt, EnhancePlan plan, bool reduceMotion) => _foot.Step(dt, plan, reduceMotion);

    public void DrawSkin(in ForgeFrame frame, EnhancePlan plan, int choice)
    {
        RectangleF stage = ForgeAnvilLayout.GetStageRect(frame.Forge.Ox, frame.Forge.Oy);
        UiSurface.DrawCard(frame.Window.SpriteBatch, frame.Window.Skin, in stage);
        _stage.DrawSkin(in frame);
        if (this.ShowsFoot(plan))
        {
            _foot.DrawSkin(in frame, plan, choice);
        }
    }

    public void DrawGeometry(in ForgeFrame frame, EnhancePlan plan)
    {
        ItemSlot item = frame.Forge.Item;
        _stage.DrawGeometry(in frame, in item);
        if (this.ShowsFoot(plan))
        {
            _foot.DrawGeometry(in frame, plan);
        }
    }

    public void DrawText(in ForgeFrame frame, UiGlyphQueue signs, EnhancePlan plan, int choice)
    {
        ItemSlot item = frame.Forge.Item;
        _stage.DrawText(in frame, in item);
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
}
