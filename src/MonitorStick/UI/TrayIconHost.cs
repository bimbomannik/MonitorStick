using System.Buffers.Binary;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using MonitorStick.Core;
using MonitorStick.Interop;

namespace MonitorStick.UI;

public sealed class TrayIconHost : IDisposable
{
    private const uint TrayIconId = 1;
    private const uint TrayCallbackMessage = 0x8000 + 0x101; // WM_APP + 0x101
    private const uint IconVersion = 0x00030000;

    private readonly AppStrings _strings;
    private readonly HwndSource _messageWindow;
    private readonly uint _taskbarCreatedMessage;
    private readonly IntPtr _hIcon;
    private readonly bool _ownsIcon;

    private List<Preset> _presets;
    private GammaRangeState _gammaRangeState;
    private bool _disposed;

    public event Action? TogglePanelRequested;
    public event Action<Preset>? PresetSelected;
    public event Action? ToggleExtendedRangeRequested;
    public event Action<AppLanguage>? LanguageSelected;
    public event Action? ExitRequested;

    public TrayIconHost(
        AppStrings strings,
        GammaRangeState initialGammaRangeState = GammaRangeState.Locked,
        IReadOnlyList<Preset>? initialPresets = null)
    {
        _strings = strings;
        _gammaRangeState = initialGammaRangeState;
        _presets = (initialPresets ?? BuiltInPresets.All).ToList();

        (_hIcon, _ownsIcon) = LoadTrayIcon();

        var parameters = new HwndSourceParameters("MonitorStick_TrayMessageWindow")
        {
            WindowStyle = 0,
            ExtendedWindowStyle = 0,
            Width = 0,
            Height = 0,
        };
        _messageWindow = new HwndSource(parameters);
        _messageWindow.AddHook(WndProc);

        _taskbarCreatedMessage = User32.RegisterWindowMessage("TaskbarCreated");
        _strings.LanguageChanged += OnLanguageChanged;

        AddTrayIcon();
    }

    public void UpdatePresets(IReadOnlyList<Preset> presets)
    {
        if (_disposed)
        {
            return;
        }

        ArgumentNullException.ThrowIfNull(presets);
        _presets = presets.ToList();
    }

    public void UpdateGammaRangeState(GammaRangeState state)
    {
        _gammaRangeState = state;
    }

    public void ShowInfoBalloon(string title, string text)
    {
        if (_disposed)
        {
            return;
        }

        Shell32.NOTIFYICONDATA data = CreateBaseNotifyIconData();
        data.uFlags = Shell32.NIF_INFO;
        data.szInfoTitle = Truncate(title, 63);
        data.szInfo = Truncate(text, 255);
        data.dwInfoFlags = Shell32.NIIF_INFO;
        data.uTimeoutOrVersion = 2500;
        Shell32.Shell_NotifyIcon(Shell32.NIM_MODIFY, ref data);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _strings.LanguageChanged -= OnLanguageChanged;

        Shell32.NOTIFYICONDATA data = CreateBaseNotifyIconData();
        Shell32.Shell_NotifyIcon(Shell32.NIM_DELETE, ref data);

        _messageWindow.RemoveHook(WndProc);
        _messageWindow.Dispose();

        if (_ownsIcon && _hIcon != IntPtr.Zero)
        {
            User32.DestroyIcon(_hIcon);
        }
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if ((uint)msg == TrayCallbackMessage)
        {
            uint mouseMsg = (uint)(lParam.ToInt64() & 0xFFFF);
            if (mouseMsg == User32.WM_LBUTTONUP)
            {
                handled = true;
                TogglePanelRequested?.Invoke();
            }
            else if (mouseMsg is User32.WM_RBUTTONUP or User32.WM_CONTEXTMENU)
            {
                handled = true;
                ShowContextMenu();
            }
        }
        else if (_taskbarCreatedMessage != 0 && (uint)msg == _taskbarCreatedMessage && !_disposed)
        {
            AddTrayIcon();
        }

        return IntPtr.Zero;
    }

    private void OnLanguageChanged(AppLanguage _)
    {
        if (_disposed)
        {
            return;
        }

        Shell32.NOTIFYICONDATA data = CreateBaseNotifyIconData();
        data.uFlags = Shell32.NIF_TIP;
        data.szTip = Truncate(_strings.TrayTooltip, 127);
        Shell32.Shell_NotifyIcon(Shell32.NIM_MODIFY, ref data);
    }

