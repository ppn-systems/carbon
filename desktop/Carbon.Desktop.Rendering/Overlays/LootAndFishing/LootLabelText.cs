// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Rendering.Overlays.LootAndFishing;

/// <summary>The words over a drop and the face they are written in: what the layout measures and the renderer draws.</summary>
internal static class LootLabelText
{
    private static readonly string[] s_more = BuildMore();

    public static BitmapFont FontOf(in RemoteEntityView r, GameFontSet fonts) => r.WeaponUpgradeLevel > 0 ? fonts.Arcane : fonts.Ui;

    /// <summary>Gets the line under a heap that says how many more it holds.</summary>
    public static string More(int count) => s_more[Math.Min(count, s_more.Length - 1)];

    /// <summary>Gets the name of a drop with its upgrade or its count, written into <paramref name="buffer"/> if it fits.</summary>
    public static ReadOnlySpan<char> Format(scoped in RemoteEntityView r, Span<char> buffer)
    {
        if (r.WeaponUpgradeLevel > 0)
        {
            int digits;
            if (buffer.Length > 2 &&
                (digits = GameText.Numbers.Quantity(r.WeaponUpgradeLevel, buffer[1..])) > 0 &&
                1 + digits + 1 + r.Name.Length <= buffer.Length)
            {
                buffer[0] = '+';
                int pos = 1 + digits;
                buffer[pos++] = ' ';
                r.Name.AsSpan().CopyTo(buffer[pos..]);
                return buffer[..(pos + r.Name.Length)];
            }

            return $"+{GameText.Numbers.Quantity(r.WeaponUpgradeLevel)} {r.Name}";
        }

        if (r.LootCount > 1)
        {
            if (r.Name.Length + 2 < buffer.Length)
            {
                r.Name.AsSpan().CopyTo(buffer);
                int pos = r.Name.Length;
                buffer[pos++] = ' ';
                buffer[pos++] = 'x';
                int digits = GameText.Numbers.Quantity(r.LootCount, buffer[pos..]);
                if (digits > 0)
                {
                    return buffer[..(pos + digits)];
                }
            }

            return $"{r.Name} x{GameText.Numbers.Quantity(r.LootCount)}";
        }

        return r.Name.AsSpan();
    }

    private static string[] BuildMore()
    {
        string[] more = new string[LootLabelStack.Capacity];
        for (int i = 0; i < more.Length; i++)
        {
            more[i] = "+" + NumberText.Ungrouped(i);
        }

        return more;
    }
}
