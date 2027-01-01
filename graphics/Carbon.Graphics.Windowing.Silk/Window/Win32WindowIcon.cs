// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Carbon.Graphics.Windowing.Silk.Window;

/// <summary>
/// Applies the Win32 icon resource embedded in the hosting executable (<c>ID 32512</c>, matching .NET's
/// <c>&lt;ApplicationIcon&gt;</c>) directly to the GLFW window class and HWND, so Windows 11 Taskbar, Alt-Tab,
/// and the caption bar display the native multi-DPI <c>.ico</c> icon rather than GLFW's default window class icon.
/// </summary>
internal static partial class Win32WindowIcon
{
    private const nint ResourceIdAppIcon = 32512;
    private const uint ImageIcon = 1;
    private const uint LrShared = 0x00008000;
    private const int SmCxIcon = 11;
    private const int SmCyIcon = 12;
    private const int SmCxSmIcon = 49;
    private const int SmCySmIcon = 50;
    private const uint WmSetIcon = 0x0080;
    private const nint IconSmall = 0;
    private const nint IconBig = 1;
    private const int GclpHIcon = -14;
    private const int GclpHIconSm = -34;

    [SupportedOSPlatform("windows")]
    public static bool TryApplyFromExecutable(nint hwnd)
    {
        if (hwnd == 0)
        {
            return false;
        }

        nint hModule = GetModuleHandleW(0);
        if (hModule == 0)
        {
            return false;
        }

        int bigW = GetSystemMetrics(SmCxIcon);
        int bigH = GetSystemMetrics(SmCyIcon);
        int smallW = GetSystemMetrics(SmCxSmIcon);
        int smallH = GetSystemMetrics(SmCySmIcon);

        nint hBig = LoadImageW(hModule, ResourceIdAppIcon, ImageIcon, bigW, bigH, LrShared);
        nint hSmall = LoadImageW(hModule, ResourceIdAppIcon, ImageIcon, smallW, smallH, LrShared);

        if (hBig != 0)
        {
            SetClassIcon(hwnd, GclpHIcon, hBig);
            _ = SendMessageW(hwnd, WmSetIcon, IconBig, hBig);
        }

        if (hSmall != 0)
        {
            SetClassIcon(hwnd, GclpHIconSm, hSmall);
            _ = SendMessageW(hwnd, WmSetIcon, IconSmall, hSmall);
        }

        return hBig != 0 || hSmall != 0;
    }

    [SupportedOSPlatform("windows")]
    private static void SetClassIcon(nint hwnd, int index, nint hIcon)
    {
        if (nint.Size == 8)
        {
            _ = SetClassLongPtrW(hwnd, index, hIcon);
        }
        else
        {
            _ = SetClassLongW(hwnd, index, unchecked((int)hIcon));
        }
    }

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint GetModuleHandleW(nint lpModuleName);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int GetSystemMetrics(int nIndex);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint LoadImageW(nint hInst, nint name, uint type, int cx, int cy, uint fuLoad);

    [LibraryImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint SendMessageW(nint hWnd, uint msg, nint wParam, nint lParam);

    [LibraryImport("user32.dll", EntryPoint = "SetClassLongPtrW")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint SetClassLongPtrW(nint hWnd, int nIndex, nint dwNewLong);

    [LibraryImport("user32.dll", EntryPoint = "SetClassLongW")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int SetClassLongW(nint hWnd, int nIndex, int dwNewLong);
}
