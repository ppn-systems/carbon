// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Progression.Skills;

namespace Carbon.Desktop.Hud.Character;

/// <summary>The Active and Passive tabs of a skill window and the character's skills behind each.</summary>
internal sealed class SkillTabs
{
    private readonly UiTabStrip _strip = new();

    public bool ShowPassives { get; private set; }

    /// <summary>Gets every skill of the character's race as of the last <see cref="Populate"/>.</summary>
    public List<SkillDefinition> All { get; } = new(16);

    /// <summary>Gets the skills of the open tab as of the last <see cref="Populate"/>.</summary>
    public List<SkillDefinition> Shown { get; } = new(ClassSkillsLayout.MaxRenderedCards + 2);

    public void Populate(IWorldCombatView world)
    {
        _ = PlayerModalTabs.HasClassSkills(world, this.All);
        this.Shown.Clear();
        for (int i = 0; i < this.All.Count; i++)
        {
            if (this.All[i].IsPassive == this.ShowPassives)
            {
                this.Shown.Add(this.All[i]);
            }
        }
    }

    /// <summary>Opens the tab under <paramref name="mouse"/>.</summary>
    public bool TrySwitch(Vector2 mouse, in PlayerModalLayout layout)
    {
        int tab = UiTabStrip.HitTest(ClassSkillsLayout.GetTabBounds(in layout), 2, mouse);
        if (tab < 0)
        {
            return false;
        }

        this.ShowPassives = tab == 1;
        return true;
    }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in PlayerModalLayout layout, float time, bool reduceMotion) =>
        _strip.Draw(spriteBatch, skin, ClassSkillsLayout.GetTabBounds(in layout), 2, this.ShowPassives ? 1 : 0, time, reduceMotion);

    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, in PlayerModalLayout layout)
    {
        for (int tab = 0; tab < 2; tab++)
        {
            UiTabStrip.DrawText(
                spriteBatch,
                font,
                GameText.Get(tab == 0 ? "hud.skills.tab_active" : "hud.skills.tab_passive"),
                ClassSkillsLayout.GetTabBounds(in layout),
                tab,
                2,
                tab == 1 == this.ShowPassives);
        }
    }
}
