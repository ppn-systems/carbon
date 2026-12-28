// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Identity.Characters;

namespace Carbon.Desktop.Scenes.Heroes;

/// <summary>A hero asked for on the new hero page, and why the world would not make it.</summary>
/// <param name="Name">The name.</param>
/// <param name="Look">The look.</param>
/// <param name="Refusal">The reason it was refused, when it was.</param>
internal sealed record NewHeroRequest(string Name, CharacterLook Look, string? Refusal = null);
