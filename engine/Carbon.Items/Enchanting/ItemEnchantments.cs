// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Items.Enchanting;

/// <summary>
/// The enchantment lines of one item (ADR-052), packed so <see cref="Containers.ItemSlot"/> stays unmanaged: up to
/// <see cref="MaxLines"/> lines of (enchant id, rank) in <see cref="PackedLines"/> (line <c>i</c> holds its id in byte
/// <c>2i</c> and its rank in byte <c>2i + 1</c>; lines are kept contiguous from line 0, an id of <c>0</c> ends them) and
/// the number of enchants ever applied to the item in <see cref="AppliedCount"/>, which drives the rising gold cost.
/// </summary>
/// <param name="PackedLines">Packed (id, rank) pairs.</param>
/// <param name="AppliedCount">Enchants ever applied to this item (saturates at <see cref="byte.MaxValue"/>).</param>
public readonly record struct ItemEnchantments(ulong PackedLines, byte AppliedCount)
{
    /// <summary>The most lines an item can ever hold (the wire and save format limit; <c>enchantments.json</c> caps lower).</summary>
    public const int MaxLines = 4;

    /// <summary>Gets an item without enchantments.</summary>
    public static ItemEnchantments None => default;

    /// <summary>Gets a value indicating whether the item carries no lines and was never enchanted.</summary>
    public bool IsEmpty => this.PackedLines == 0UL && this.AppliedCount == 0;

    /// <summary>Gets the number of lines.</summary>
    public int Count
    {
        get
        {
            int count = 0;
            while (count < MaxLines && this.IdAt(count) != 0)
            {
                count++;
            }

            return count;
        }
    }

    /// <summary>Gets line <paramref name="index"/> (<c>default</c> past the last line).</summary>
    /// <param name="index">Line index <c>0..3</c>.</param>
    public EnchantLine this[int index] =>
        (uint)index < MaxLines ? new EnchantLine(this.IdAt(index), (byte)(this.PackedLines >> ((index * 16) + 8))) : default;

    /// <summary>Gets whether a line with <paramref name="enchantId"/> is present.</summary>
    /// <param name="enchantId">Enchant id.</param>
    /// <returns><see langword="true"/> when present.</returns>
    public bool Contains(byte enchantId)
    {
        if (enchantId == 0)
        {
            return false;
        }

        for (int i = 0; i < MaxLines; i++)
        {
            byte id = this.IdAt(i);
            if (id == 0)
            {
                return false;
            }

            if (id == enchantId)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns these lines with <paramref name="line"/> appended and the applied count raised by one.</summary>
    /// <param name="line">Line to append (id and rank must be non-zero).</param>
    /// <param name="result">The new lines.</param>
    /// <returns><see langword="false"/> when the item already holds <see cref="MaxLines"/> lines or the line is invalid.</returns>
    public bool TryAppend(EnchantLine line, out ItemEnchantments result)
    {
        int count = this.Count;
        if (count >= MaxLines || line.EnchantId == 0 || line.Rank == 0)
        {
            result = this;
            return false;
        }

        ulong packed = this.PackedLines | ((ulong)line.EnchantId << (count * 16)) | ((ulong)line.Rank << ((count * 16) + 8));
        byte applied = this.AppliedCount == byte.MaxValue ? byte.MaxValue : (byte)(this.AppliedCount + 1);
        result = new ItemEnchantments(packed, applied);
        return true;
    }

    /// <summary>Returns these lines without line <paramref name="index"/> (later lines move up); the applied count stays.</summary>
    /// <param name="index">Line index.</param>
    /// <returns>The new lines (unchanged when <paramref name="index"/> is not a line).</returns>
    public ItemEnchantments RemoveAt(int index)
    {
        int count = this.Count;
        if ((uint)index >= (uint)count)
        {
            return this;
        }

        ulong packed = 0UL;
        int write = 0;
        for (int i = 0; i < count; i++)
        {
            if (i == index)
            {
                continue;
            }

            EnchantLine line = this[i];
            packed |= ((ulong)line.EnchantId << (write * 16)) | ((ulong)line.Rank << ((write * 16) + 8));
            write++;
        }

        return new ItemEnchantments(packed, this.AppliedCount);
    }

    /// <summary>Returns these lines with line <paramref name="index"/> at <paramref name="rank"/>.</summary>
    /// <param name="index">Line index.</param>
    /// <param name="rank">New rank (<c>1..5</c>).</param>
    /// <returns>The new lines (unchanged when <paramref name="index"/> is not a line or the rank is 0).</returns>
    public ItemEnchantments WithRank(int index, byte rank)
    {
        if ((uint)index >= (uint)this.Count || rank == 0)
        {
            return this;
        }

        int shift = (index * 16) + 8;
        ulong packed = (this.PackedLines & ~(0xFFUL << shift)) | ((ulong)rank << shift);
        return new ItemEnchantments(packed, this.AppliedCount);
    }

    private byte IdAt(int index) => (byte)(this.PackedLines >> (index * 16));
}
