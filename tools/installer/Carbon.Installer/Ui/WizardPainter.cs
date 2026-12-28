// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Runtime.Versioning;

namespace Carbon.Installer.Ui;

/// <summary>Stateless High-DPI GDI drawing primitives for custom-rendered Fluent Win32 wizard surfaces.</summary>
[SupportedOSPlatform("windows")]
internal static class WizardPainter
{
    internal static NativeMethods.RECT Rect(int left, int top, int right, int bottom) =>
        new() { left = left, top = top, right = right, bottom = bottom };

    internal static bool Contains(NativeMethods.RECT rect, int x, int y) =>
        x >= rect.left && x < rect.right && y >= rect.top && y < rect.bottom;

    internal static void DrawRoundedBox(
        nint hdc,
        NativeMethods.RECT rect,
        int radius,
        uint fillColorRef,
        uint borderColorRef,
        int borderWidth = 1)
    {
        nint pen = NativeMethods.CreatePen(0, borderWidth, borderColorRef);
        nint brush = NativeMethods.CreateSolidBrush(fillColorRef);
        nint oldPen = NativeMethods.SelectObject(hdc, pen);
        nint oldBrush = NativeMethods.SelectObject(hdc, brush);
        _ = NativeMethods.RoundRect(hdc, rect.left, rect.top, rect.right, rect.bottom, radius, radius);
        _ = NativeMethods.SelectObject(hdc, oldPen);
        _ = NativeMethods.SelectObject(hdc, oldBrush);
        _ = NativeMethods.DeleteObject(pen);
        _ = NativeMethods.DeleteObject(brush);
    }

    internal static void DrawHeader(
        nint hdc,
        int width,
        int headerBottom,
        uint dpi,
        nint brandIcon,
        nint titleFont,
        nint subtitleFont,
        string title,
        string subtitle,
        SystemTheme theme)
    {
        int pad = NativeMethods.ScaleDpi(28, dpi);
        int iconSize = NativeMethods.ScaleDpi(36, dpi);
        int textLeft = brandIcon != 0 ? pad + iconSize + NativeMethods.ScaleDpi(14, dpi) : pad;
        if (brandIcon != 0)
        {
            _ = NativeMethods.DrawIconEx(hdc, pad, NativeMethods.ScaleDpi(20, dpi), brandIcon, iconSize, iconSize, 0, 0, 3);
        }

        _ = NativeMethods.SetBkMode(hdc, NativeMethods.TransparentBkMode);
        nint oldFont = NativeMethods.SelectObject(hdc, titleFont);
        _ = NativeMethods.SetTextColor(hdc, theme.Ink);
        NativeMethods.RECT titleRect = Rect(textLeft, NativeMethods.ScaleDpi(17, dpi), width - pad, NativeMethods.ScaleDpi(43, dpi));
        unsafe
        {
            _ = NativeMethods.DrawTextW(hdc, title, -1, (nint)(&titleRect), NativeMethods.DtLeft | NativeMethods.DtSingleLine | NativeMethods.DtNoPrefix | NativeMethods.DtEndEllipsis);
        }

        _ = NativeMethods.SelectObject(hdc, subtitleFont);
        _ = NativeMethods.SetTextColor(hdc, theme.MutedInk);
        NativeMethods.RECT subRect = Rect(textLeft, NativeMethods.ScaleDpi(43, dpi), width - pad, NativeMethods.ScaleDpi(64, dpi));
        unsafe
        {
            _ = NativeMethods.DrawTextW(hdc, subtitle, -1, (nint)(&subRect), NativeMethods.DtLeft | NativeMethods.DtSingleLine | NativeMethods.DtNoPrefix | NativeMethods.DtEndEllipsis);
        }

        _ = NativeMethods.SelectObject(hdc, oldFont);

        nint divBrush = NativeMethods.CreateSolidBrush(theme.Divider);
        NativeMethods.RECT divRect = Rect(0, headerBottom, width, headerBottom + 1);
        unsafe
        {
            _ = NativeMethods.FillRect(hdc, (nint)(&divRect), divBrush);
        }

        _ = NativeMethods.DeleteObject(divBrush);
    }

