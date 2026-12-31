// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Text;

namespace Carbon.Desktop.Hud.Crafting.Recipes;

/// <summary>Folds text for a name search, so Vietnamese typed with and without accents matches.</summary>
internal static class SearchFold
{
    /// <summary>Returns <paramref name="text"/> in lower case without accents (<c>Kiếm Đồng</c> becomes <c>kiem dong</c>).</summary>
    /// <param name="text">Text to fold.</param>
    public static string Fold(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        string decomposed = text.Normalize(NormalizationForm.FormD);
        StringBuilder folded = new(decomposed.Length);
        foreach (char ch in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            // Đ is a letter of its own: decomposition leaves it whole.
            char lower = char.ToLowerInvariant(ch);
            _ = folded.Append(lower == 'đ' ? 'd' : lower);
        }

        return folded.ToString();
    }
}
