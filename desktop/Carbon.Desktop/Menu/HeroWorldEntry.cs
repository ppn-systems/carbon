// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Identity.Characters;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Networking.Session;
using Carbon.Progression.Races;
using Nalix.SDK.Options;

namespace Carbon.Desktop.Menu;

/// <summary>The way into the world with the saved hero, from the join screen and from a local world alike.</summary>
internal sealed class HeroWorldEntry
{
    private readonly IWorldSession _session;
    private readonly HeroStore _heroes;

    public HeroWorldEntry(IWorldSession session, HeroStore heroes)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _heroes = heroes ?? throw new ArgumentNullException(nameof(heroes));
    }

    /// <summary>
    /// Enters the world with the player's saved look (ADR-074): takes the hero the account has, with that look, or makes
    /// one first under <paramref name="heroName"/>, the name the player signed in with (ADR-075 D1). A name the rules
    /// refuse makes the default one. The outcome says when the name is taken. An account with several heroes, which only
    /// the owner of a local world has, enters nothing yet: the player chooses first (ADR-204 D2).
    /// </summary>
    public Task<WorldEntryOutcome> EnterAsync(string heroName, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(heroName);
        return AnsweredAsync(this.EnterHeroAsync(heroName, ct));
    }

    /// <summary>Gets the heroes of the account, the one played last first.</summary>
    public Task<IReadOnlyList<CharacterRosterEntry>> ListAsync(CancellationToken ct = default) => _session.ListCharactersAsync(ct);

    /// <summary>Enters the world as a hero that exists: it keeps its own look.</summary>
    public Task<WorldEntryOutcome> EnterAsAsync(Guid characterId, CancellationToken ct = default) =>
        AnsweredAsync(this.EnterExistingAsync(characterId, look: null, ct));

    /// <summary>Makes another hero with the name and look chosen for it, and enters the world as it.</summary>
    public Task<WorldEntryOutcome> CreateAndEnterAsync(string name, CharacterLook look, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(name);
        return AnsweredAsync(this.CreateHeroAsync(name, look, ct));
    }

    private static async Task<WorldEntryOutcome> AnsweredAsync(Task<WorldEntryOutcome> entry)
    {
        try
        {
            return await entry.ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            // The character list is a stream; entering and creating report their own silence.
            return new WorldEntryOutcome(false, GameText.Get("auth.no_answer"));
        }
        catch (RequestRejectedException ex)
        {
            return new WorldEntryOutcome(false, RequestRejections.EnterFailureText(ex));
        }
    }

    private async Task<WorldEntryOutcome> EnterHeroAsync(string heroName, CancellationToken ct)
    {
        HeroProfile profile = _heroes.Profile;
        RaceCatalog? races = _session.Races.Current;
        CharacterLook desiredLook = ResolveValidLook(profile.Look, races);
        IReadOnlyList<CharacterRosterEntry> roster = await _session.ListCharactersAsync(ct).ConfigureAwait(false);
        return roster.Count switch
        {
            0 => await this.CreateHeroAsync(ProfileName(heroName), desiredLook, ct).ConfigureAwait(false),
            1 => await this.EnterExistingAsync(roster[0].CharacterId, desiredLook, ct).ConfigureAwait(false),
            _ => new WorldEntryOutcome(false, string.Empty, MustChoose: true),
        };
    }

    private async Task<WorldEntryOutcome> EnterExistingAsync(Guid characterId, CharacterLook? look, CancellationToken ct)
    {
        (bool entered, string message) = await _session.EnterWorldAsync(characterId, look, ct).ConfigureAwait(false);
        return new WorldEntryOutcome(entered, message);
    }

    private async Task<WorldEntryOutcome> CreateHeroAsync(string name, CharacterLook look, CancellationToken ct)
    {
        CharacterCreationOutcome created = await _session.CreateCharacterAsync(name, look, ct).ConfigureAwait(false);
        if (!created.Succeeded)
        {
            return new WorldEntryOutcome(false, SignInWording.Of(in created), created.Status == CharacterCreationStatus.NameTaken);
        }

        IReadOnlyList<CharacterRosterEntry> updated = await _session.ListCharactersAsync(ct).ConfigureAwait(false);
        CharacterRosterEntry? hero = Named(updated, name);
        return hero is null
            ? new WorldEntryOutcome(false, GameText.Get("auth.no_character"))
            : await this.EnterExistingAsync(hero.CharacterId, look, ct).ConfigureAwait(false);
    }

    private static CharacterRosterEntry? Named(IReadOnlyList<CharacterRosterEntry> heroes, string name)
    {
        for (int i = 0; i < heroes.Count; i++)
        {
            if (string.Equals(heroes[i].Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return heroes[i];
            }
        }

        return null;
    }

    // The profile is where a name the rules refuse becomes the default one.
    private static string ProfileName(string name) => new HeroProfile { Name = name }.Name;

    // A look the server's races do not allow is brought to the nearest one they do.
    private static CharacterLook ResolveValidLook(CharacterLook look, RaceCatalog? races)
    {
        if (races is null || races.Races.Count == 0)
        {
            return look;
        }

        if (races.Check(in look) == CharacterLookStatus.Valid)
        {
            return look;
        }

        RaceDefinition race = races.FindRace(look.RaceId) ?? races.Races[0];
        BodyTypeDefinition body = race.FindBody(look.BodyType) ?? race.Bodies[0];
        byte[] clamped = new byte[race.Options.Count];
        for (int i = 0; i < race.Options.Count; i++)
        {
            int count = race.Options[i].Choices.Count;
            byte raw = look.GetOption(i);
            clamped[i] = count > 0 && raw < count ? raw : (byte)0;
        }

        return new CharacterLook(race.Id, body.Id, clamped);
    }
}
