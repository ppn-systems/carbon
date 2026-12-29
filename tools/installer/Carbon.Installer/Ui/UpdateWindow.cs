// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Installer.Deployment;
using Carbon.Installer.Localization;

namespace Carbon.Installer.Ui;

/// <summary>Compact, double-buffered, Per-Monitor-V2 DPI-aware Win32 progress window for staged updates.</summary>
[SupportedOSPlatform("windows")]
internal sealed class UpdateWindow : IDisposable
{
    private const uint WmAppUpdate = 0x8001;
    private const uint WmAppFinished = 0x8002;

    private readonly UiLanguage _language;
    private readonly Lock _stateLock = new();
    private readonly TaskbarBadge _taskbar = new();
    private readonly CancellationTokenSource _cts = new();

    private string _statusText;
    private string _detailText = string.Empty;
    private double _progress;
    private string? _errorMessage;
    private int _exitCode;
    private bool _workCompleted;
    private nint _hwnd;
    private nint _brandIcon;
    private nint _surfaceBrush;
    private SystemTheme _theme;

    private UpdateWindow(UiLanguage language)
    {
        _language = language;
        _statusText = LocalizedText.Preparing(language);
        _theme = SystemTheme.Detect();
    }

    internal static void FocusExisting()
    {
        nint existing = NativeMethods.FindWindowW(GetWindowClassName(), null);
        if (existing != 0)
        {
            _ = NativeMethods.ShowWindow(existing, NativeMethods.SwRestore);
            _ = NativeMethods.SetForegroundWindow(existing);
        }
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Background update errors are surfaced in the Win32 dialog.")]
    internal static int Run(UiLanguage language, Func<IProgress<DeploymentProgress>, CancellationToken, Task> work)
    {
        _ = NativeMethods.CoInitializeEx(0, NativeMethods.CoinitApartmentThreaded);
        NativeMethods.EnableDarkModeForApp();
        try
        {
            using UpdateWindow window = new(language);
            return window.RunCore(work);
        }
        finally
        {
            NativeMethods.CoUninitialize();
        }
    }

    public void Dispose()
    {
        _cts.Dispose();
        _taskbar.Dispose();
        if (_surfaceBrush != 0)
        {
            _ = NativeMethods.DeleteObject(_surfaceBrush);
            _surfaceBrush = 0;
        }
    }

    private static string GetWindowClassName() => $"CarbonInstallerWindow_{ProductIdentity.Slug}";

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Background update errors are surfaced in the Win32 dialog.")]
    private int RunCore(Func<IProgress<DeploymentProgress>, CancellationToken, Task> work)
    {
        _surfaceBrush = NativeMethods.CreateSolidBrush(_theme.Surface);
        GCHandle selfHandle = GCHandle.Alloc(this);
        try
        {
            _hwnd = this.CreateMainWindow(GCHandle.ToIntPtr(selfHandle));
            if (_hwnd == 0)
            {
                return 1;
            }

            _taskbar.Attach();

            Progress<DeploymentProgress> progress = new(update =>
            {
                lock (_stateLock)
                {
                    _statusText = update.Status;
                    _detailText = update.Detail;
                    _progress = Math.Clamp(update.Fraction, 0d, 1d);
                }

                if (_hwnd != 0)
                {
                    _ = NativeMethods.PostMessageW(_hwnd, WmAppUpdate, 0, 0);
                }
            });

            _ = Task.Run(async () =>
            {
                try
                {
                    await work(progress, _cts.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    _exitCode = 1;
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    _exitCode = 1;
                    string friendly = LocalizedText.FormatError(ex, _language);
                    lock (_stateLock)
                    {
                        _errorMessage = friendly;
                        _statusText = friendly;
                        _detailText = string.Empty;
                    }
                }
                finally
                {
                    _workCompleted = true;
                    if (_hwnd != 0)
                    {
                        _ = NativeMethods.PostMessageW(_hwnd, WmAppFinished, 0, 0);
                    }
                }
            }, CancellationToken.None);

            RunMessageLoop();
            _cts.Cancel();
            return _exitCode;
        }
        finally
        {
            if (selfHandle.IsAllocated)
            {
                selfHandle.Free();
            }
        }
    }

    private nint CreateMainWindow(nint selfPtr)
    {
        nint hInstance = NativeMethods.GetModuleHandleW(null);
        string className = GetWindowClassName();
        string windowTitle = $"{ProductIdentity.DisplayName} Updater";
        _brandIcon = NativeMethods.LoadAppIcon(hInstance);

        unsafe
        {
            fixed (char* pClassName = className)
            {
                NativeMethods.WNDCLASSEXW wc = new()
                {
                    cbSize = (uint)sizeof(NativeMethods.WNDCLASSEXW),
                    lpfnWndProc = (nint)(delegate* unmanaged[Stdcall]<nint, uint, nint, nint, nint>)&WndProc,
                    hInstance = hInstance,
                    hIcon = _brandIcon,
                    hIconSm = _brandIcon,
                    hCursor = NativeMethods.LoadCursorW(0, (nint)NativeMethods.IdcArrow),
                    hbrBackground = _surfaceBrush,
                    lpszClassName = (nint)pClassName,
                };

                _ = NativeMethods.RegisterClassExW((nint)(&wc));
            }

            int width = NativeMethods.ScaleDpi(520, 96);
            int height = NativeMethods.ScaleDpi(220, 96);
            NativeMethods.RECT workArea;
            int x = 100;
            int y = 100;
            if (NativeMethods.SystemParametersInfoW(NativeMethods.SpiGetWorkArea, 0, (nint)(&workArea), 0) != 0)
            {
                x = workArea.left + Math.Max(0, (workArea.right - workArea.left - width) / 2);
                y = workArea.top + Math.Max(0, (workArea.bottom - workArea.top - height) / 2);
            }

            nint hwnd = NativeMethods.CreateWindowExW(
                0,
                className,
                windowTitle,
                NativeMethods.WsOverlapped | NativeMethods.WsCaption | NativeMethods.WsSysMenu | NativeMethods.WsMinimizeBox | NativeMethods.WsVisible,
                x,
                y,
                width,
                height,
                0,
                0,
                hInstance,
                selfPtr);

            if (hwnd != 0)
            {
                NativeMethods.ApplyWindowTheme(hwnd, _theme.IsDark);
                uint actualDpi = NativeMethods.GetDpiForWindow(hwnd);
                if (actualDpi > 0 && actualDpi != 96)
                {
                    int scaledW = NativeMethods.ScaleDpi(520, actualDpi);
                    int scaledH = NativeMethods.ScaleDpi(220, actualDpi);
                    int newX = workArea.right > workArea.left
                        ? workArea.left + Math.Max(0, (workArea.right - workArea.left - scaledW) / 2)
                        : x;
                    int newY = workArea.bottom > workArea.top
                        ? workArea.top + Math.Max(0, (workArea.bottom - workArea.top - scaledH) / 2)
                        : y;
                    _ = NativeMethods.SetWindowPos(hwnd, 0, newX, newY, scaledW, scaledH, 0x0004 | 0x0010);
                }
            }

            return hwnd;
        }
    }

    private static void RunMessageLoop()
    {
        unsafe
        {
            NativeMethods.MSG msg;
            while (NativeMethods.GetMessageW((nint)(&msg), 0, 0, 0) > 0)
            {
                _ = NativeMethods.TranslateMessage((nint)(&msg));
                _ = NativeMethods.DispatchMessageW((nint)(&msg));
            }
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint WndProc(nint hwnd, uint msg, nint wParam, nint lParam)
    {
        if (msg == NativeMethods.WmNcCreate)
        {
            unsafe
            {
                NativeMethods.CREATESTRUCTW* cs = (NativeMethods.CREATESTRUCTW*)lParam;
                _ = NativeMethods.SetWindowLongPtrW(hwnd, NativeMethods.GwlpUserData, cs->lpCreateParams);
            }

            return NativeMethods.DefWindowProcW(hwnd, msg, wParam, lParam);
        }

        nint userPtr = NativeMethods.GetWindowLongPtrW(hwnd, NativeMethods.GwlpUserData);
        if (userPtr == 0)
        {
            return NativeMethods.DefWindowProcW(hwnd, msg, wParam, lParam);
        }

        GCHandle handle = GCHandle.FromIntPtr(userPtr);
        if (handle.Target is not UpdateWindow self)
        {
            return NativeMethods.DefWindowProcW(hwnd, msg, wParam, lParam);
        }

        return self.HandleMessage(hwnd, msg, wParam, lParam);
    }

    private unsafe nint HandleMessage(nint hwnd, uint msg, nint wParam, nint lParam)
    {
        switch (msg)
        {
            case NativeMethods.WmEraseBkgnd:
                return 1;

            case NativeMethods.WmSettingChange:
                _theme = SystemTheme.Detect();
                if (_surfaceBrush != 0)
                {
                    _ = NativeMethods.DeleteObject(_surfaceBrush);
                }

                _surfaceBrush = NativeMethods.CreateSolidBrush(_theme.Surface);
                NativeMethods.ApplyWindowTheme(hwnd, _theme.IsDark);
                _ = NativeMethods.InvalidateRect(hwnd, 0, bErase: 0);
                return 0;

            case NativeMethods.WmDpiChanged:
                if (lParam != 0)
                {
                    NativeMethods.RECT* suggested = (NativeMethods.RECT*)lParam;
                    _ = NativeMethods.SetWindowPos(
                        hwnd,
                        0,
                        suggested->left,
                        suggested->top,
                        suggested->right - suggested->left,
                        suggested->bottom - suggested->top,
                        0x0004 | 0x0014);
                    _ = NativeMethods.InvalidateRect(hwnd, 0, bErase: 0);
                }

                return 0;

            case WmAppUpdate:
                double progress;
                lock (_stateLock)
                {
                    progress = _progress;
                }

                _taskbar.SetProgress(hwnd, progress);
                _ = NativeMethods.InvalidateRect(hwnd, 0, bErase: 0);
                return 0;

            case WmAppFinished:
                _ = NativeMethods.InvalidateRect(hwnd, 0, bErase: 0);
                string? error;
                lock (_stateLock)
                {
                    error = _errorMessage;
                }

                if (!string.IsNullOrEmpty(error))
                {
                    _taskbar.SetError(hwnd);
                    _ = NativeMethods.MessageBoxW(hwnd, error, $"{ProductIdentity.DisplayName} Updater", NativeMethods.MbIconError);
                }
                else
                {
                    _taskbar.Clear(hwnd);
                }

                _ = NativeMethods.DestroyWindow(hwnd);
                return 0;

            case NativeMethods.WmClose:
                if (!_workCompleted)
                {
                    int choice = NativeMethods.MessageBoxW(
                        hwnd,
                        LocalizedText.CancelConfirmMessage(_language),
                        $"{ProductIdentity.DisplayName} Updater",
                        NativeMethods.MbYesNo | NativeMethods.MbIconWarning | NativeMethods.MbDefButton2);
                    if (choice != NativeMethods.IdYes)
                    {
                        return 0;
                    }

                    _cts.Cancel();
                }

                _ = NativeMethods.DestroyWindow(hwnd);
                return 0;

            case NativeMethods.WmPaint:
                this.PaintWindow(hwnd);
                return 0;

            case NativeMethods.WmDestroy:
                _hwnd = 0;
                NativeMethods.PostQuitMessage(0);
                return 0;

            default:
                return NativeMethods.DefWindowProcW(hwnd, msg, wParam, lParam);
        }
    }

    private void PaintWindow(nint hwnd)
    {
        unsafe
        {
            NativeMethods.PAINTSTRUCT ps;
            nint hdc = NativeMethods.BeginPaint(hwnd, (nint)(&ps));
            if (hdc == 0)
            {
                return;
            }

            NativeMethods.RECT client;
            _ = NativeMethods.GetClientRect(hwnd, (nint)(&client));
            int width = Math.Max(1, client.right - client.left);
            int height = Math.Max(1, client.bottom - client.top);

            nint memDc = NativeMethods.CreateCompatibleDC(hdc);
            nint memBmp = NativeMethods.CreateCompatibleBitmap(hdc, width, height);
            nint oldBmp = NativeMethods.SelectObject(memDc, memBmp);

            nint bgBrush = NativeMethods.CreateSolidBrush(_theme.Surface);
            _ = NativeMethods.FillRect(memDc, (nint)(&client), bgBrush);
            _ = NativeMethods.DeleteObject(bgBrush);

            string statusText;
            string detailText;
            double progress;
            lock (_stateLock)
            {
                statusText = _statusText;
                detailText = _detailText;
                progress = _progress;
            }

            uint dpi = NativeMethods.GetDpiForWindow(hwnd);
            if (dpi == 0)
            {
                dpi = 96;
            }

            int pad = NativeMethods.ScaleDpi(26, dpi);
            int iconSize = NativeMethods.ScaleDpi(34, dpi);
            int titleLeft = _brandIcon != 0 ? pad + iconSize + NativeMethods.ScaleDpi(12, dpi) : pad;

            if (_brandIcon != 0)
            {
                _ = NativeMethods.DrawIconEx(memDc, pad, NativeMethods.ScaleDpi(20, dpi), _brandIcon, iconSize, iconSize, 0, 0, 3);
            }

            _ = NativeMethods.SetBkMode(memDc, NativeMethods.TransparentBkMode);

            nint titleFont = NativeMethods.CreateFontW(-NativeMethods.ScaleDpi(20, dpi), 0, 0, 0, 600, 0, 0, 0, 1, 0, 0, 5, 0, "Segoe UI");
            nint bodyFont = NativeMethods.CreateFontW(-NativeMethods.ScaleDpi(14, dpi), 0, 0, 0, 400, 0, 0, 0, 1, 0, 0, 5, 0, "Segoe UI");
            nint detailFont = NativeMethods.CreateFontW(-NativeMethods.ScaleDpi(12, dpi), 0, 0, 0, 400, 0, 0, 0, 1, 0, 0, 5, 0, "Segoe UI");

            nint oldFont = NativeMethods.SelectObject(memDc, titleFont);
            _ = NativeMethods.SetTextColor(memDc, _theme.Ink);
            NativeMethods.RECT titleRect = WizardPainter.Rect(titleLeft, NativeMethods.ScaleDpi(24, dpi), client.right - pad, NativeMethods.ScaleDpi(56, dpi));
            _ = NativeMethods.DrawTextW(memDc, ProductIdentity.DisplayName, -1, (nint)(&titleRect), NativeMethods.DtLeft | NativeMethods.DtSingleLine | NativeMethods.DtEndEllipsis);

            _ = NativeMethods.SelectObject(memDc, bodyFont);
            _ = NativeMethods.SetTextColor(memDc, _theme.MutedInk);
            NativeMethods.RECT statusRect = WizardPainter.Rect(pad, NativeMethods.ScaleDpi(72, dpi), client.right - pad, NativeMethods.ScaleDpi(98, dpi));
            _ = NativeMethods.DrawTextW(memDc, statusText, -1, (nint)(&statusRect), NativeMethods.DtLeft | NativeMethods.DtSingleLine | NativeMethods.DtEndEllipsis);

            if (!string.IsNullOrEmpty(detailText))
            {
                _ = NativeMethods.SelectObject(memDc, detailFont);
                _ = NativeMethods.SetTextColor(memDc, _theme.SubtleInk);
                NativeMethods.RECT detailRect = WizardPainter.Rect(pad, NativeMethods.ScaleDpi(100, dpi), client.right - pad, NativeMethods.ScaleDpi(120, dpi));
                _ = NativeMethods.DrawTextW(memDc, detailText, -1, (nint)(&detailRect), NativeMethods.DtLeft | NativeMethods.DtSingleLine | NativeMethods.DtEndEllipsis);
            }

            WizardPainter.DrawProgressBar(memDc, pad, NativeMethods.ScaleDpi(132, dpi), client.right - pad, NativeMethods.ScaleDpi(144, dpi), progress, _theme);

            _ = NativeMethods.SelectObject(memDc, oldFont);
            _ = NativeMethods.DeleteObject(titleFont);
            _ = NativeMethods.DeleteObject(bodyFont);
            _ = NativeMethods.DeleteObject(detailFont);

            _ = NativeMethods.BitBlt(hdc, 0, 0, width, height, memDc, 0, 0, NativeMethods.SrcCopy);
            _ = NativeMethods.SelectObject(memDc, oldBmp);
            _ = NativeMethods.DeleteObject(memBmp);
            _ = NativeMethods.DeleteDC(memDc);
            _ = NativeMethods.EndPaint(hwnd, (nint)(&ps));
        }
    }
}
