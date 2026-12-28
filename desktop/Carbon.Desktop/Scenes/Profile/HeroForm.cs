// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Identity.Characters;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Graphics.Scenes.Base;

namespace Carbon.Desktop.Scenes.Profile;

/// <summary>What one <see cref="ProfilePage"/> is filled with and where the choice made on it goes.</summary>
/// <param name="TitleKey">The localization key of the page's title.</param>
/// <param name="SaveKey">The localization key of the button that keeps the choice.</param>
/// <param name="Name">The name the field starts with.</param>
/// <param name="Look">The look the hero starts with.</param>
/// <param name="Keep">Keeps a name the rules allow and a look; <see langword="false"/> when it could not.</param>
internal sealed record HeroForm(string TitleKey, string SaveKey, string Name, CharacterLook Look, Func<string, CharacterLook, bool> Keep)
{
    /// <summary>Gets why the choice was refused the last time, said under the name until it is changed.</summary>
    public string? Refusal { get; init; }

    /// <summary>Gets the scene that follows a choice kept; <see langword="null"/> goes where Cancel goes.</summary>
    public Func<GameScene>? Next { get; init; }

    /// <summary>The form of this computer's own hero (ADR-074).</summary>
    public static HeroForm OfProfile(HeroStore heroes)
    {
        ArgumentNullException.ThrowIfNull(heroes);
        return new HeroForm("profile.header", "profile.save", heroes.Profile.Name, heroes.Profile.Look, (name, look) =>
        {
            heroes.Profile.Name = name;
            heroes.Profile.Look = look;
            return heroes.Save(heroes.Profile);
        });
    }
}
