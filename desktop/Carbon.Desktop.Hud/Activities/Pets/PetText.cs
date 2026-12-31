// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Pets;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Ports;

namespace Carbon.Desktop.Hud.Activities.Pets;

/// <summary>The localized words of the pet window and frame. Every key is a constant, so a lookup allocates nothing.</summary>
internal static class PetText
{
    public static string Name(IWorldCombatView combat, ushort species) =>
        combat.ResolveMonsterNameKey(species) is { } key ? GameText.Get(key) : GameText.Get("pets.title");

    public static string Trait(PetTrait trait) => trait switch
    {
        PetTrait.Fetch => GameText.Get("pets.trait.fetch"),
        PetTrait.Warn => GameText.Get("pets.trait.warn"),
        PetTrait.Glow => GameText.Get("pets.trait.glow"),
        PetTrait.Slow => GameText.Get("pets.trait.slow"),
        PetTrait.Distract => GameText.Get("pets.trait.distract"),
        PetTrait.Prospect => GameText.Get("pets.trait.prospect"),
        PetTrait.None or _ => string.Empty,
    };

    public static string TraitHint(PetTrait trait) => trait switch
    {
        PetTrait.Fetch => GameText.Get("pets.trait.fetch.hint"),
        PetTrait.Warn => GameText.Get("pets.trait.warn.hint"),
        PetTrait.Glow => GameText.Get("pets.trait.glow.hint"),
        PetTrait.Slow => GameText.Get("pets.trait.slow.hint"),
        PetTrait.Distract => GameText.Get("pets.trait.distract.hint"),
        PetTrait.Prospect => GameText.Get("pets.trait.prospect.hint"),
        PetTrait.None or _ => string.Empty,
    };

    /// <summary>Gets the notice of a result, or <see langword="null"/> when it needs none.</summary>
    public static string? Result(PetResult result) => result switch
    {
        PetResult.Tamed => GameText.Get("pets.result.tamed"),
        PetResult.Missed => GameText.Get("pets.result.missed"),
        PetResult.NoTarget => GameText.Get("pets.result.no_target"),
        PetResult.NotYours => GameText.Get("pets.result.not_yours"),
        PetResult.TooHealthy => GameText.Get("pets.result.too_healthy"),
        PetResult.StableFull => GameText.Get("pets.result.full"),
        PetResult.NotHere => GameText.Get("pets.result.not_here"),
        PetResult.Fed => GameText.Get("pets.result.fed"),
        PetResult.NotFood => GameText.Get("pets.result.not_food"),
        PetResult.KnockedOut => GameText.Get("pets.result.knocked_out"),
        PetResult.Recovered => GameText.Get("pets.result.recovered"),
        PetResult.LevelUp => GameText.Get("pets.result.level_up"),
        PetResult.Released => GameText.Get("pets.result.released"),
        PetResult.Refused => GameText.Get("pets.result.refused"),
        PetResult.None or _ => null,
    };

    public static bool IsGood(PetResult result) =>
        result is PetResult.Tamed or PetResult.Fed or PetResult.Recovered or PetResult.LevelUp or PetResult.Released;
}
