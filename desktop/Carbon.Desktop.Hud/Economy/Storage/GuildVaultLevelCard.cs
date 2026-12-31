// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Economy.Storage;

/// <summary>How far the guild is to its next level, and the gold buttons that bring it there.</summary>
internal sealed class GuildVaultLevelCard
{
    public void DrawSkin(in HudWindowFrame f, in GuildVaultLayout layout, GuildVaultContents vault, GuildVaultViewState view, bool pointerDown)
    {
        UiSurface.DrawCard(f.SpriteBatch, f.Skin, layout.Level);
        // The bar reads like the numbers above it: all the gold given, out of the next level's total.
        float share = vault.NextLevelGold == 0L ? 1f : Math.Clamp((float)vault.Donated / vault.NextLevelGold, 0f, 1f);
        RectangleF gauge = layout.Gauge;
        UiGauge.Draw(f.SpriteBatch, f.Skin, in gauge, share, UiPalette.GaugeFill);

        if (view.ConfirmDonate >= 0)
        {
            RectangleF confirm = layout.Confirm;
            UiButton.Draw(f.SpriteBatch, f.Skin, in confirm, UiButtonKind.Primary, UiButton.Resolve(in confirm, f.Mouse, pointerDown));
            RectangleF cancel = layout.Cancel;
            UiButton.Draw(f.SpriteBatch, f.Skin, in cancel, UiButtonKind.Secondary, UiButton.Resolve(in cancel, f.Mouse, pointerDown));
            return;
        }

        for (int i = 0; i < GuildVaultLayout.DonateButtons; i++)
        {
            RectangleF button = layout.Donate(i);
            UiButton.Draw(f.SpriteBatch, f.Skin, in button, UiButtonKind.Secondary, State(in f, vault, i, in button, pointerDown));
        }
    }

    public void DrawText(in HudWindowFrame f, in GuildVaultLayout layout, GuildVaultContents vault, GuildVaultViewState view, bool pointerDown)
    {
        GuildVaultLabels labels = view.Labels;
        RectangleF line = layout.Progress;
        CaptionLine.Draw(f.SpriteBatch, f.Font, in line, labels.Progress, labels.Withdrawals);
        if (view.ConfirmDonate >= 0)
        {
            RectangleF confirm = layout.Confirm;
            UiButton.DrawLabel(f.SpriteBatch, f.Font, labels.Confirm, in confirm, UiButton.Resolve(in confirm, f.Mouse, pointerDown));
            RectangleF cancel = layout.Cancel;
            UiButton.DrawLabel(f.SpriteBatch, f.Font, GameText.Get("guild_vault.cancel"), in cancel, UiButton.Resolve(in cancel, f.Mouse, pointerDown));
            return;
        }

        for (int i = 0; i < GuildVaultLayout.DonateButtons; i++)
        {
            RectangleF button = layout.Donate(i);
            UiButton.DrawLabel(f.SpriteBatch, f.Font, labels.Donate[i], in button, State(in f, vault, i, in button, pointerDown));
        }
    }

    private static UiButtonState State(in HudWindowFrame f, GuildVaultContents vault, int index, in RectangleF button, bool pointerDown) =>
        UiButton.Resolve(in button, f.Mouse, pointerDown, GuildVaultText.DonateAmount(vault, index) > 0L);
}