    private void AddTrayIcon()
    {
        Shell32.NOTIFYICONDATA data = CreateBaseNotifyIconData();
        data.uFlags = Shell32.NIF_MESSAGE | Shell32.NIF_ICON | Shell32.NIF_TIP;
        data.uCallbackMessage = TrayCallbackMessage;
        data.hIcon = _hIcon;
        data.szTip = Truncate(_strings.TrayTooltip, 127);
        Shell32.Shell_NotifyIcon(Shell32.NIM_ADD, ref data);
    }

    private Shell32.NOTIFYICONDATA CreateBaseNotifyIconData() =>
        new()
        {
            cbSize = (uint)Marshal.SizeOf<Shell32.NOTIFYICONDATA>(),
            hWnd = _messageWindow.Handle,
            uID = TrayIconId,
            szTip = string.Empty,
            szInfo = string.Empty,
            szInfoTitle = string.Empty,
        };

    private void ShowContextMenu()
    {
        if (_disposed)
        {
            return;
        }

        TrayMenuSnapshot model = TrayMenuModel.Build(_strings, _gammaRangeState, _presets);

        IntPtr hMenu = User32.CreatePopupMenu();
        IntPtr hLangMenu = IntPtr.Zero;
        if (hMenu == IntPtr.Zero)
        {
            return;
        }

        uint selectedCommand = 0;
        try
        {
            User32.AppendMenu(hMenu, User32.MF_STRING, (UIntPtr)TrayMenuModel.CmdOpen, model.OpenLabel);
            User32.SetMenuDefaultItem(hMenu, TrayMenuModel.CmdOpen, 0);

            User32.AppendMenu(hMenu, User32.MF_SEPARATOR, UIntPtr.Zero, null);

            foreach (TrayPresetMenuItem presetItem in model.Presets)
            {
                User32.AppendMenu(hMenu, User32.MF_STRING, (UIntPtr)presetItem.CommandId, presetItem.Label);
            }

            if (model.ShowPresetsSeparator)
            {
                User32.AppendMenu(hMenu, User32.MF_SEPARATOR, UIntPtr.Zero, null);
            }

            uint gammaFlags = User32.MF_STRING | (model.IsGammaRangeChecked ? User32.MF_CHECKED : 0);
            User32.AppendMenu(hMenu, gammaFlags, (UIntPtr)TrayMenuModel.CmdGammaRange, model.GammaRangeLabel);

            hLangMenu = User32.CreatePopupMenu();
            if (hLangMenu != IntPtr.Zero)
            {
                uint enFlags = User32.MF_STRING | (model.IsEnglishChecked ? User32.MF_CHECKED : 0);
                uint csFlags = User32.MF_STRING | (model.IsCzechChecked ? User32.MF_CHECKED : 0);
                User32.AppendMenu(hLangMenu, enFlags, (UIntPtr)TrayMenuModel.CmdLangEnglish, "English");
                User32.AppendMenu(hLangMenu, csFlags, (UIntPtr)TrayMenuModel.CmdLangCzech, "Čeština");
                if (!User32.AppendMenu(hMenu, User32.MF_POPUP, (UIntPtr)(ulong)hLangMenu.ToInt64(), model.LanguageMenuLabel))
                {
                    User32.DestroyMenu(hLangMenu);
                }
            }

            User32.AppendMenu(hMenu, User32.MF_STRING, (UIntPtr)TrayMenuModel.CmdExit, model.ExitLabel);

            User32.GetCursorPos(out User32.POINT cursor);
            User32.SetForegroundWindow(_messageWindow.Handle);
            selectedCommand = User32.TrackPopupMenuEx(
                hMenu,
                User32.TPM_RIGHTBUTTON | User32.TPM_NONOTIFY | User32.TPM_RETURNCMD,
                cursor.X,
                cursor.Y,
                _messageWindow.Handle,
                IntPtr.Zero);
            User32.PostMessage(_messageWindow.Handle, User32.WM_NULL, IntPtr.Zero, IntPtr.Zero);
        }
        finally
        {
            // DestroyMenu destroys attached submenus; only destroy hLangMenu manually if unattached.
            User32.DestroyMenu(hMenu);
        }

        HandleMenuCommand(selectedCommand, model.Presets);
    }