    internal static void DrawStepPills(
        nint hdc,
        int width,
        int top,
        uint dpi,
        nint font,
        string[] labels,
        int activeIndex,
        SystemTheme theme)
    {
        if (labels.Length == 0)
        {
            return;
        }

        int pad = NativeMethods.ScaleDpi(28, dpi);
        int gap = NativeMethods.ScaleDpi(8, dpi);
        int pillH = NativeMethods.ScaleDpi(28, dpi);
        int radius = NativeMethods.ScaleDpi(14, dpi);
        int available = width - (pad * 2) - (gap * (labels.Length - 1));
        int pillW = Math.Max(1, available / labels.Length);

        nint oldFont = NativeMethods.SelectObject(hdc, font);
        _ = NativeMethods.SetBkMode(hdc, NativeMethods.TransparentBkMode);

        for (int i = 0; i < labels.Length; i++)
        {
            int left = pad + (i * (pillW + gap));
            int right = i == labels.Length - 1 ? width - pad : left + pillW;
            NativeMethods.RECT pillRect = Rect(left, top, right, top + pillH);

            bool isDone = i < activeIndex;
            bool isActive = i == activeIndex;
            uint fill = isActive
                ? theme.Accent
                : (isDone ? theme.CardSelected : theme.Card);
            uint border = isActive
                ? theme.Accent
                : (isDone ? theme.Accent : theme.CardBorder);
            uint textColor = isActive
                ? theme.AccentInk
                : (isDone ? theme.Ink : theme.MutedInk);

            DrawRoundedBox(hdc, pillRect, radius, fill, border);
            string display = isDone ? $"✓ {labels[i]}" : labels[i];
            _ = NativeMethods.SetTextColor(hdc, textColor);
            unsafe
            {
                _ = NativeMethods.DrawTextW(
                    hdc,
                    display,
                    -1,
                    (nint)(&pillRect),
                    NativeMethods.DtCenter | NativeMethods.DtVCenter | NativeMethods.DtSingleLine | NativeMethods.DtEndEllipsis);
            }
        }

        _ = NativeMethods.SelectObject(hdc, oldFont);
    }

    internal static void DrawFooter(
        nint hdc,
        int width,
        int height,
        int footerTop,
        SystemTheme theme)
    {
        nint footerBrush = NativeMethods.CreateSolidBrush(theme.Footer);
        NativeMethods.RECT footerRect = Rect(0, footerTop, width, height);
        unsafe
        {
            _ = NativeMethods.FillRect(hdc, (nint)(&footerRect), footerBrush);
        }

        _ = NativeMethods.DeleteObject(footerBrush);

        nint divBrush = NativeMethods.CreateSolidBrush(theme.Divider);
        NativeMethods.RECT botDiv = Rect(0, footerTop, width, footerTop + 1);
        unsafe
        {
            _ = NativeMethods.FillRect(hdc, (nint)(&botDiv), divBrush);
        }

        _ = NativeMethods.DeleteObject(divBrush);
    }

    internal static void DrawButton(
        nint hdc,
        NativeMethods.RECT rect,
        uint dpi,
        nint font,
        string text,
        bool isPrimary,
        bool isDanger,
        bool isEnabled,
        bool isHovered,
        bool isPressed,
        bool isFocused,
        SystemTheme theme)
    {
        int radius = NativeMethods.ScaleDpi(8, dpi);
        uint fill;
        uint border;
        uint textColor;

        if (!isEnabled)
        {
            fill = theme.Track;
            border = theme.CardBorder;
            textColor = theme.SubtleInk;
        }
        else if (isDanger)
        {
            fill = isPressed
                ? ColorRef.Blend(theme.Danger, 0x00000000u, 0.20)
                : (isHovered ? ColorRef.Blend(theme.Danger, 0x00FFFFFFu, 0.12) : theme.Danger);
            border = isFocused ? theme.Ink : fill;
            textColor = 0x00FFFFFFu;
        }
        else if (isPrimary)
        {
            fill = isPressed
                ? ColorRef.Blend(theme.Accent, 0x00000000u, 0.18)
                : (isHovered ? ColorRef.Blend(theme.Accent, 0x00FFFFFFu, 0.12) : theme.Accent);
            border = isFocused ? theme.Ink : fill;
            textColor = theme.AccentInk;
        }
        else
        {
            fill = isPressed
                ? theme.Track
                : (isHovered ? theme.CardHover : theme.Card);
            border = isFocused ? theme.Accent : theme.CardBorder;
            textColor = theme.Ink;
        }

        DrawRoundedBox(hdc, rect, radius, fill, border, isFocused ? 2 : 1);

        nint oldFont = NativeMethods.SelectObject(hdc, font);
        _ = NativeMethods.SetBkMode(hdc, NativeMethods.TransparentBkMode);
        _ = NativeMethods.SetTextColor(hdc, textColor);
        NativeMethods.RECT textRect = rect;
        unsafe
        {
            _ = NativeMethods.DrawTextW(
                hdc,
                text,
                -1,
                (nint)(&textRect),
                NativeMethods.DtCenter | NativeMethods.DtVCenter | NativeMethods.DtSingleLine | NativeMethods.DtEndEllipsis);
        }

        _ = NativeMethods.SelectObject(hdc, oldFont);
    }

