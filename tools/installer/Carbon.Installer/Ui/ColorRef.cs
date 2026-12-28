// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;

namespace Carbon.Installer.Ui;

/// <summary>Helpers for parsing, blending, and contrasting Win32 BGR <c>COLORREF</c> (<c>0x00BBGGRR</c>) colors.</summary>
public static class ColorRef
{
    /// <summary>Parses a <c>#RRGGBB</c> hex string into a BGR <c>COLORREF</c>, or returns <paramref name="fallback"/>.</summary>
    public static uint FromHex(string? hex, uint fallback)
    {
        if (string.IsNullOrWhiteSpace(hex))
        {
            return fallback;
        }

        string trimmed = hex.Trim();
        if (trimmed.StartsWith('#'))
        {
            trimmed = trimmed[1..];
        }

        if (trimmed.Length != 6 || !uint.TryParse(trimmed, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint rgb))
        {
            return fallback;
        }

        uint r = (rgb >> 16) & 0xFFu;
        uint g = (rgb >> 8) & 0xFFu;
        uint b = rgb & 0xFFu;
        return (b << 16) | (g << 8) | r;
    }

    /// <summary>Alpha-blends <paramref name="overlay"/> over <paramref name="baseColor"/>.</summary>
    public static uint Blend(uint baseColor, uint overlay, double alpha)
    {
        double clamped = Math.Clamp(alpha, 0d, 1d);
        uint br = baseColor & 0xFFu;
        uint bg = (baseColor >> 8) & 0xFFu;
        uint bb = (baseColor >> 16) & 0xFFu;

        uint or = overlay & 0xFFu;
        uint og = (overlay >> 8) & 0xFFu;
        uint ob = (overlay >> 16) & 0xFFu;

        uint r = (uint)Math.Round(br + ((or - (double)br) * clamped));
        uint g = (uint)Math.Round(bg + ((og - (double)bg) * clamped));
        uint b = (uint)Math.Round(bb + ((ob - (double)bb) * clamped));
        return ((b & 0xFFu) << 16) | ((g & 0xFFu) << 8) | (r & 0xFFu);
    }

    /// <summary>Picks crisp dark or white foreground ink for <paramref name="background"/>.</summary>
    public static uint ContrastingInk(uint background) =>
        Luminance(background) >= 145u ? 0x00141414u : 0x00FFFFFFu;

    /// <summary>Computes perceived luminance in <c>[0, 255]</c> for a BGR <c>COLORREF</c>.</summary>
    public static uint Luminance(uint bgr)
    {
        uint r = bgr & 0xFFu;
        uint g = (bgr >> 8) & 0xFFu;
        uint b = (bgr >> 16) & 0xFFu;
        return ((299u * r) + (587u * g) + (114u * b)) / 1000u;
    }
}
