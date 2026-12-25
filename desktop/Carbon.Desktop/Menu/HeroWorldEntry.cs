// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Identity;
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
    private readonly Func<UiSettings> _loadProfileSettings;

    public HeroWorldEntry(IWorldSession session, Func<UiSettings> loadProfileSettings)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _loadProfileSettings = loadProfileSettings ?? throw new ArgumentNullException(nameof(loadProfileSettings));
    }

    /// <summary>
    /// Enters the world with the player's saved name and look (ADR-074): takes the hero the account has, with the saved
    /// look, or makes one first. The outcome says when the name is taken (ADR-075).
    /// </summary>
    public async Task<WorldEntryOutcome> EnterAsync(CancellationToken ct = default)
    {
        try
        {
            return await this.EnterSavedHeroAsync(ct).ConfigureAwait(false);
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

    private async Task<WorldEntryOutcome> EnterSavedHeroAsync(CancellationToken ct)
    {
        UiSettings profile = _loadProfileSettings();
        RaceCatalog? races = _session.Races.Current;
        CharacterLook desiredLook = ResolveValidLook(profile.GetCharacterLook(), races);
        IReadOnlyList<CharacterRosterEntry> roster = await _session.ListCharactersAsync(ct).ConfigureAwait(false);
        if (roster.Count > 0)
        {
            (bool enteredExisting, string enterExistingMsg) = await _session.EnterWorldAsync(roster[0].CharacterId, desiredLook, ct).ConfigureAwait(false);
            return new WorldEntryOutcome(enteredExisting, enterExistingMsg);
        }

        string name = CharacterNameRules.IsValid(profile.CharacterName)
            ? profile.CharacterName
            : UiSettings.DefaultCharacterName;
        CharacterCreationOutcome created = await _session.CreateCharacterAsync(name, desiredLook, ct).ConfigureAwait(false);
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
