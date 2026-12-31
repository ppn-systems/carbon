// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.VectorArt.Characters.Armor;

/// <summary>
/// The cut of a worn piece (<c>armorVisual.style</c> in an item's art). The names are distinct across the four slots, so
/// one value says both the slot and the shape.
/// </summary>
internal enum ArmourStyle : byte
{
    /// <summary>The item's art names no style; the slot draws its plain piece.</summary>
    None = 0,

    /// <summary>Head: a brimmed cap with a feather.</summary>
    Cap,

    /// <summary>Head: a cloth hood that drapes to the shoulders.</summary>
    Hood,

    /// <summary>Head: a closed helm that hides face and hair.</summary>
    Greathelm,

    /// <summary>Head: a three-pointed crown.</summary>
    Crown,

    /// <summary>Head: a thin band with one point.</summary>
    Circlet,

    /// <summary>Head: a helm with two horns.</summary>
    Horned,

    /// <summary>Head: a beetle-shell helm with cheek plates and feelers.</summary>
    Chitin,

    /// <summary>Chest: a flared cloth tunic.</summary>
    Tunic,

    /// <summary>Chest: a short laced jerkin.</summary>
    Jerkin,

    /// <summary>Chest: a broad plate cuirass.</summary>
    Cuirass,

    /// <summary>Chest: a scale coat with a toothed hem.</summary>
    Scale,

    /// <summary>Chest: a long robe.</summary>
    Robe,

    /// <summary>Legs: cloth wraps.</summary>
    Wrap,

    /// <summary>Legs: pointed shin guards.</summary>
    Greaves,

    /// <summary>Legs: broad thigh plates.</summary>
    Plate,

    /// <summary>Legs: a split skirt with a faceted hem.</summary>
    Skirt,

    /// <summary>Legs: an apron of scales.</summary>
    Apron,

    /// <summary>Feet: a low shoe.</summary>
    Shoe,

    /// <summary>Feet: a boot to the knee with a cuff.</summary>
    TallBoot,

    /// <summary>Feet: a plate shoe with a long toe.</summary>
    Sabaton,
}
