// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Installer.Catalog;
using Carbon.Installer.Deployment;
using Carbon.Installer.Localization;

namespace Carbon.Installer.Ui;

/// <summary>Custom-rendered 4-step Per-Monitor-V2 DPI-aware Fluent Win32 setup wizard.</summary>
[SupportedOSPlatform("windows")]
internal sealed partial class SetupWindow : IDisposable
{
    private const int StepLanguage = 0;
    private const int StepOptions = 1;
    private const int StepInstalling = 2;
    private const int StepFinish = 3;

    private const int HitNone = 0;
    private const int HitRadioVi = 101;
    private const int HitRadioEn = 102;
    private const int HitComboRelease = 201;
    private const int HitBtnRefresh = 202;
    private const int HitCheckDesktop = 203;
    private const int HitCheckStartMenu = 204;
    private const int HitCheckLaunchNow = 401;
    private const int HitBtnBack = 901;
    private const int HitBtnNext = 902;
    private const int HitBtnCancel = 903;

    private const uint WmAppCatalogLoaded = 0x8010;
    private const uint WmAppCatalogFailed = 0x8011;
    private const uint WmAppProgress = 0x8012;
    private const uint WmAppInstallFinished = 0x8013;
    private const uint WmAppInstallFailed = 0x8014;

    private readonly InstallerWorkflow _workflow;
    private readonly CommandArguments _initialArgs;
    private readonly Lock _stateLock = new();
    private readonly TaskbarBadge _taskbar = new();

    private UiLanguage _language;
    private int _currentStep;
    private int _exitCode;
    private bool _isInstalling;
    private bool _isLoadingCatalog;

    private int _selectedReleaseIndex;
    private bool _createDesktopShortcut;
    private bool _createStartMenuShortcut;
    private bool _launchAfter = true;

    private int _hoveredId;
    private int _pressedId;
    private int _focusedId;
    private bool _trackingLeave;

    private nint _hwnd;
    private nint _brandIcon;
    private nint _surfaceBrush;
    private nint _titleFont;
    private nint _subtitleFont;
    private nint _bodyFont;
    private nint _boldFont;
    private nint _smallFont;
    private nint _monoFont;
    private uint _fontDpi;
    private SystemTheme _theme;

    private IReadOnlyList<ReleaseEntry> _catalog = [];
    private string? _catalogError;
    private DeploymentStage _installStage = DeploymentStage.Preparing;
    private string _installStatus = string.Empty;
    private string _installDetail = string.Empty;
    private double _installProgress;
    private string? _installError;
    private string _installedVersion = string.Empty;
    private readonly string _canonicalInstallDir;
    private CancellationTokenSource? _installCts;

