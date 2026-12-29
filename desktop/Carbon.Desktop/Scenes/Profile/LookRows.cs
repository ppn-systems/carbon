// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Ui.Menu.Forms.Character;
using Carbon.Progression.Races;

namespace Carbon.Desktop.Scenes.Profile;

/// <summary>
/// The rows the look of a hero is chosen on: the race, the body and as many of the race's options as fit, which the
/// options scroll through. Says what each row holds and steps it; nothing of how a row is drawn.
/// </summary>
internal sealed class LookRows(RaceCatalog races, CharacterAppearance appearance)
{
    /// <summary>The most rows that show at once.</summary>
    public const int Capacity = 6;

    /// <summary>The row of the race.</summary>
    public const int Race = 0;

    /// <summary>The row of the body.</summary>
    public const int Body = 1;

    /// <summary>The first row of the race's options.</summary>
    public const int FirstOption = 2;

    /// <summary>The most options that show at once.</summary>
    public const int OptionCapacity = Capacity - FirstOption;

    /// <summary>Gets how many options are scrolled past.</summary>
    public int Scrolled { get; private set; }

    /// <summary>Gets how many rows show.</summary>
    public int Count => appearance.Race is null ? 0 : FirstOption + Math.Min(appearance.OptionCount, OptionCapacity);

    /// <summary>Gets whether <paramref name="row"/> is a choice between two sides, set next to each other.</summary>
    public bool IsToggle(int row) => row == Body && appearance.Race is { Bodies.Count: 2 };

    /// <summary>Gets how many choices <paramref name="row"/> has.</summary>
    public int Choices(int row)
    {
        if (appearance.Race is not { } race || row >= this.Count)
        {
            return 0;
        }

        return row switch
        {
            Race => races.Races.Count,
            Body => race.Bodies.Count,
            _ => race.Options[this.Option(row)].Choices.Count,
        };
    }

    /// <summary>Gets which choice <paramref name="row"/> is on.</summary>
    public int Chosen(int row)
    {
        if (appearance.Race is not { } race)
        {
            return 0;
        }

        return row switch
        {
            Race => IndexOf(races.Races, race),
            Body => IndexOf(race.Bodies, appearance.Body),
            _ => appearance.GetChoice(this.Option(row)),
        };
    }

    /// <summary>Gets the localization key of what <paramref name="row"/> chooses.</summary>
    public string LabelKey(int row) => row switch
    {
        Race => "character_creator.race",
        Body => "character_creator.body",
        _ => appearance.Race!.Options[this.Option(row)].NameKey,
    };

    /// <summary>Gets the localization key of the choice <paramref name="row"/> is on.</summary>
    public string ValueKey(int row) => row switch
    {
        Race => appearance.Race!.NameKey,
        Body => appearance.Body!.NameKey,
        _ => appearance.Race!.Options[this.Option(row)].Choices[this.Chosen(row)].NameKey,
    };

    /// <summary>Gets the choices of <paramref name="row"/> when it is an option that is told by colour.</summary>
    public IReadOnlyList<AppearanceChoiceDefinition>? Palette(int row)
    {
        if (row < FirstOption || row >= this.Count || appearance.Race is not { } race)
        {
            return null;
        }

        IReadOnlyList<AppearanceChoiceDefinition> choices = race.Options[this.Option(row)].Choices;
        return choices.Count > 0 && choices[0].Rgb.Count > 0 ? choices : null;
    }

    /// <summary>Gets the localization key of side <paramref name="side"/> of the body toggle.</summary>
    public string BodyKey(int side) => appearance.Race!.Bodies[side].NameKey;

    /// <summary>Moves <paramref name="row"/> <paramref name="step"/> choices on, going round.</summary>
    public void Step(int row, int step)
    {
        if (row == Race)
        {
            appearance.CycleRace(step);
            this.Scroll(0);
        }
        else if (row == Body)
        {
            appearance.CycleBody(step);
        }
        else
        {
            appearance.CycleOption(this.Option(row), step);
        }
    }

    /// <summary>Scrolls the options <paramref name="delta"/> rows, as far as there are options.</summary>
    public void Scroll(int delta)
    {
        int last = Math.Max(0, appearance.OptionCount - OptionCapacity);
        this.Scrolled = Math.Clamp(this.Scrolled + delta, 0, last);
    }

    private static int IndexOf<T>(IReadOnlyList<T> all, T? one)
        where T : class
    {
        for (int i = 0; i < all.Count; i++)
        {
            if (ReferenceEquals(all[i], one))
            {
                return i;
            }
        }

        return 0;
    }

    private int Option(int row) => row - FirstOption + this.Scrolled;
}
