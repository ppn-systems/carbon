// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Carbon.Installer.Ui;

/// <summary>Native AOT-compatible Win32 P/Invoke declarations, structs, and window theme integration.</summary>
[SupportedOSPlatform("windows")]
internal static partial class NativeMethods
{
    internal const uint WsOverlapped = 0x00000000;
    internal const uint WsCaption = 0x00C00000;
    internal const uint WsSysMenu = 0x00080000;
    internal const uint WsMinimizeBox = 0x00020000;
    internal const uint WsVisible = 0x10000000;

    internal const uint WmNcCreate = 0x0081;
    internal const uint WmDestroy = 0x0002;
    internal const uint WmPaint = 0x000F;
    internal const uint WmEraseBkgnd = 0x0014;
    internal const uint WmSetCursor = 0x0020;
    internal const uint WmSettingChange = 0x001A;
    internal const uint WmClose = 0x0010;
    internal const uint WmKeyDown = 0x0100;
    internal const uint WmMouseMove = 0x0200;
    internal const uint WmLButtonDown = 0x0201;
    internal const uint WmLButtonUp = 0x0202;
    internal const uint WmCaptureChanged = 0x0215;
    internal const uint WmMouseLeave = 0x02A3;
    internal const uint WmDpiChanged = 0x02E0;

    internal const int VkTab = 0x09;
    internal const int VkReturn = 0x0D;
    internal const int VkShift = 0x10;
    internal const int VkEscape = 0x1B;
    internal const int VkSpace = 0x20;

    internal const int GwlpUserData = -21;
    internal const uint SpiGetWorkArea = 0x0030;
    internal const uint SrcCopy = 0x00CC0020;
    internal const int TransparentBkMode = 1;
    internal const uint DtLeft = 0x0000;
    internal const uint DtCenter = 0x0001;
    internal const uint DtRight = 0x0002;
    internal const uint DtVCenter = 0x0004;
    internal const uint DtWordBreak = 0x0010;
    internal const uint DtSingleLine = 0x0020;
    internal const uint DtNoPrefix = 0x00000800;
    internal const uint DtEndEllipsis = 0x8000;

    internal const int SwRestore = 9;
    internal const uint MbYesNo = 0x00000004;
    internal const uint MbIconError = 0x00000010;
    internal const uint MbIconWarning = 0x00000030;
    internal const uint MbDefButton2 = 0x00000100;
    internal const int IdYes = 6;
    internal const uint CoinitApartmentThreaded = 0x2;

    internal const uint IdcArrow = 32512;
    internal const uint IdcHand = 32649;
    internal const uint TmeLeave = 0x00000002;
    internal const uint MfString = 0x00000000;
    internal const uint MfChecked = 0x00000008;
    internal const uint TpmReturnCmd = 0x0100;
    internal const uint TpmLeftAlign = 0x0000;
    internal const uint TpmTopAlign = 0x0000;

    private const int DwmwaUseImmersiveDarkMode = 20;
    private const int DwmwaWindowCornerPreference = 33;
    private const int DwmwcpRound = 2;

    internal static int ScaleDpi(int logicalPx, uint dpi) =>
        (int)Math.Round(logicalPx * (dpi / 96.0));

    internal static void EnableDarkModeForApp()
    {
        try
        {
            _ = SetPreferredAppMode(1);
            FlushMenuThemes();
        }
        catch (EntryPointNotFoundException)
        {
        }
        catch (DllNotFoundException)
        {
        }
    }

    internal static void ApplyWindowTheme(nint hwnd, bool isDark)
    {
        if (hwnd == 0)
        {
            return;
        }

        try
        {
            _ = AllowDarkModeForWindow(hwnd, isDark ? 1 : 0);
        }
        catch (EntryPointNotFoundException)
        {
        }
        catch (DllNotFoundException)
        {
        }

        unsafe
        {
            int darkMode = isDark ? 1 : 0;
            _ = DwmSetWindowAttribute(hwnd, DwmwaUseImmersiveDarkMode, (nint)(&darkMode), sizeof(int));

            int cornerPref = DwmwcpRound;
            _ = DwmSetWindowAttribute(hwnd, DwmwaWindowCornerPreference, (nint)(&cornerPref), sizeof(int));
        }
    }

    internal static nint LoadAppIcon(nint hInstance)
    {
        nint icon = LoadImageW(hInstance, 32512, 1, 0, 0, 0x00000040 | 0x00008000);
        return icon != 0 ? icon : LoadIconW(0, 32512);
    }

    internal static void TrackMouseLeave(nint hwnd)
    {
        unsafe
        {
            TRACKMOUSEEVENT tme = new()
            {
                cbSize = (uint)sizeof(TRACKMOUSEEVENT),
                dwFlags = TmeLeave,
                hwndTrack = hwnd,
                dwHoverTime = 0,
            };
            _ = TrackMouseEvent((nint)(&tme));
        }
    }

