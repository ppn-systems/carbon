// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.VectorArt.Animation.Compiled;

namespace Carbon.Desktop.VectorArt.Animation.Motion;

/// <summary>
/// What a body does about what happens to it (ADR-179 D6, D8 to D10), fitted to one rig: each a delta clip, the side
/// view facing east. Every build has all of them.
/// </summary>
public sealed class BodyGestures
{
    /// <summary>Gets the peak of a blow from where it faces.</summary>
    public required CompiledVectorAnimation HurtFront { get; init; }

    /// <summary>Gets the peak of a blow from behind.</summary>
    public required CompiledVectorAnimation HurtBack { get; init; }

    /// <summary>Gets the fall of one struck down from the front; <c>root</c>'s turn tips the whole body.</summary>
    public required CompiledVectorAnimation FallenFront { get; init; }

    /// <summary>Gets the fall of one struck down from behind.</summary>
    public required CompiledVectorAnimation FallenBack { get; init; }

    /// <summary>Gets the start of one that has noticed somebody.</summary>
    public required CompiledVectorAnimation Notice { get; init; }

    /// <summary>Gets the shake of the head of one that gives up; its last key is the lowered head.</summary>
    public required CompiledVectorAnimation GiveUp { get; init; }

    /// <summary>Gets the stance of one that is weary, a loop with two dips for the two steps of a stride.</summary>
    public required CompiledVectorAnimation Weary { get; init; }

    /// <summary>Gets the two hops of a glad pet.</summary>
    public required CompiledVectorAnimation Glad { get; init; }
}
