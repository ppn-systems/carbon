// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;

namespace Carbon.App.Abstractions.Configuration.Profiles;

/// <summary>
/// The hero's own file, <c>heroes.ini</c>: name and look, and per character the favourites, pinned recipes and pending
/// trainings. One fact per line, as in the settings; the server never sees it.
/// </summary>
public sealed class HeroStore
{
    private readonly PlayerGroupFile _file;

    /// <summary>Initializes a new instance of the <see cref="HeroStore"/> class from <paramref name="path"/>.</summary>
    /// <param name="path">The file; <see langword="null"/> keeps the hero in memory only.</param>
    /// <param name="diagnostics">Told about every unusable line; the error console when <see langword="null"/>.</param>
    public HeroStore(string? path = null, TextWriter? diagnostics = null)
    {
        _file = new PlayerGroupFile(
            path,
            diagnostics,
            static () => [new HeroProfile(), new FavoriteMarks(), new PinMarks(), new TrainingMarks()],
            "; Carbon heroes: what this computer remembers of them.");
        _file.Load(this.Profile, this.Favorites, this.Pins, this.Trainings);
    }

    /// <summary>Gets the player's own hero file.</summary>
    public static string PlayerPath => PlayerDataFolder.Of("heroes.ini");

    /// <summary>Gets the hero file in the player's folder.</summary>
    public static string PathIn(string playerFolder) => Path.Combine(playerFolder, "heroes.ini");

    /// <summary>Gets the name and look.</summary>
    public HeroProfile Profile { get; } = new();

    /// <summary>Gets the favourite items.</summary>
    public FavoriteMarks Favorites { get; } = new();

    /// <summary>Gets the pinned recipes.</summary>
    public PinMarks Pins { get; } = new();

    /// <summary>Gets the pending trainings.</summary>
    public TrainingMarks Trainings { get; } = new();

    /// <summary>Writes the name and look.</summary>
    /// <returns>Whether they are written; a hero kept in memory only always is.</returns>
    public bool Save(HeroProfile profile) => _file.Save(profile);

    /// <summary>
    /// Writes what one of the marks above keeps of <paramref name="characterId"/>. The lines of other characters stay as
    /// they stand in the file, so another client on this computer does not lose its own.
    /// </summary>
    public void Save<T>(CharacterFacts<T> facts, Guid characterId)
        where T : notnull => _file.Save(facts, characterId.ToString("n"));
}