    internal static void DrawRadioCard(
        nint hdc,
        NativeMethods.RECT rect,
        uint dpi,
        nint titleFont,
        nint subFont,
        string title,
        string subtitle,
        bool isSelected,
        bool isHovered,
        bool isFocused,
        SystemTheme theme)
    {
        int radius = NativeMethods.ScaleDpi(10, dpi);
        uint fill = isSelected ? theme.CardSelected : (isHovered ? theme.CardHover : theme.Card);
        uint border = isSelected || isFocused ? theme.Accent : theme.CardBorder;
        DrawRoundedBox(hdc, rect, radius, fill, border, isSelected ? 2 : 1);

        int pad = NativeMethods.ScaleDpi(18, dpi);
        int circleSize = NativeMethods.ScaleDpi(18, dpi);
        int cx = rect.left + pad;
        int cy = rect.top + ((rect.bottom - rect.top - circleSize) / 2);

        uint ringColor = isSelected ? theme.Accent : theme.MutedInk;
        nint ringPen = NativeMethods.CreatePen(0, isSelected ? 2 : 1, ringColor);
        nint innerBrush = NativeMethods.CreateSolidBrush(fill);
        nint oldPen = NativeMethods.SelectObject(hdc, ringPen);
        nint oldBrush = NativeMethods.SelectObject(hdc, innerBrush);
        _ = NativeMethods.Ellipse(hdc, cx, cy, cx + circleSize, cy + circleSize);
        _ = NativeMethods.SelectObject(hdc, oldPen);
        _ = NativeMethods.SelectObject(hdc, oldBrush);
        _ = NativeMethods.DeleteObject(ringPen);
        _ = NativeMethods.DeleteObject(innerBrush);

        if (isSelected)
        {
            int inset = NativeMethods.ScaleDpi(5, dpi);
            nint dotPen = NativeMethods.CreatePen(0, 1, theme.Accent);
            nint dotBrush = NativeMethods.CreateSolidBrush(theme.Accent);
            oldPen = NativeMethods.SelectObject(hdc, dotPen);
            oldBrush = NativeMethods.SelectObject(hdc, dotBrush);
            _ = NativeMethods.Ellipse(hdc, cx + inset, cy + inset, cx + circleSize - inset, cy + circleSize - inset);
            _ = NativeMethods.SelectObject(hdc, oldPen);
            _ = NativeMethods.SelectObject(hdc, oldBrush);
            _ = NativeMethods.DeleteObject(dotPen);
            _ = NativeMethods.DeleteObject(dotBrush);
        }

        int textLeft = cx + circleSize + NativeMethods.ScaleDpi(14, dpi);
        int textRight = rect.right - NativeMethods.ScaleDpi(16, dpi);
        _ = NativeMethods.SetBkMode(hdc, NativeMethods.TransparentBkMode);

        nint oldFont = NativeMethods.SelectObject(hdc, titleFont);
        _ = NativeMethods.SetTextColor(hdc, theme.Ink);
        NativeMethods.RECT titleRect = Rect(textLeft, rect.top + NativeMethods.ScaleDpi(12, dpi), textRight, rect.top + NativeMethods.ScaleDpi(34, dpi));
        unsafe
        {
            _ = NativeMethods.DrawTextW(hdc, title, -1, (nint)(&titleRect), NativeMethods.DtLeft | NativeMethods.DtSingleLine | NativeMethods.DtEndEllipsis);
        }

        _ = NativeMethods.SelectObject(hdc, subFont);
        _ = NativeMethods.SetTextColor(hdc, theme.MutedInk);
        NativeMethods.RECT subRect = Rect(textLeft, rect.top + NativeMethods.ScaleDpi(35, dpi), textRight, rect.bottom - NativeMethods.ScaleDpi(10, dpi));
        unsafe
        {
            _ = NativeMethods.DrawTextW(hdc, subtitle, -1, (nint)(&subRect), NativeMethods.DtLeft | NativeMethods.DtSingleLine | NativeMethods.DtEndEllipsis);
        }

        _ = NativeMethods.SelectObject(hdc, oldFont);
    }

