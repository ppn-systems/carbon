// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Rendering.World.Farming;

/// <summary>The picture of a plant at one stage: its blocks and the hinge row above which it grows and leans.</summary>
internal sealed class CropPicture
{
    private readonly CropBlock[] _blocks;

    /// <summary>Takes a hinge row and the blocks of the picture in the order they are painted.</summary>
    public CropPicture(int hinge, CropBlock[] blocks)
    {
        this.Hinge = hinge;
        _blocks = blocks;
    }

    /// <summary>Gets the row that parts the head of the plant from its foot.</summary>
    public int Hinge { get; }

    /// <summary>Gets the blocks.</summary>
    public ReadOnlySpan<CropBlock> Blocks => _blocks;

    /// <summary>Gets a block as it stands now: what lies above the hinge moves <paramref name="lean"/> columns.</summary>
    public CropBlock Posed(in CropBlock block, int lean) =>
        (2 * block.Row) + block.Rows < 2 * this.Hinge ? block with { Column = block.Column + lean } : block;
}
