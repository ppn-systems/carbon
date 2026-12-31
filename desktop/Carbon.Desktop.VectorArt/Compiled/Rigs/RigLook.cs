// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Desktop.VectorArt.Compiled.Rigs;

/// <summary>
/// The face and hair a person's rig wears (the <c>look</c> of its art file): drawn like a player's, in these colours.
/// </summary>
/// <param name="Palette">Skin, hair and iris colours, hairstyle and eye style.</param>
/// <param name="HairLine">Design height above which headgear hides the hair; negative infinity hides none.</param>
public readonly record struct RigLook(CharacterPalette Palette, float HairLine);
