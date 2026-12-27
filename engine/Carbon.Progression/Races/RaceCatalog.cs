// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.IO;
using Carbon.Contracts.Identity.Characters;
using Carbon.Progression.Characters;

namespace Carbon.Progression.Races;

/// <summary>
/// Playable races, their body types and appearance options (ADR-042), built by <see cref="RaceCompiler"/> from
/// <c>resources/config/races.json</c>. The server validates every character look against it; clients get the same
/// document through the config sync (ADR-014) and build the creator and pick rigs from it. A new race is a new entry
/// there plus its rig art: no code, wire or schema change.
/// </summary>
public sealed class RaceCatalog
{
    /// <summary>Config document name (<c>races.json</c>).</summary>
    public const string DocumentName = "races";

    private readonly FrozenDictionary<ushort, RaceDefinition> _byId;

    internal RaceCatalog(IReadOnlyList<RaceDefinition> races, FrozenDictionary<ushort, RaceDefinition> byId)
    {
        this.Races = races;
        _byId = byId;
    }

    /// <summary>Gets the races in creator order; the first is the creator's default.</summary>
    public IReadOnlyList<RaceDefinition> Races { get; }

    /// <summary>Loads the build-time copy of <c>resources/config/races.json</c>.</summary>
    /// <returns>The shipped catalog.</returns>
    public static RaceCatalog LoadShippedDefaults()
    {
        using Stream stream = typeof(RaceCatalog).Assembly.GetManifestResourceStream("Carbon.Progression.Config.races.json")
            ?? throw new InvalidOperationException("Embedded default config 'races.json' is missing.");
        using StreamReader reader = new(stream);
        return RaceCompiler.LoadFromJson(reader.ReadToEnd());
    }

    /// <summary>Finds a race by id.</summary>
    /// <param name="raceId">Race id.</param>
    /// <returns>The race, or <see langword="null"/> when the catalog has none with that id.</returns>
    public RaceDefinition? FindRace(ushort raceId) => _byId.GetValueOrDefault(raceId);

    /// <summary>Checks that every value of <paramref name="look"/> names something this catalog defines.</summary>
    /// <param name="look">Look to check.</param>
    /// <returns><see cref="CharacterLookStatus.Valid"/>, or the first problem found.</returns>
    public CharacterLookStatus Check(in CharacterLook look)
    {
        RaceDefinition? race = this.FindRace(look.RaceId);
        if (race is null)
        {
            return CharacterLookStatus.UnknownRace;
        }

        if (race.FindBody(look.BodyType) is null)
        {
            return CharacterLookStatus.UnknownBodyType;
        }

        if (look.OptionCount != race.Options.Count)
        {
            return CharacterLookStatus.OptionCountMismatch;
        }

        for (int i = 0; i < race.Options.Count; i++)
        {
            if (look.GetOption(i) >= race.Options[i].Choices.Count)
            {
                return CharacterLookStatus.OptionOutOfRange;
            }
        }

        return CharacterLookStatus.Valid;
    }

    /// <summary>Gets the stat changes of the look's race, or <see langword="null"/> for an unknown race.</summary>
    /// <param name="look">Character look.</param>
    /// <returns>The race's stat modifiers.</returns>
    public StatBlock? GetStatModifiers(in CharacterLook look) => this.FindRace(look.RaceId)?.StatModifiers;

    /// <summary>Gets the creator's default look: first race, its first body type, first choice of every option.</summary>
    /// <returns>The default look.</returns>
    public CharacterLook DefaultLook()
    {
        RaceDefinition race = this.Races[0];
        Span<byte> options = stackalloc byte[race.Options.Count];
        options.Clear();
        return new CharacterLook(race.Id, race.Bodies[0].Id, options);
    }
}
