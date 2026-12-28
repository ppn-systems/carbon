// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Menu;
using Carbon.Maps.Building.Structures;

namespace Carbon.Desktop.Scenes.Heroes;

/// <summary>
/// The state of one choosing of a hero: the heroes the world lists, which one is chosen, and the request that is under
/// way. Its requests end on other threads; <see cref="Poll"/> takes them on the frame's.
/// </summary>
internal sealed class HeroChoice(MenuFlow flow, NewHeroRequest? asked, IReadOnlyList<CharacterRosterEntry>? listed = null)
{
    private Task<IReadOnlyList<CharacterRosterEntry>>? _listing;
    private Task<WorldEntryOutcome>? _entering;
    private Task? _leaving;

    /// <summary>Gets the heroes, the one played last first; empty until the world has listed them.</summary>
    public IReadOnlyList<CharacterRosterEntry> Heroes { get; private set; } = [];

    /// <summary>Gets the chosen hero's place in <see cref="Heroes"/>.</summary>
    public int Chosen { get; private set; }

    /// <summary>Gets why the last request failed, or an empty string.</summary>
    public string Error { get; private set; } = string.Empty;

    /// <summary>Gets whether the world is being entered.</summary>
    public bool IsEntering => _entering is not null;

    /// <summary>Gets whether a request is under way, so that nothing else is asked.</summary>
    public bool IsBusy => _listing is not null || _entering is not null || _leaving is not null;

    /// <summary>Gets whether another hero may be made: a world of one life keeps one (ADR-204 D1).</summary>
    public bool MayMakeAnother =>
        this.Heroes.Count < Household.MaxHeroes && flow.Target.ActiveLocalWorld?.Rules.IsOneLife != true;

    /// <summary>Starts over: asks for the heroes, or makes the one asked for.</summary>
    public void Open()
    {
        if (asked is { Refusal: null })
        {
            _entering = flow.Hero.CreateAndEnterAsync(asked.Name, asked.Look);
            return;
        }

        _listing = listed is null ? flow.Hero.ListAsync() : Task.FromResult(listed);
    }

    public void Choose(int index)
    {
        if (!this.IsBusy && index >= 0 && index < this.Heroes.Count)
        {
            this.Chosen = index;
        }
    }

    /// <summary>Enters the world as the chosen hero.</summary>
    public void Enter()
    {
        if (!this.IsBusy && this.Chosen < this.Heroes.Count)
        {
            this.Error = string.Empty;
            _entering = flow.Hero.EnterAsAsync(this.Heroes[this.Chosen].CharacterId);
        }
    }

    /// <summary>Leaves the world for the title screen.</summary>
    public void Leave()
    {
        if (!this.IsBusy)
        {
            _leaving = flow.ReturnToTitleAsync();
        }
    }

    /// <summary>Takes what has ended and says where it leads.</summary>
    public HeroChoiceEnd Poll()
    {
        if (_leaving is { IsCompleted: true })
        {
            _leaving = null;
            return HeroChoiceEnd.Left;
        }

        if (_listing is { IsCompleted: true } answer)
        {
            _listing = null;
            if (answer.IsCompletedSuccessfully)
            {
                this.Heroes = answer.Result;
                this.Chosen = 0;
            }
            else
            {
                this.Error = GameText.Get("auth.no_answer");
            }
        }

        return _entering is { IsCompleted: true } ? this.TakeEntry() : HeroChoiceEnd.None;
    }

    private HeroChoiceEnd TakeEntry()
    {
        Task<WorldEntryOutcome> entry = _entering!;
        _entering = null;
        WorldEntryOutcome outcome = entry.IsCompletedSuccessfully
            ? entry.Result
            : new WorldEntryOutcome(false, GameText.Get("auth.no_answer"));
        if (outcome.Succeeded)
        {
            return HeroChoiceEnd.Entered;
        }

        this.Error = outcome.Message;
        if (asked is { Refusal: null })
        {
            return HeroChoiceEnd.Refused;
        }

        _listing = flow.Hero.ListAsync();
        return HeroChoiceEnd.None;
    }
}
