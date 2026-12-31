// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Social.Mail;

/// <summary>A message broken at its spaces into the lines of a box, for the opened letter and for the one being written.</summary>
internal static class MessageLines
{
    public static List<string> Of(string text, BitmapFont font, float width, int most)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(font);
        List<string> lines = new(most);
        int start = 0;
        while (start < text.Length && lines.Count < most)
        {
            int end = start + 1;
            int space = -1;
            while (end < text.Length && font.MeasureString(text.AsSpan(start, end - start + 1), TextLayoutOptions.Default, UiMetrics.BodyScale).Width <= width)
            {
                if (text[end] == ' ')
                {
                    space = end;
                }

                end++;
            }

            int cut = end >= text.Length || space <= start ? end : space;
            lines.Add(text[start..cut].Trim());
            start = cut;
        }

        return lines;
    }
}
