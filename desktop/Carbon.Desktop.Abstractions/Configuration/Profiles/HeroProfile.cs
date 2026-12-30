// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Contracts.Identity.Characters;

namespace Carbon.Desktop.Abstractions.Configuration.Profiles;

/// <summary>The hero's name and look, as direct world entry takes them (ADR-074).</summary>
public sealed class HeroProfile : IPlayerFileGroup
{
    /// <summary>The name used before a player chooses one.</summary>
    public const string DefaultName = "adventurer";

    private string _name = DefaultName;
    private ushort _raceId = 1;
    private byte _bodyType;
    private byte[] _options = [0, 0, 0, 0];

    /// <summary>
    /// Gets whether <paramref name="name"/> is the default one, in any casing: a hero with it has not been named.
    /// </summary>
    public static bool IsDefaultName(string name) => string.Equals(name, DefaultName, StringComparison.OrdinalIgnoreCase);

    /// <summary>Gets or sets the hero's name; a name the rules refuse is <see cref="DefaultName"/>.</summary>
    public string Name
    {
        get => _name;
        set => _name = value?.Trim() is { } name && CharacterNameRules.IsValid(name) ? name : DefaultName;
    }

    /// <summary>Gets or sets the look; the plain one when the parts in the file make none.</summary>
    public CharacterLook Look
    {
        get => CharacterLook.TryCreate(_raceId, _bodyType, _options, out CharacterLook look) ? look : new CharacterLook(1, 0, [0, 0, 0, 0]);
        set
        {
            _raceId = value.RaceId;
            _bodyType = value.BodyType;
            _options = value.ToOptionArray();
        }
    }

    /// <inheritdoc/>
    public string Prefix => "hero";

    /// <inheritdoc/>
    public bool TryRead(string name, string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        switch (name)
        {
            case "name" when CharacterNameRules.IsValid(value.Trim()):
                this.Name = value;
                return true;
            case "race_id" when SettingText.TryRead(value, out int race) && race is > 0 and <= ushort.MaxValue:
                _raceId = (ushort)race;
                return true;
            case "body_type" when SettingText.TryRead(value, out int body) && body is >= 0 and <= byte.MaxValue:
                _bodyType = (byte)body;
                return true;
            case "appearance_options" when TryReadBytes(value, out byte[] options):
                _options = options;
                return true;
            default:
                return false;
        }
    }

    /// <inheritdoc/>
    public IEnumerable<(string Name, string Value)> Entries() =>
    [
        ("name", this.Name),
        ("race_id", SettingText.Of(_raceId)),
        ("body_type", SettingText.Of(_bodyType)),
        ("appearance_options", string.Join(',', _options.Select(static option => SettingText.Of(option)))),
    ];

    private static bool TryReadBytes(string csv, out byte[] result)
    {
        string[] parts = string.IsNullOrWhiteSpace(csv) ? [] : csv.Split(',', StringSplitOptions.TrimEntries);
        result = new byte[parts.Length];
        bool read = parts.Length <= CharacterLook.MaxOptions;
        for (int i = 0; i < parts.Length; i++)
        {
            read &= byte.TryParse(parts[i], out result[i]);
        }

        return read;
    }
}
