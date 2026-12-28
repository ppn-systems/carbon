// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Identity.Characters;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Progression.Races;

namespace Carbon.ScreenshotTool;

/// <summary>The heroes a capture of the choosing page shows, the one played last first (ADR-204 D2).</summary>
internal static class CaptureHeroSamples
{
    private static readonly (string Name, ulong Power, byte Body, byte Option)[] s_heroes =
    [
        ("kestrel", 4820, 0, 0),
        ("mira", 260, 1, 1),
        ("bartholomewvale", 58_400, 0, 2),
        ("thorne", 12, 1, 3),
        ("nguyetha", 1_250_000, 1, 2),
    ];

    /// <summary>Returns the first <paramref name="count"/> sample heroes, each with a look of their own.</summary>
    public static IReadOnlyList<CharacterRosterEntry> Heroes(int count)
    {
        RaceCatalog races = RaceCatalog.LoadShippedDefaults();
        RaceDefinition race = races.Races[0];
        CharacterLook starter = races.DefaultLook();
        Span<byte> options = stackalloc byte[starter.OptionCount];
        List<CharacterRosterEntry> heroes = new(count);
        for (int i = 0; i < count; i++)
        {
            (string name, ulong power, byte body, byte option) = s_heroes[i];
            for (int slot = 0; slot < options.Length; slot++)
            {
                options[slot] = (byte)((option + (slot * (i / race.Bodies.Count))) % race.Options[slot].Choices.Count);
            }

            CharacterLook look = new(starter.RaceId, race.Bodies[body % race.Bodies.Count].Id, options);
            heroes.Add(new CharacterRosterEntry(new Guid(i + 1, 0, 0, new byte[8]), name, power, 1, 0f, 0f, look));
        }

        return heroes;
    }
}
