// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Progression.Skills;

namespace Carbon.Desktop.Hud.Inventory;

/// <summary>
/// The buttons of the inventory window: which a page offers and where, their words, whether they are lit and enabled. The
/// close cross is drawn by the window's frame; the others exist on the bag page only.
/// </summary>
internal sealed class InventoryButtons
{
    // The order they are drawn in.
    private static readonly InventoryButton[] s_drawn =
        [InventoryButton.Potentials, InventoryButton.Sort, InventoryButton.QuickStack, InventoryButton.Skills];

    // The order the keyboard walks them in.
    private static readonly InventoryButton[] s_focused =
        [InventoryButton.Potentials, InventoryButton.Skills, InventoryButton.Sort, InventoryButton.QuickStack, InventoryButton.Close];

    private readonly List<SkillDefinition> _skillScratch = new(8);

    public static bool Offers(in InventoryPage page, InventoryButton button) => button == InventoryButton.Close || page.ShowsBag;

    public static RectangleF Rect(in InventoryPage page, InventoryButton button)
    {
        PlayerModalLayout layout = page.Layout;
        return button switch
        {
            InventoryButton.Potentials => InventoryModalLayout.GetCharacterDetailsButtonRect(in layout),
            InventoryButton.Skills => InventoryModalLayout.GetSkillsButtonRect(in layout),
            InventoryButton.Sort => InventoryModalLayout.GetSortButtonRect(in layout),
            InventoryButton.QuickStack => InventoryModalLayout.GetQuickStackButtonRect(in layout),
            InventoryButton.Close or _ => UiWindowFrame.CloseRect(page.Window, layout.Scale),
        };
    }

    /// <summary>Gets whether <paramref name="mouse"/> is on <paramref name="button"/>, which the page offers.</summary>
    public static bool Hit(in InventoryPage page, InventoryButton button, Vector2 mouse) =>
        Offers(in page, button) && Rect(in page, button).Contains(mouse);

    /// <summary>Puts every button the page offers on the keyboard's ring.</summary>
    public static void CollectFocus(HudFocusTargets targets, in InventoryPage page)
    {
        ArgumentNullException.ThrowIfNull(targets);
        foreach (InventoryButton button in s_focused)
        {
            if (Offers(in page, button))
            {
                targets.Add(Rect(in page, button));
            }
        }
    }

    public void DrawSkin(
        SpriteBatch spriteBatch, NineSliceUiSkin skin, IWorldReadModel world, in InventoryPage page, Vector2? mouse, bool pointerDown)
    {
        foreach (InventoryButton button in s_drawn)
        {
            if (!Offers(in page, button))
            {
                continue;
            }

            RectangleF rect = Rect(in page, button);
            (_, bool lit, bool enabled) = this.Describe(world, button);
            UiButton.Draw(
                spriteBatch, skin, in rect, lit ? UiButtonKind.Primary : UiButtonKind.Secondary,
                UiButton.Resolve(in rect, mouse, pointerDown, enabled));
        }
    }

    public void DrawText(
        SpriteBatch spriteBatch, BitmapFont font, IWorldReadModel world, in InventoryPage page, Vector2? mouse, bool pointerDown)
    {
        ArgumentNullException.ThrowIfNull(font);
        foreach (InventoryButton button in s_drawn)
        {
            if (!Offers(in page, button))
            {
                continue;
            }

            RectangleF rect = Rect(in page, button);
            (string word, _, bool enabled) = this.Describe(world, button);
            UiButtonState state = UiButton.Resolve(in rect, mouse, pointerDown, enabled);
            RectangleF at = UiButton.LabelRect(in rect, state);
            NineSliceUiSkin.DrawCenteredText(
                spriteBatch,
                font,
                NineSliceUiSkin.TruncateToWidth(font, GameText.Get(word), rect.Width - 8f, UiMetrics.BodyScale),
                in at,
                UiButton.TextColor(state),
                UiPalette.TextOutline,
                UiMetrics.BodyScale);
        }
    }

    private (string Word, bool Lit, bool Enabled) Describe(IWorldReadModel world, InventoryButton button)
    {
        switch (button)
        {
            case InventoryButton.Potentials:
                return ("inventory.potentials_btn", world.LocalPlayerPotential >= 100UL, true);
            case InventoryButton.Sort:
                return ("inventory.sort", false, true);
            case InventoryButton.QuickStack:
                return ("inventory.quick_stack", false, true);
            case InventoryButton.Skills:
            case InventoryButton.Close:
            default:
                bool hasClassSkills = PlayerModalTabs.HasClassSkills(world, _skillScratch);
                bool training = hasClassSkills && world.LocalTrainingSkillId != 0;
                return (training ? "inventory.skills_btn_training" : "inventory.skills_btn", training, hasClassSkills);
        }
    }
}
