// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Rendering.World.Farming;

/// <summary>The picture of a plant at one stage: its blocks and the hinge row above which it grows and leans.</summary>
internal sealed class CropPicture
{
    private readonly CropBlock[] _blocks;

    /// <summary>Takes a hinge row and the blocks of the picture.</summary>
    public CropPicture(int hinge, CropBlock[] blocks)
    {
        this.Hinge = hinge;
        _blocks = blocks;
    }

    /// <summary>Gets the row that parts the head of the plant from its foot.</summary>
    public int Hinge { get; }

    /// <summary>Gets the blocks.</summary>
    public ReadOnlySpan<CropBlock> Blocks => _blocks;

    /// <summary>
    /// Gets a block as it stands now. What lies above the hinge moves <paramref name="lean"/> columns, and in a taller
    /// plant one row up while what reaches the hinge from below stretches after it.
    /// </summary>
    public CropBlock Posed(in CropBlock block, int lean, bool taller)
    {
        int rise = taller ? 1 : 0;
        if ((2 * block.Row) + block.Rows < 2 * this.Hinge)
        {
            return block with { Column = block.Column + lean, Row = block.Row - rise };
        }

        return block.Row <= this.Hinge ? block with { Row = block.Row - rise, Rows = block.Rows + rise } : block;
    }
}
