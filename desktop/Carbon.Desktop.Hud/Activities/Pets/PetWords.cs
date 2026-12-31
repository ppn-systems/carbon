// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common.Labels;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Activities.Pets;

/// <summary>What the pet window says, written again only when the server, the choice or the language changes.</summary>
internal sealed class PetWords
{
    private readonly CachedText _title = new();
    private (uint Serial, int Selected, int Version)? _written;

    private readonly List<(int Start, int Length)> _rows = new(6);
    private (string Text, float Width)? _wrapped;

    public string Title { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public string Standing { get; private set; } = string.Empty;

    public string Trait { get; private set; } = string.Empty;

    public string Hint { get; private set; } = string.Empty;

    public string Free { get; private set; } = string.Empty;

    /// <summary>Gets the words over the three bars: experience, food, health.</summary>
    public string[] Gauges { get; } = new string[PetWindowLayout.Gauges];

    public string[] CellLevels { get; } = new string[PetWindowLayout.Cells];

    /// <summary>Gets the rows of a paragraph no wider than <paramref name="width"/>, broken once.</summary>
    public List<(int Start, int Length)> Rows(string text, BitmapFont font, float width)
    {
        if (_wrapped != (text, width))
        {
            this.Wrap(text, font, width);
        }

        return _rows;
    }

    // Apart from Rows: the closure over the font would otherwise be made on every call, also when nothing is broken anew.
    private void Wrap(string text, BitmapFont font, float width)
    {
        _wrapped = (text, width);
        _rows.Clear();
        _ = ChatTextWrapper.Wrap(text, width, span => font.MeasureString(span, TextLayoutOptions.Default, UiMetrics.CaptionScale).Width, _rows);
    }

    public void Read(IWorldCombatView combat, PetView pets, int selected)
    {
        this.Title = _title.Format("pets.window_title", new TextArg("count", pets.Slots.Count));
        (uint, int, int) key = (pets.Serial, selected, GameText.Current.Version);
        if (_written == key)
        {
            return;
        }

        _written = key;
        int free = PetWindowLayout.Cells - pets.Slots.Count;
        this.Free = free > 0 ? GameText.Format("pets.free_slots", new TextArg("count", free)) : string.Empty;
        for (int i = 0; i < pets.Slots.Count && i < PetWindowLayout.Cells; i++)
        {
            this.CellLevels[i] = GameText.Format("pets.level_short", new TextArg("level", pets.Slots[i].Level));
        }

        if (selected >= pets.Slots.Count)
        {
            return;
        }

        PetSlotView pet = pets.Slots[selected];
        this.Name = PetText.Name(combat, pet.Species);
        this.Trait = PetText.Trait(pet.Trait);
        this.Hint = PetText.TraitHint(pet.Trait);
        string state = GameText.Get(
            pet.KnockedOutUntil is not null ? "pets.state.knocked_out"
            : selected != pets.ActiveSlot ? "pets.state.resting"
            : pets.Presence == Contracts.Entities.Pets.PetPresence.Hidden ? "pets.state.hidden"
            : "pets.state.following");
        this.Standing = GameText.Format("pets.standing", new TextArg("level", pet.Level), new TextArg("state", state));
        this.Gauges[0] = pet.ExperienceToNext == 0U
            ? GameText.Get("pets.experience_top")
            : GameText.Format("pets.experience", new TextArg("have", pet.Experience), new TextArg("need", pet.ExperienceToNext));
        this.Gauges[1] = GameText.Format(pet.IsHungry ? "pets.hungry" : "pets.fullness", new TextArg("value", pet.Fullness));
        this.Gauges[2] = GameText.Format("pets.health", new TextArg("value", pet.Health));
    }
}