    internal static void DrawCheckboxRow(
        nint hdc,
        NativeMethods.RECT rect,
        uint dpi,
        nint font,
        string text,
        bool isChecked,
        bool isHovered,
        bool isDanger,
        bool isFocused,
        SystemTheme theme)
    {
        int radius = NativeMethods.ScaleDpi(8, dpi);
        uint rowFill = isDanger
            ? (isChecked ? theme.DangerSurface : (isHovered ? theme.CardHover : theme.Card))
            : (isHovered ? theme.CardHover : theme.Card);
        uint rowBorder = isFocused
            ? theme.Accent
            : (isDanger && isChecked ? theme.DangerBorder : theme.CardBorder);
        DrawRoundedBox(hdc, rect, radius, rowFill, rowBorder, isFocused ? 2 : 1);

        int boxSize = NativeMethods.ScaleDpi(18, dpi);
        int boxX = rect.left + NativeMethods.ScaleDpi(14, dpi);
        int boxY = rect.top + ((rect.bottom - rect.top - boxSize) / 2);
        NativeMethods.RECT boxRect = Rect(boxX, boxY, boxX + boxSize, boxY + boxSize);

        uint checkFill = isChecked ? (isDanger ? theme.Danger : theme.Accent) : rowFill;
        uint checkBorder = isChecked ? checkFill : theme.MutedInk;
        DrawRoundedBox(hdc, boxRect, NativeMethods.ScaleDpi(5, dpi), checkFill, checkBorder);

        if (isChecked)
        {
            uint glyphColor = isDanger ? 0x00FFFFFFu : theme.AccentInk;
            nint checkPen = NativeMethods.CreatePen(0, Math.Max(2, NativeMethods.ScaleDpi(2, dpi)), glyphColor);
            nint oldPen = NativeMethods.SelectObject(hdc, checkPen);
            _ = NativeMethods.MoveToEx(hdc, boxX + NativeMethods.ScaleDpi(4, dpi), boxY + NativeMethods.ScaleDpi(9, dpi), 0);
            _ = NativeMethods.LineTo(hdc, boxX + NativeMethods.ScaleDpi(8, dpi), boxY + NativeMethods.ScaleDpi(13, dpi));
            _ = NativeMethods.LineTo(hdc, boxX + NativeMethods.ScaleDpi(14, dpi), boxY + NativeMethods.ScaleDpi(5, dpi));
            _ = NativeMethods.SelectObject(hdc, oldPen);
            _ = NativeMethods.DeleteObject(checkPen);
        }

        nint oldFont = NativeMethods.SelectObject(hdc, font);
        _ = NativeMethods.SetBkMode(hdc, NativeMethods.TransparentBkMode);
        _ = NativeMethods.SetTextColor(hdc, isDanger && isChecked ? theme.Danger : theme.Ink);
        NativeMethods.RECT labelRect = Rect(boxX + boxSize + NativeMethods.ScaleDpi(12, dpi), rect.top, rect.right - NativeMethods.ScaleDpi(12, dpi), rect.bottom);
        unsafe
        {
            _ = NativeMethods.DrawTextW(
                hdc,
                text,
                -1,
                (nint)(&labelRect),
                NativeMethods.DtLeft | NativeMethods.DtVCenter | NativeMethods.DtSingleLine | NativeMethods.DtNoPrefix | NativeMethods.DtEndEllipsis);
        }

        _ = NativeMethods.SelectObject(hdc, oldFont);
    }