    private void HandleMenuCommand(uint commandId, IReadOnlyList<TrayPresetMenuItem> presets)
    {
        switch (commandId)
        {
            case 0:
                return;
            case TrayMenuModel.CmdOpen:
                TogglePanelRequested?.Invoke();
                return;
            case TrayMenuModel.CmdGammaRange:
                ToggleExtendedRangeRequested?.Invoke();
                return;
            case TrayMenuModel.CmdLangEnglish:
                LanguageSelected?.Invoke(AppLanguage.English);
                return;
            case TrayMenuModel.CmdLangCzech:
                LanguageSelected?.Invoke(AppLanguage.Czech);
                return;
            case TrayMenuModel.CmdExit:
                ExitRequested?.Invoke();
                return;
            default:
                if (TrayMenuModel.TryGetPresetIndex(commandId, presets.Count, out int index))
                {
                    PresetSelected?.Invoke(presets[index].Preset);
                }
                return;
        }
    }

    private static (IntPtr Handle, bool OwnsHandle) LoadTrayIcon()
    {
        int targetWidth = User32.GetSystemMetrics(User32.SM_CXSMICON);
        int targetHeight = User32.GetSystemMetrics(User32.SM_CYSMICON);
        if (targetWidth <= 0)
        {
            targetWidth = 16;
        }

        if (targetHeight <= 0)
        {
            targetHeight = 16;
        }

        using Stream? stream = typeof(TrayIconHost).Assembly
            .GetManifestResourceStream("MonitorStick.Assets.MonitorStick.ico");

        if (stream is not null)
        {
            using var memory = new MemoryStream();
            stream.CopyTo(memory);
            byte[] icoBytes = memory.ToArray();

            if (TrySelectBestIconEntry(icoBytes, targetWidth, out int offset, out int size))
            {
                GCHandle handle = GCHandle.Alloc(icoBytes, GCHandleType.Pinned);
                try
                {
                    IntPtr dataPtr = IntPtr.Add(handle.AddrOfPinnedObject(), offset);
                    IntPtr hIcon = User32.CreateIconFromResourceEx(
                        dataPtr,
                        (uint)size,
                        fIcon: true,
                        IconVersion,
                        targetWidth,
                        targetHeight,
                        flags: 0);

                    if (hIcon != IntPtr.Zero)
                    {
                        return (hIcon, true);
                    }
                }
                finally
                {
                    handle.Free();
                }
            }
        }

        return (User32.LoadIcon(IntPtr.Zero, new IntPtr(User32.IDI_APPLICATION)), false);
    }

    private static bool TrySelectBestIconEntry(byte[] icoBytes, int targetWidth, out int offset, out int size)
    {
        offset = 0;
        size = 0;

        if (icoBytes.Length < 6)
        {
            return false;
        }

        ushort reserved = BinaryPrimitives.ReadUInt16LittleEndian(icoBytes.AsSpan(0, 2));
        ushort type = BinaryPrimitives.ReadUInt16LittleEndian(icoBytes.AsSpan(2, 2));
        ushort count = BinaryPrimitives.ReadUInt16LittleEndian(icoBytes.AsSpan(4, 2));
        if (reserved != 0 || type != 1 || count == 0 || icoBytes.Length < 6 + count * 16)
        {
            return false;
        }

        bool found = false;
        int bestScore = int.MaxValue;
        int bestOffset = 0;
        int bestSize = 0;

        for (int i = 0; i < count; i++)
        {
            int entryPos = 6 + i * 16;
            int width = icoBytes[entryPos] == 0 ? 256 : icoBytes[entryPos];
            uint bytesInRes = BinaryPrimitives.ReadUInt32LittleEndian(icoBytes.AsSpan(entryPos + 8, 4));
            uint imageOffset = BinaryPrimitives.ReadUInt32LittleEndian(icoBytes.AsSpan(entryPos + 12, 4));

            if (bytesInRes == 0 || imageOffset > (uint)icoBytes.Length || bytesInRes > (uint)(icoBytes.Length - (int)imageOffset))
            {
                continue;
            }

            // Prefer exact match, then smallest size >= targetWidth, then largest size < targetWidth.
            int score = width >= targetWidth
                ? width - targetWidth
                : 1000 + (targetWidth - width);

            if (!found || score < bestScore)
            {
                found = true;
                bestScore = score;
                bestOffset = (int)imageOffset;
                bestSize = (int)bytesInRes;
            }
        }

        if (!found)
        {
            return false;
        }

        offset = bestOffset;
        size = bestSize;
        return true;
    }

    private static string Truncate(string value, int maxLength)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        return value.Length <= maxLength ? value : value[..maxLength];
    }
}
