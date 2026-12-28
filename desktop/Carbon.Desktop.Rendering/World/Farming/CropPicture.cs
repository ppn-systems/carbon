// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Rendering.World.Farming;

/// <summary>The picture of a plant at one stage: its blocks and the hinge row above which it grows and leans.</summary>
internal sealed class CropPicture
{
    private readonly CropBlock[] _blocks;

    /// <summary>Takes a hinge row, the blocks of the picture in the order they are painted and how far it grows.</summary>
    public CropPicture(int hinge, CropBlock[] blocks, int rise = 1)
    {
        this.Hinge = hinge;
        this.Rise = rise;
        _blocks = blocks;
    }

    /// <summary>Gets the row that parts the head of the plant from its foot.</summary>
    public int Hinge { get; }

    /// <summary>Gets how many cells the head of a taller plant stands higher.</summary>
    public int Rise { get; }

    /// <summary>Gets the blocks.</summary>
    public ReadOnlySpan<CropBlock> Blocks => _blocks;

    /// <summary>
    /// Gets a block as it stands now. What lies above the hinge moves <paramref name="lean"/> columns, and in a taller
    /// plant <see cref="Rise"/> rows up while what reaches the hinge from below stretches after it.
    /// </summary>
    public CropBlock Posed(in CropBlock block, int lean, bool taller)
    {
        int rise = taller ? this.Rise : 0;
        if ((2 * block.Row) + block.Rows < 2 * this.Hinge)
        {
            return block with { Column = block.Column + lean, Row = block.Row - rise };
        }

        return block.Row <= this.Hinge ? block with { Row = block.Row - rise, Rows = block.Rows + rise } : block;
    }
}
