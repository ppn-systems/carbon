// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Identity.Characters;
using Carbon.Desktop.Abstractions.Configuration.Profiles;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Networking.Core.Transport;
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
    /// refuse makes the default one. The outcome says when the name is taken.
    /// </summary>
    public async Task<WorldEntryOutcome> EnterAsync(string heroName, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(heroName);
        try
        {
            return await this.EnterHeroAsync(heroName, ct).ConfigureAwait(false);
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
        if (roster.Count > 0)
        {
            (bool enteredExisting, string enterExistingMsg) = await _session.EnterWorldAsync(roster[0].CharacterId, desiredLook, ct).ConfigureAwait(false);
            return new WorldEntryOutcome(enteredExisting, enterExistingMsg);
        }

        CharacterCreationOutcome created = await _session.CreateCharacterAsync(ProfileName(heroName), desiredLook, ct).ConfigureAwait(false);
        if (!created.Succeeded)
        {
            return new WorldEntryOutcome(false, SignInWording.Of(in created), created.Status == CharacterCreationStatus.NameTaken);
        }

        IReadOnlyList<CharacterRosterEntry> updated = await _session.ListCharactersAsync(ct).ConfigureAwait(false);
        if (updated.Count == 0)
        {
            return new WorldEntryOutcome(false, GameText.Get("auth.no_character"));
        }

        (bool entered, string enterMsg) = await _session.EnterWorldAsync(updated[0].CharacterId, desiredLook, ct).ConfigureAwait(false);
        return new WorldEntryOutcome(entered, enterMsg);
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
