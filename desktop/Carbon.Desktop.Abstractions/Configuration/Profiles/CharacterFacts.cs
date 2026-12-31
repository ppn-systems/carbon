// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace Carbon.Desktop.Abstractions.Configuration.Profiles;

/// <summary>One fact a character keeps on this client, a line per character: <c>prefix.id = value</c>.</summary>
/// <param name="prefix">The group's part of the keys.</param>
public abstract class CharacterFacts<T>(string prefix) : IPlayerFileGroup
    where T : notnull
{
    private readonly Dictionary<Guid, T> _byCharacter = [];

    /// <inheritdoc/>
    public string Prefix => prefix;

    /// <summary>Gets what is kept of <paramref name="characterId"/>.</summary>
    public bool TryGet(Guid characterId, out T value) => _byCharacter.TryGetValue(characterId, out value!);

    /// <summary>Keeps <paramref name="value"/> for <paramref name="characterId"/>.</summary>
    public void Set(Guid characterId, T value) => _byCharacter[characterId] = value;

    /// <summary>Forgets what was kept of <paramref name="characterId"/>.</summary>
    public void Remove(Guid characterId) => _byCharacter.Remove(characterId);

    /// <inheritdoc/>
    public bool TryRead(string name, string value)
    {
        if (!Guid.TryParseExact(name, "n", out Guid characterId) || !this.TryParse(value, out T? read))
        {
            return false;
        }

        _byCharacter[characterId] = read;
        return true;
    }

    /// <inheritdoc/>
    public IEnumerable<(string Name, string Value)> Entries()
    {
        foreach (KeyValuePair<Guid, T> entry in _byCharacter)
        {
            if (this.Format(entry.Value) is { Length: > 0 } text)
            {
                yield return (entry.Key.ToString("n"), text);
            }
        }
    }

    private protected abstract bool TryParse(string value, [MaybeNullWhen(false)] out T result);

    private protected abstract string Format(T value);
}