    private SetupWindow(InstallerWorkflow workflow, CommandArguments arguments, UiLanguage language)
    {
        _workflow = workflow;
        _initialArgs = arguments;
        _language = language;
        _currentStep = StepLanguage;
        _createDesktopShortcut = arguments.CreateDesktopShortcut;
        _createStartMenuShortcut = arguments.CreateStartMenuShortcut;
        _launchAfter = arguments.LaunchAfter;
        _canonicalInstallDir = arguments.InstallDir;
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

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Wizard entry surfaces setup errors safely.")]
    internal static int Run(InstallerWorkflow workflow, CommandArguments arguments, UiLanguage language)
    {
        ArgumentNullException.ThrowIfNull(workflow);
        ArgumentNullException.ThrowIfNull(arguments);

        _ = NativeMethods.CoInitializeEx(0, NativeMethods.CoinitApartmentThreaded);
        NativeMethods.EnableDarkModeForApp();
        try
        {
            using SetupWindow wizard = new(workflow, arguments, language);
            return wizard.RunCore();
        }
        finally
        {
            NativeMethods.CoUninitialize();
        }
    }

    public void Dispose()
    {
        _installCts?.Cancel();
        _installCts?.Dispose();
        _installCts = null;
        _taskbar.Dispose();
        this.DestroyFonts();
        if (_surfaceBrush != 0)
        {
            _ = NativeMethods.DeleteObject(_surfaceBrush);
            _surfaceBrush = 0;
        }
    }

    private static string GetWindowClassName() => $"CarbonSetupWizard_{ProductIdentity.Slug}";

    private int RunCore()
    {
        _surfaceBrush = NativeMethods.CreateSolidBrush(_theme.Surface);

        GCHandle selfHandle = GCHandle.Alloc(this);
        try
        {
            _hwnd = this.CreateWizardWindow(GCHandle.ToIntPtr(selfHandle));
            if (_hwnd == 0)
            {
                return 1;
            }

            _taskbar.Attach();
            this.BeginLoadCatalog();
            this.RunMessageLoop();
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

    private nint CreateWizardWindow(nint selfPtr)
    {
        nint hInstance = NativeMethods.GetModuleHandleW(null);
        string className = GetWindowClassName();
        string windowTitle = $"{ProductIdentity.DisplayName} Installer";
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

            int width = NativeMethods.ScaleDpi(660, 96);
            int height = NativeMethods.ScaleDpi(500, 96);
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
                    int scaledW = NativeMethods.ScaleDpi(660, actualDpi);
                    int scaledH = NativeMethods.ScaleDpi(500, actualDpi);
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

    private void RunMessageLoop()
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
    private static unsafe nint WndProc(nint hwnd, uint msg, nint wParam, nint lParam)
    {
        if (msg == NativeMethods.WmNcCreate)
        {
            NativeMethods.CREATESTRUCTW* cs = (NativeMethods.CREATESTRUCTW*)lParam;
            _ = NativeMethods.SetWindowLongPtrW(hwnd, NativeMethods.GwlpUserData, cs->lpCreateParams);
            return NativeMethods.DefWindowProcW(hwnd, msg, wParam, lParam);
        }

        nint userPtr = NativeMethods.GetWindowLongPtrW(hwnd, NativeMethods.GwlpUserData);
        if (userPtr == 0)
        {
            return NativeMethods.DefWindowProcW(hwnd, msg, wParam, lParam);
        }

        GCHandle handle = GCHandle.FromIntPtr(userPtr);
        if (handle.Target is not SetupWindow self)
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
                this.InvalidateWindow();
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
                    this.InvalidateWindow();
                }

                return 0;

            case NativeMethods.WmSetCursor:
                if ((lParam & 0xFFFF) == 1)
                {
                    nint cursor = NativeMethods.LoadCursorW(
                        0,
                        (nint)(_hoveredId != HitNone ? NativeMethods.IdcHand : NativeMethods.IdcArrow));
                    _ = NativeMethods.SetCursor(cursor);
                    return 1;
                }

                return NativeMethods.DefWindowProcW(hwnd, msg, wParam, lParam);

            case NativeMethods.WmMouseMove:
                if (!_trackingLeave)
                {
                    NativeMethods.TrackMouseLeave(hwnd);
                    _trackingLeave = true;
                }

                int mx = NativeMethods.SignedLowWord(lParam);
                int my = NativeMethods.SignedHighWord(lParam);
                int hit = this.HitTest(hwnd, mx, my);
                if (hit != _hoveredId)
                {
                    _hoveredId = hit;
                    this.InvalidateWindow();
                }

                return 0;

            case NativeMethods.WmMouseLeave:
                _trackingLeave = false;
                if (_hoveredId != HitNone)
                {
                    _hoveredId = HitNone;
                    this.InvalidateWindow();
                }

                return 0;

            case NativeMethods.WmLButtonDown:
                int dx = NativeMethods.SignedLowWord(lParam);
                int dy = NativeMethods.SignedHighWord(lParam);
                _pressedId = this.HitTest(hwnd, dx, dy);
                if (_pressedId != HitNone)
                {
                    _focusedId = _pressedId;
                    _ = NativeMethods.SetCapture(hwnd);
                    this.InvalidateWindow();
                }

                return 0;

            case NativeMethods.WmLButtonUp:
                int ux = NativeMethods.SignedLowWord(lParam);
                int uy = NativeMethods.SignedHighWord(lParam);
                int releasedOver = this.HitTest(hwnd, ux, uy);
                int clickedId = _pressedId;
                _pressedId = HitNone;
                _ = NativeMethods.ReleaseCapture();
                this.InvalidateWindow();

                if (clickedId != HitNone && clickedId == releasedOver)
                {
                    this.ActivateHitTarget(hwnd, clickedId);
                }

                return 0;

            case NativeMethods.WmCaptureChanged:
                if (_pressedId != HitNone)
                {
                    _pressedId = HitNone;
                    this.InvalidateWindow();
                }

                return 0;

            case NativeMethods.WmKeyDown:
                this.HandleKeyDown(hwnd, (int)wParam);
                return 0;

            case WmAppCatalogLoaded:
                _isLoadingCatalog = false;
                this.SelectDefaultReleaseIndex();
                this.InvalidateWindow();
                return 0;

            case WmAppCatalogFailed:
                _isLoadingCatalog = false;
                this.InvalidateWindow();
                if (_currentStep == StepOptions && !string.IsNullOrEmpty(_catalogError))
                {
                    _ = NativeMethods.MessageBoxW(hwnd, _catalogError, $"{ProductIdentity.DisplayName} Installer", NativeMethods.MbIconWarning);
                }

                return 0;

            case WmAppProgress:
                double progress;
                lock (_stateLock)
                {
                    progress = _installProgress;
                }

                _taskbar.SetProgress(hwnd, progress);
                this.InvalidateWindow();
                return 0;

            case WmAppInstallFinished:
                _isInstalling = false;
                _taskbar.Clear(hwnd);
                _currentStep = StepFinish;
                _hoveredId = HitNone;
                _pressedId = HitNone;
                _focusedId = HitBtnNext;
                this.InvalidateWindow();
                return 0;

            case WmAppInstallFailed:
                _isInstalling = false;
                _taskbar.SetError(hwnd);
                string? err;
                lock (_stateLock)
                {
                    err = _installError;
                }

                if (!string.IsNullOrEmpty(err))
                {
                    _ = NativeMethods.MessageBoxW(hwnd, err, $"{ProductIdentity.DisplayName} Installer", NativeMethods.MbIconError);
                }

                _taskbar.Clear(hwnd);
                _currentStep = StepOptions;
                _hoveredId = HitNone;
                _pressedId = HitNone;
                this.InvalidateWindow();
                return 0;

            case NativeMethods.WmClose:
                this.HandleCloseRequest(hwnd);
                return 0;

            case NativeMethods.WmPaint:
                this.PaintWizard(hwnd);
                return 0;

            case NativeMethods.WmDestroy:
                _hwnd = 0;
                NativeMethods.PostQuitMessage(0);
                return 0;

            default:
                return NativeMethods.DefWindowProcW(hwnd, msg, wParam, lParam);
        }
    }

    private void HandleKeyDown(nint hwnd, int vk)
    {
        if (vk == NativeMethods.VkEscape)
        {
            this.HandleCloseRequest(hwnd);
            return;
        }

        if (vk == NativeMethods.VkReturn)
        {
            if (this.IsNextEnabled())
            {
                this.ActivateHitTarget(hwnd, HitBtnNext);
            }

            return;
        }

        if (vk == NativeMethods.VkSpace && _focusedId != HitNone)
        {
            this.ActivateHitTarget(hwnd, _focusedId);
            return;
        }

        if (vk == NativeMethods.VkTab)
        {
            int[] order = this.GetFocusableTargetsForStep();
            if (order.Length == 0)
            {
                return;
            }

            bool shift = (NativeMethods.GetKeyState(NativeMethods.VkShift) & 0x8000) != 0;
            int idx = Array.IndexOf(order, _focusedId);
            int nextIdx = idx < 0
                ? 0
                : (shift ? (idx - 1 + order.Length) % order.Length : (idx + 1) % order.Length);
            _focusedId = order[nextIdx];
            this.InvalidateWindow();
        }
    }

    private int[] GetFocusableTargetsForStep() => _currentStep switch
    {
        StepLanguage => [HitRadioVi, HitRadioEn, HitBtnNext, HitBtnCancel],
        StepOptions => [HitComboRelease, HitBtnRefresh, HitCheckDesktop, HitCheckStartMenu, HitBtnBack, HitBtnNext, HitBtnCancel],
        StepInstalling => [HitBtnCancel],
        _ => [HitCheckLaunchNow, HitBtnNext],
    };

    private void HandleCloseRequest(nint hwnd)
    {
        if (_isInstalling)
        {
            int choice = NativeMethods.MessageBoxW(
                hwnd,
                LocalizedText.CancelConfirmMessage(_language),
                $"{ProductIdentity.DisplayName} Installer",
                NativeMethods.MbYesNo | NativeMethods.MbIconWarning | NativeMethods.MbDefButton2);
            if (choice != NativeMethods.IdYes)
            {
                return;
            }

            _exitCode = 1;
            _installCts?.Cancel();
        }

        _ = NativeMethods.DestroyWindow(hwnd);
    }

    private void ActivateHitTarget(nint hwnd, int hitId)
    {
        switch (hitId)
        {
            case HitRadioVi:
                _language = UiLanguage.Vietnamese;
                this.InvalidateWindow();
                break;

            case HitRadioEn:
                _language = UiLanguage.English;
                this.InvalidateWindow();
                break;

            case HitComboRelease:
                this.ShowReleasePopupMenu(hwnd);
                break;

            case HitBtnRefresh:
                this.BeginLoadCatalog();
                break;

            case HitCheckDesktop:
                _createDesktopShortcut = !_createDesktopShortcut;
                this.InvalidateWindow();
                break;

            case HitCheckStartMenu:
                _createStartMenuShortcut = !_createStartMenuShortcut;
                this.InvalidateWindow();
                break;

            case HitCheckLaunchNow:
                _launchAfter = !_launchAfter;
                this.InvalidateWindow();
                break;

            case HitBtnBack:
                if (_currentStep == StepOptions && !_isInstalling)
                {
                    _currentStep = StepLanguage;
                    _hoveredId = HitNone;
                    _focusedId = _language == UiLanguage.Vietnamese ? HitRadioVi : HitRadioEn;
                    this.InvalidateWindow();
                }

                break;

            case HitBtnNext:
                if (_currentStep == StepLanguage)
                {
                    _currentStep = StepOptions;
                    _hoveredId = HitNone;
                    _focusedId = HitBtnNext;
                    this.InvalidateWindow();
                }
                else if (_currentStep == StepOptions)
                {
                    this.StartInstallation();
                }
                else if (_currentStep == StepFinish)
                {
                    if (_launchAfter)
                    {
                        _workflow.LaunchClient(_canonicalInstallDir);
                    }

                    _ = NativeMethods.DestroyWindow(hwnd);
                }

                break;

            case HitBtnCancel:
                this.HandleCloseRequest(hwnd);
                break;

            default:
                break;
        }
    }

    private void ShowReleasePopupMenu(nint hwnd)
    {
        IReadOnlyList<ReleaseEntry> items;
        lock (_stateLock)
        {
            items = _catalog;
        }

        if (_isLoadingCatalog || items.Count == 0)
        {
            return;
        }

        nint menu = NativeMethods.CreatePopupMenu();
        if (menu == 0)
        {
            return;
        }

        try
        {
            for (int i = 0; i < items.Count; i++)
            {
                uint flags = NativeMethods.MfString | (i == _selectedReleaseIndex ? NativeMethods.MfChecked : 0u);
                _ = NativeMethods.AppendMenuW(menu, flags, (nuint)(i + 1), items[i].FormatLabel(_language, isRecommended: i == 0));
            }

            SetupLayout layout = this.BuildLayout(hwnd);
            NativeMethods.POINT pt = new() { x = layout.ReleaseComboRect.left, y = layout.ReleaseComboRect.bottom + 2 };
            unsafe
            {
                _ = NativeMethods.ClientToScreen(hwnd, (nint)(&pt));
            }

            int chosen = NativeMethods.TrackPopupMenuEx(
                menu,
                NativeMethods.TpmReturnCmd | NativeMethods.TpmLeftAlign | NativeMethods.TpmTopAlign,
                pt.x,
                pt.y,
                hwnd,
                0);
            if (chosen >= 1 && chosen <= items.Count)
            {
                _selectedReleaseIndex = chosen - 1;
                this.InvalidateWindow();
            }
        }
        finally
        {
            _ = NativeMethods.DestroyMenu(menu);
        }
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Catalog errors are presented to the user.")]
    private void BeginLoadCatalog()
    {
        if (_isLoadingCatalog)
        {
            return;
        }

        _isLoadingCatalog = true;
        _catalogError = null;
        this.InvalidateWindow();

        _ = Task.Run(async () =>
        {
            try
            {
                IReadOnlyList<ReleaseEntry> items = await _workflow.FetchReleasesAsync(CancellationToken.None).ConfigureAwait(false);
                lock (_stateLock)
                {
                    _catalog = items;
                }

                if (_hwnd != 0)
                {
                    _ = NativeMethods.PostMessageW(_hwnd, WmAppCatalogLoaded, 0, 0);
                }
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                lock (_stateLock)
                {
                    _catalog = [];
                    _catalogError = LocalizedText.FormatError(ex, _language);
                }

                if (_hwnd != 0)
                {
                    _ = NativeMethods.PostMessageW(_hwnd, WmAppCatalogFailed, 0, 0);
                }
            }
        }, CancellationToken.None);
    }

    private void SelectDefaultReleaseIndex()
    {
        IReadOnlyList<ReleaseEntry> items;
        lock (_stateLock)
        {
            items = _catalog;
        }

        if (items.Count == 0)
        {
            _selectedReleaseIndex = 0;
            return;
        }

        if (!string.IsNullOrWhiteSpace(_initialArgs.TargetVersion))
        {
            string target = _initialArgs.TargetVersion.Trim().TrimStart('v', 'V');
            for (int i = 0; i < items.Count; i++)
            {
                if (string.Equals(items[i].Version, target, StringComparison.OrdinalIgnoreCase))
                {
                    _selectedReleaseIndex = i;
                    return;
                }
            }
        }

        _selectedReleaseIndex = Math.Clamp(_selectedReleaseIndex, 0, items.Count - 1);
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Installation errors are surfaced in the wizard.")]
    private void StartInstallation()
    {
        IReadOnlyList<ReleaseEntry> items;
        lock (_stateLock)
        {
            items = _catalog;
        }

        if (items.Count == 0)
        {
            return;
        }

        int idx = Math.Clamp(_selectedReleaseIndex, 0, items.Count - 1);
        InstallOptions options = new(
            _canonicalInstallDir,
            items[idx],
            _createDesktopShortcut,
            _createStartMenuShortcut);

        _isInstalling = true;
        _currentStep = StepInstalling;
        _hoveredId = HitNone;
        _pressedId = HitNone;
        _focusedId = HitBtnCancel;
        lock (_stateLock)
        {
            _installStage = DeploymentStage.Downloading;
            _installStatus = LocalizedText.Downloading(_language, options.Release.Version);
            _installDetail = string.Empty;
            _installProgress = 0.05;
            _installError = null;
        }

        this.InvalidateWindow();
        _installCts?.Cancel();
        _installCts?.Dispose();
        _installCts = new CancellationTokenSource();
        CancellationToken ct = _installCts.Token;

        Progress<DeploymentProgress> progress = new(update =>
        {
            lock (_stateLock)
            {
                _installStage = update.Stage;
                _installStatus = update.Status;
                _installDetail = update.Detail;
                _installProgress = Math.Clamp(update.Fraction, 0d, 1d);
            }

            if (_hwnd != 0)
            {
                _ = NativeMethods.PostMessageW(_hwnd, WmAppProgress, 0, 0);
            }
        });

        _ = Task.Run(async () =>
        {
            try
            {
                string installedVer = await _workflow
                    .InstallAsync(options, launchAfter: false, _language, progress, ct)
                    .ConfigureAwait(false);
                _installedVersion = installedVer;
                if (_hwnd != 0)
                {
                    _ = NativeMethods.PostMessageW(_hwnd, WmAppInstallFinished, 0, 0);
                }
            }
            catch (OperationCanceledException)
            {
                _exitCode = 1;
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                lock (_stateLock)
                {
                    _installError = LocalizedText.FormatError(ex, _language);
                }

                if (_hwnd != 0)
                {
                    _ = NativeMethods.PostMessageW(_hwnd, WmAppInstallFailed, 0, 0);
                }
            }
        }, CancellationToken.None);
    }

    private bool IsNextEnabled() => _currentStep switch
    {
        StepLanguage => true,
        StepOptions => !_isLoadingCatalog && _catalog.Count > 0,
        StepFinish => true,
        _ => false,
    };

    private void DestroyFonts()
    {
        DeleteFont(ref _titleFont);
        DeleteFont(ref _subtitleFont);
        DeleteFont(ref _bodyFont);
        DeleteFont(ref _boldFont);
        DeleteFont(ref _smallFont);
        DeleteFont(ref _monoFont);
        _fontDpi = 0;
    }

    private static void DeleteFont(ref nint font)
    {
        if (font != 0)
        {
            _ = NativeMethods.DeleteObject(font);
            font = 0;
        }
    }

    private void InvalidateWindow()
    {
        if (_hwnd != 0)
        {
            _ = NativeMethods.InvalidateRect(_hwnd, 0, bErase: 0);
        }
    }
}