    internal static void DrawProgressBar(
        nint hdc,
        int left,
        int top,
        int right,
        int bottom,
        double fraction,
        SystemTheme theme)
    {
        int height = Math.Max(4, bottom - top);
        int radius = height;
        DrawRoundedBox(hdc, Rect(left, top, right, bottom), radius, theme.Track, theme.Track);

        double clamped = Math.Clamp(fraction, 0d, 1d);
        int fillWidth = (int)Math.Round((right - left) * clamped);
        if (fillWidth > 0)
        {
            int cappedRight = Math.Min(right, left + Math.Max(fillWidth, height));
            DrawRoundedBox(hdc, Rect(left, top, cappedRight, bottom), radius, theme.Accent, theme.Accent);
        }
    }

    internal static void DrawChecklistRow(
        nint hdc,
        int left,
        int top,
        int right,
        int bottom,
        uint dpi,
        nint font,
        string label,
        int state,
        SystemTheme theme)
    {
        int dotSize = NativeMethods.ScaleDpi(18, dpi);
        int dotY = top + ((bottom - top - dotSize) / 2);

        uint circleFill = state == 2 ? theme.Accent : theme.Card;
        uint circleBorder = state >= 1 ? theme.Accent : theme.CardBorder;
        nint pen = NativeMethods.CreatePen(0, state == 1 ? 2 : 1, circleBorder);
        nint brush = NativeMethods.CreateSolidBrush(circleFill);
        nint oldPen = NativeMethods.SelectObject(hdc, pen);
        nint oldBrush = NativeMethods.SelectObject(hdc, brush);
        _ = NativeMethods.Ellipse(hdc, left, dotY, left + dotSize, dotY + dotSize);
        _ = NativeMethods.SelectObject(hdc, oldPen);
        _ = NativeMethods.SelectObject(hdc, oldBrush);
        _ = NativeMethods.DeleteObject(pen);
        _ = NativeMethods.DeleteObject(brush);

        if (state == 2)
        {
            nint checkPen = NativeMethods.CreatePen(0, Math.Max(2, NativeMethods.ScaleDpi(2, dpi)), theme.AccentInk);
            oldPen = NativeMethods.SelectObject(hdc, checkPen);
            _ = NativeMethods.MoveToEx(hdc, left + NativeMethods.ScaleDpi(4, dpi), dotY + NativeMethods.ScaleDpi(9, dpi), 0);
            _ = NativeMethods.LineTo(hdc, left + NativeMethods.ScaleDpi(8, dpi), dotY + NativeMethods.ScaleDpi(13, dpi));
            _ = NativeMethods.LineTo(hdc, left + NativeMethods.ScaleDpi(14, dpi), dotY + NativeMethods.ScaleDpi(5, dpi));
            _ = NativeMethods.SelectObject(hdc, oldPen);
            _ = NativeMethods.DeleteObject(checkPen);
        }
        else if (state == 1)
        {
            int inset = NativeMethods.ScaleDpi(5, dpi);
            nint dotPen = NativeMethods.CreatePen(0, 1, theme.Accent);
            nint dotBrush = NativeMethods.CreateSolidBrush(theme.Accent);
            oldPen = NativeMethods.SelectObject(hdc, dotPen);
            oldBrush = NativeMethods.SelectObject(hdc, dotBrush);
            _ = NativeMethods.Ellipse(hdc, left + inset, dotY + inset, left + dotSize - inset, dotY + dotSize - inset);
            _ = NativeMethods.SelectObject(hdc, oldPen);
            _ = NativeMethods.SelectObject(hdc, oldBrush);
            _ = NativeMethods.DeleteObject(dotPen);
            _ = NativeMethods.DeleteObject(dotBrush);
        }

        nint oldFont = NativeMethods.SelectObject(hdc, font);
        _ = NativeMethods.SetBkMode(hdc, NativeMethods.TransparentBkMode);
        _ = NativeMethods.SetTextColor(hdc, state >= 1 ? theme.Ink : theme.SubtleInk);
        NativeMethods.RECT textRect = Rect(left + dotSize + NativeMethods.ScaleDpi(12, dpi), top, right, bottom);
        unsafe
        {
            _ = NativeMethods.DrawTextW(
                hdc,
                label,
                -1,
                (nint)(&textRect),
                NativeMethods.DtLeft | NativeMethods.DtVCenter | NativeMethods.DtSingleLine | NativeMethods.DtEndEllipsis);
        }

        _ = NativeMethods.SelectObject(hdc, oldFont);
    }
}
