// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;

namespace Carbon.Progression.Races;

/// <summary>What a reload of <c>races.json</c> must keep: races are append-only, like wire fields.</summary>
public static class RaceCompatibility
{
    /// <summary>
    /// Rejects a reload that would orphan stored looks. Every race and body type of <paramref name="running"/> must still
    /// exist, every option must keep its code and position, and no option may lose choices. New races, bodies, trailing
    /// options and trailing choices are fine.
    /// </summary>
    /// <param name="next">The catalog of the reload.</param>
    /// <param name="running">The catalog the server runs now.</param>
    /// <exception cref="InvalidDataException">Thrown when something stored characters may use was removed or moved.</exception>
    public static void Require(RaceCatalog next, RaceCatalog running)
    {
        ArgumentNullException.ThrowIfNull(next);
        ArgumentNullException.ThrowIfNull(running);
        foreach (RaceDefinition old in running.Races)
        {
            RaceDefinition race = next.FindRace(old.Id)
                ?? throw new InvalidDataException($"races.json removes race {old.Id} ('{old.Code}'), which characters may use.");
            foreach (BodyTypeDefinition body in old.Bodies)
            {
                if (race.FindBody(body.Id) is null)
                {
                    throw new InvalidDataException($"races.json removes body type {body.Id} ('{body.Code}') of race '{old.Code}'.");
                }
            }

            if (race.Options.Count < old.Options.Count)
            {
                throw new InvalidDataException($"races.json removes appearance options from race '{old.Code}'.");
            }

            for (int i = 0; i < old.Options.Count; i++)
            {
                if (!string.Equals(race.Options[i].Code, old.Options[i].Code, StringComparison.Ordinal) ||
                    race.Options[i].Choices.Count < old.Options[i].Choices.Count)
                {
                    throw new InvalidDataException($"races.json moves or shrinks option '{old.Options[i].Code}' of race '{old.Code}'.");
                }
            }
        }
    }
}
