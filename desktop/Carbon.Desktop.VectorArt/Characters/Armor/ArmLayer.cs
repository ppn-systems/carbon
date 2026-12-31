// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.VectorArt.Compiled.Rigs;

namespace Carbon.Desktop.VectorArt.Characters.Armor;

/// <summary>
/// Which bones a drawing pass takes: everything but the raised arms, or the raised arms alone. The default takes
/// everything.
/// </summary>
/// <param name="ArmsOnly">Whether the pass draws arms only.</param>
/// <param name="Front">With <paramref name="ArmsOnly"/>, the front arm is drawn; otherwise it is left out.</param>
/// <param name="Back">The same for the back arm.</param>
internal readonly record struct ArmLayer(bool ArmsOnly, bool Front, bool Back)
{
    /// <summary>Gets the pass under the head: all but the raised arms.</summary>
    public static ArmLayer Under(bool frontRaised, bool backRaised) => new(false, frontRaised, backRaised);

    /// <summary>Gets the pass over the head: the raised arms.</summary>
    public static ArmLayer Over(bool frontRaised, bool backRaised) => new(true, frontRaised, backRaised);

    public bool Draws(VectorBoneId bone) => bone == VectorBoneId.ArmFront
        ? this.ArmsOnly == this.Front
        : bone == VectorBoneId.ArmBack ? this.ArmsOnly == this.Back : !this.ArmsOnly;
}