    internal static int SignedLowWord(nint value) => unchecked((short)(value.ToInt64() & 0xFFFF));

    internal static int SignedHighWord(nint value) => unchecked((short)((value.ToInt64() >> 16) & 0xFFFF));

    [StructLayout(LayoutKind.Sequential)]
    internal struct RECT
    {
        public int left;
        public int top;
        public int right;
        public int bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct POINT
    {
        public int x;
        public int y;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct MSG
    {
        public nint hwnd;
        public uint message;
        public nint wParam;
        public nint lParam;
        public uint time;
        public POINT pt;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct PAINTSTRUCT
    {
        public nint hdc;
        public int fErase;
        public RECT rcPaint;
        public int fRestore;
        public int fIncUpdate;
        public long rgbReserved0;
        public long rgbReserved1;
        public long rgbReserved2;
        public long rgbReserved3;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct TRACKMOUSEEVENT
    {
        public uint cbSize;
        public uint dwFlags;
        public nint hwndTrack;
        public uint dwHoverTime;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct WNDCLASSEXW
    {
        public uint cbSize;
        public uint style;
        public nint lpfnWndProc;
        public int cbClsExtra;
        public int cbWndExtra;
        public nint hInstance;
        public nint hIcon;
        public nint hCursor;
        public nint hbrBackground;
        public nint lpszMenuName;
        public nint lpszClassName;
        public nint hIconSm;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct CREATESTRUCTW
    {
        public nint lpCreateParams;
        public nint hInstance;
        public nint hMenu;
        public nint hwndParent;
        public int cy;
        public int cx;
        public int y;
        public int x;
        public int style;
        public nint lpszName;
        public nint lpszClass;
        public uint dwExStyle;
    }

    [LibraryImport("uxtheme.dll", EntryPoint = "#135")]
    private static partial int SetPreferredAppMode(int appMode);

    [LibraryImport("uxtheme.dll", EntryPoint = "#133")]
    private static partial int AllowDarkModeForWindow(nint hwnd, int allow);

    [LibraryImport("uxtheme.dll", EntryPoint = "#136")]
    private static partial void FlushMenuThemes();

    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16)]
    internal static partial nint GetModuleHandleW(string? lpModuleName);

    [LibraryImport("ole32.dll")]
    internal static partial int CoInitializeEx(nint pvReserved, uint dwCoInit);

    [LibraryImport("ole32.dll")]
    internal static partial void CoUninitialize();

    [LibraryImport("dwmapi.dll")]
    internal static partial int DwmSetWindowAttribute(nint hwnd, int dwAttribute, nint pvAttribute, int cbAttribute);

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    internal static partial nint FindWindowW(string? lpClassName, string? lpWindowName);

    [LibraryImport("user32.dll")]
    internal static partial int ShowWindow(nint hWnd, int nCmdShow);

    [LibraryImport("user32.dll")]
    internal static partial int SetForegroundWindow(nint hWnd);

    [LibraryImport("user32.dll")]
    internal static partial nint LoadCursorW(nint hInstance, nint lpCursorName);

    [LibraryImport("user32.dll")]
    internal static partial nint SetCursor(nint hCursor);

    [LibraryImport("user32.dll")]
    internal static partial nint LoadIconW(nint hInstance, nint lpIconName);

    [LibraryImport("user32.dll")]
    internal static partial nint LoadImageW(nint hInst, nint name, uint type, int cx, int cy, uint fuLoad);

    [LibraryImport("user32.dll")]
    internal static partial ushort RegisterClassExW(nint lpwcx);

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    internal static partial nint CreateWindowExW(
        uint dwExStyle,
        string lpClassName,
        string lpWindowName,
        uint dwStyle,
        int X,
        int Y,
        int nWidth,
        int nHeight,
        nint hWndParent,
        nint hMenu,
        nint hInstance,
        nint lpParam);

    [LibraryImport("user32.dll")]
    internal static partial int DestroyWindow(nint hWnd);

    [LibraryImport("user32.dll")]
    internal static partial int GetClientRect(nint hWnd, nint lpRect);

    [LibraryImport("user32.dll")]
    internal static partial int ClientToScreen(nint hWnd, nint lpPoint);

    [LibraryImport("user32.dll")]
    internal static partial int SetWindowPos(nint hWnd, nint hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    [LibraryImport("user32.dll")]
    internal static partial uint GetDpiForWindow(nint hwnd);

    [LibraryImport("user32.dll")]
    internal static partial int InvalidateRect(nint hWnd, nint lpRect, int bErase);

    [LibraryImport("user32.dll")]
    internal static partial int SystemParametersInfoW(uint uiAction, uint uiParam, nint pvParam, uint fWinIni);

    [LibraryImport("user32.dll")]
    internal static partial int GetMessageW(nint lpMsg, nint hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

    [LibraryImport("user32.dll")]
    internal static partial int TranslateMessage(nint lpMsg);

    [LibraryImport("user32.dll")]
    internal static partial nint DispatchMessageW(nint lpMsg);

    [LibraryImport("user32.dll")]
    internal static partial void PostQuitMessage(int nExitCode);

    [LibraryImport("user32.dll")]
    internal static partial int PostMessageW(nint hWnd, uint Msg, nint wParam, nint lParam);

    [LibraryImport("user32.dll")]
    internal static partial nint DefWindowProcW(nint hWnd, uint Msg, nint wParam, nint lParam);

    [LibraryImport("user32.dll")]
    internal static partial nint GetWindowLongPtrW(nint hWnd, int nIndex);

    [LibraryImport("user32.dll")]
    internal static partial nint SetWindowLongPtrW(nint hWnd, int nIndex, nint dwNewLong);

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    internal static partial int MessageBoxW(nint hWnd, string lpText, string lpCaption, uint uType);

    [LibraryImport("user32.dll")]
    internal static partial int TrackMouseEvent(nint lpEventTrack);

    [LibraryImport("user32.dll")]
    internal static partial nint SetCapture(nint hWnd);

    [LibraryImport("user32.dll")]
    internal static partial int ReleaseCapture();

    [LibraryImport("user32.dll")]
    internal static partial short GetKeyState(int nVirtKey);

    [LibraryImport("user32.dll")]
    internal static partial nint CreatePopupMenu();

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    internal static partial int AppendMenuW(nint hMenu, uint uFlags, nuint uIDNewItem, string lpNewItem);

    [LibraryImport("user32.dll")]
    internal static partial int TrackPopupMenuEx(nint hMenu, uint uFlags, int x, int y, nint hwnd, nint lptpm);

    [LibraryImport("user32.dll")]
    internal static partial int DestroyMenu(nint hMenu);

    [LibraryImport("user32.dll")]
    internal static partial nint BeginPaint(nint hWnd, nint lpPaint);

    [LibraryImport("user32.dll")]
    internal static partial int EndPaint(nint hWnd, nint lpPaint);

    [LibraryImport("user32.dll")]
    internal static partial int FillRect(nint hDC, nint lprc, nint hbr);

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    internal static partial int DrawTextW(nint hdc, string lpchText, int cchText, nint lprc, uint format);

    [LibraryImport("user32.dll")]
    internal static partial int DrawIconEx(
        nint hdc,
        int xLeft,
        int yTop,
        nint hIcon,
        int cxWidth,
        int cyWidth,
        uint istepIfAniCur,
        nint hbrFlickerFreeDraw,
        uint diFlags);

    [LibraryImport("gdi32.dll")]
    internal static partial nint CreateCompatibleDC(nint hdc);

    [LibraryImport("gdi32.dll")]
    internal static partial nint CreateCompatibleBitmap(nint hdc, int cx, int cy);

    [LibraryImport("gdi32.dll")]
    internal static partial int DeleteDC(nint hdc);

    [LibraryImport("gdi32.dll")]
    internal static partial nint SelectObject(nint hdc, nint h);

    [LibraryImport("gdi32.dll")]
    internal static partial int DeleteObject(nint ho);

    [LibraryImport("gdi32.dll")]
    internal static partial nint CreateSolidBrush(uint color);

    [LibraryImport("gdi32.dll")]
    internal static partial nint CreatePen(int iStyle, int cWidth, uint color);

    [LibraryImport("gdi32.dll")]
    internal static partial int RoundRect(nint hdc, int left, int top, int right, int bottom, int width, int height);

    [LibraryImport("gdi32.dll")]
    internal static partial int Ellipse(nint hdc, int left, int top, int right, int bottom);

    [LibraryImport("gdi32.dll")]
    internal static partial int MoveToEx(nint hdc, int x, int y, nint lppt);

    [LibraryImport("gdi32.dll")]
    internal static partial int LineTo(nint hdc, int x, int y);

    [LibraryImport("gdi32.dll")]
    internal static partial int BitBlt(nint hdc, int x, int y, int cx, int cy, nint hdcSrc, int x1, int y1, uint rop);

    [LibraryImport("gdi32.dll")]
    internal static partial int SetBkMode(nint hdc, int mode);

    [LibraryImport("gdi32.dll")]
    internal static partial uint SetTextColor(nint hdc, uint color);

    [LibraryImport("gdi32.dll", StringMarshalling = StringMarshalling.Utf16)]
    internal static partial nint CreateFontW(
        int cHeight,
        int cWidth,
        int cEscapement,
        int cOrientation,
        int cWeight,
        uint bItalic,
        uint bUnderline,
        uint bStrikeOut,
        uint iCharSet,
        uint iOutPrecision,
        uint iClipPrecision,
        uint iQuality,
        uint iPitchAndFamily,
        string pszFaceName);
}
