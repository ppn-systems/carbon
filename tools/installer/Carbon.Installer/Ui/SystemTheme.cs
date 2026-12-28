// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Runtime.Versioning;
using System.Security;
using Microsoft.Win32;

namespace Carbon.Installer.Ui;

/// <summary>Adaptive Windows 11 Light/Dark Fluent palette derived from the user's OS theme and DWM accent color.</summary>
public readonly record struct SystemTheme(
    bool IsDark,
    uint Accent,
    uint AccentInk,
    uint Surface,
    uint Card,
    uint CardHover,
    uint CardSelected,
    uint CardBorder,
    uint Footer,
    uint Divider,
    uint Track,
    uint Ink,
    uint MutedInk,
    uint SubtleInk,
    uint Danger,
    uint DangerSurface,
    uint DangerBorder)
{
    private const uint DefaultWindowsBlue = 0x00D47800;

    /// <summary>Detects the current Windows application theme and DWM accent color from the user registry.</summary>
    public static SystemTheme Detect()
    {
        if (!OperatingSystem.IsWindows())
        {
            return Light(DefaultWindowsBlue);
        }

        bool isDark = DetectDarkTheme();
        uint accent = DetectAccent(isDark);
        return isDark ? Dark(accent) : Light(accent);
    }

    /// <summary>Creates a Windows 11 light-mode Fluent palette using the specified BGR <c>COLORREF</c> accent.</summary>
    public static SystemTheme Light(uint accentColorRef)
    {
        uint accent = NormalizeAccent(accentColorRef, isDark: false);
        const uint surface = 0x00F3F3F3;
        const uint card = 0x00FFFFFF;
        return new SystemTheme(
            IsDark: false,
            Accent: accent,
            AccentInk: ColorRef.ContrastingInk(accent),
            Surface: surface,
            Card: card,
            CardHover: 0x00F9F9F9,
            CardSelected: ColorRef.Blend(card, accent, 0.10),
            CardBorder: 0x00DFDFDF,
            Footer: 0x00EBEBEB,
            Divider: 0x00E0E0E0,
            Track: 0x00D8D8D8,
            Ink: 0x001A1A1A,
            MutedInk: 0x005C5C5C,
            SubtleInk: 0x00757575,
            Danger: 0x002B2BC4,
            DangerSurface: 0x00F4F4FD,
            DangerBorder: 0x00A8A8E8);
    }

    /// <summary>Creates a Windows 11 dark-mode Fluent palette using the specified BGR <c>COLORREF</c> accent.</summary>
    public static SystemTheme Dark(uint accentColorRef)
    {
        uint accent = NormalizeAccent(accentColorRef, isDark: true);
        const uint surface = 0x00202020;
        const uint card = 0x002B2B2B;
        return new SystemTheme(
            IsDark: true,
            Accent: accent,
            AccentInk: ColorRef.ContrastingInk(accent),
            Surface: surface,
            Card: card,
            CardHover: 0x00333333,
            CardSelected: ColorRef.Blend(card, accent, 0.16),
            CardBorder: 0x003E3E3E,
            Footer: 0x00191919,
            Divider: 0x00363636,
            Track: 0x00424242,
            Ink: 0x00FFFFFF,
            MutedInk: 0x00C2C2C2,
            SubtleInk: 0x008E8E8E,
            Danger: 0x005B5BE0,
            DangerSurface: 0x00282438,
            DangerBorder: 0x004D4D8C);
    }

    /// <summary>Clamps extreme dark or extreme bright accents so progress bars and buttons remain legible.</summary>
    public static uint NormalizeAccent(uint colorRef, bool isDark)
    {
        uint bgr = colorRef & 0x00FFFFFFu;
        uint luminance = ColorRef.Luminance(bgr);
        if (isDark && luminance < 75u)
        {
            return 0x00FFCE60;
        }

        if (!isDark && luminance > 205u)
        {
            return DefaultWindowsBlue;
        }

        return bgr;
    }

    [SupportedOSPlatform("windows")]
    private static bool DetectDarkTheme()
    {
        try
        {
            using RegistryKey? personalize = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            if (personalize?.GetValue("AppsUseLightTheme") is int appsUseLightTheme)
            {
                return appsUseLightTheme == 0;
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or SecurityException or IOException)
        {
        }

        return false;
    }

    [SupportedOSPlatform("windows")]
    private static uint DetectAccent(bool isDark)
    {
        try
        {
            using RegistryKey? dwm = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\DWM");
            if (dwm is not null)
            {
                if (TryReadDword(dwm.GetValue("AccentColor"), out uint abgr))
                {
                    return NormalizeAccent(abgr & 0x00FFFFFFu, isDark);
                }

                if (TryReadDword(dwm.GetValue("ColorizationColor"), out uint argb))
                {
                    uint r = (argb >> 16) & 0xFFu;
                    uint g = (argb >> 8) & 0xFFu;
                    uint b = argb & 0xFFu;
                    return NormalizeAccent((b << 16) | (g << 8) | r, isDark);
                }
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or SecurityException or IOException)
        {
        }

        return NormalizeAccent(DefaultWindowsBlue, isDark);
    }

    private static bool TryReadDword(object? value, out uint result)
    {
        if (value is int signedValue)
        {
            result = unchecked((uint)signedValue);
            return true;
        }

        if (value is uint unsignedValue)
        {
            result = unsignedValue;
            return true;
        }

        result = 0;
        return false;
    }
}
