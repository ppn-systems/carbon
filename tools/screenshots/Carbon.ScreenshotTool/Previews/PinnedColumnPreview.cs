// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Profiles;
using Carbon.Items.Crafting;

namespace Carbon.ScreenshotTool.Previews;

/// <summary><c>pinned-column</c>: the recipes with most ingredients pinned, the tallest column the HUD can show.</summary>
/// <param name="seed">What the preview is made from.</param>
internal sealed class PinnedColumnPreview(PreviewSeed seed) : UiPreview
{
    public override Vector2? Apply(in PreviewFrame frame)
    {
        ReadOnlySpan<CraftingRecipe> recipes = seed.Session.Items.Rules.Recipes.All;
        CharacterMarks marks = seed.Hud.State.Marks;
        // Asked every frame: the HUD loads the character's own pins after the first one.
        if (recipes.Length == 0 || marks.Pins.Count >= CharacterMarks.MaxPins)
        {
            return null;
        }

        CraftingRecipe[] tallest = recipes.ToArray();
        Array.Sort(tallest, static (a, b) => b.Ingredients.Count.CompareTo(a.Ingredients.Count));
        for (int i = 0; i < tallest.Length && marks.Pins.Count < CharacterMarks.MaxPins; i++)
        {
            if (!marks.IsPinned(tallest[i].Id))
            {
                _ = marks.TryTogglePin(tallest[i].Id);
            }
        }

        return null;
    }
}
