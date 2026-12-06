using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Interop;
using System.Windows.Threading;
using ClipboardHistory.Models;
using ClipboardHistory.Services;
using ClipboardHistory.Windows;
using Microsoft.Win32;

namespace ClipboardHistory;

public partial class App : System.Windows.Application
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValueName = "ClipboardHistory";

    private Mutex _mutex;
    private HwndSource _msgSource;
    private NotifyIcon _trayIcon;
    private ToolStripMenuItem _miPopup;
    private ToolStripMenuItem _miPause;
    private ToolStripMenuItem _miAuto;
    private DispatcherTimer _expireTimer;

    private string _lastText;
    private DateTime _imgSuppressUntil = DateTime.MinValue;
    private bool _balloonShown;
    private bool _hotkeyRegistered;

    public AppConfig Config { get; private set; }
    public StorageService Storage { get; private set; }
    public bool IsPaused { get; private set; }
    public bool HotkeyOk => _hotkeyRegistered;

    public List<ClipItem> Favorites { get; private set; } = new();
    public HashSet<string> FavoriteKeys { get; private set; } = new();

    public MainWindow MainWin { get; private set; }
    public PopupWindow PopupWin { get; private set; }
    public SettingsWindow SettingsWin { get; private set; }

    public event Action<ClipItem> ClipAdded;
    public event Action DataReset;
    public event Action PauseStateChanged;
    public event Action HotkeyStateChanged;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        bool hidden = e.Args.Any(a => a.Equals("-Hidden", StringComparison.OrdinalIgnoreCase));
        _mutex = new Mutex(true, @"Local\ClipboardHistoryApp_v1", out bool createdNew);
        if (!createdNew)
        {
            if (!hidden)
                System.Windows.MessageBox.Show(
                    "Clipboard History is already running. Look for its icon in the system tray.",
                    "Clipboard History", MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        DispatcherUnhandledException += (_, ex) =>
        {
            Logger.Log("Unhandled UI error: " + ex.Exception);
            ex.Handled = true;
        };

        Config = AppConfig.Load();
        Storage = new StorageService();
        if (!Storage.EnsureFolder())
        {
            System.Windows.MessageBox.Show(
                $"Cannot create the history folder:\n{Storage.Folder}\n\nDelete {AppConfig.FolderFile} to reset to default.",
                "Clipboard History", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown();
            return;
        }

        ThemeService.Apply(Config.Theme, Config.PopupAccent);
        RefreshFavorites();
        Storage.InvokeAutoExpire(Config.AutoExpireDays);

        try
        {
            if (System.Windows.Forms.Clipboard.ContainsText())
                _lastText = System.Windows.Forms.Clipboard.GetText();
        }
        catch { }

        InitHiddenMessageWindow();
        InitTrayIcon();

        _expireTimer = new DispatcherTimer { Interval = TimeSpan.FromHours(1) };
        _expireTimer.Tick += (_, _) =>
        {
            if (Storage.InvokeAutoExpire(Config.AutoExpireDays) > 0)
                DataReset?.Invoke();
        };
        _expireTimer.Start();

        PopupWin = new PopupWindow(this);
        MainWin = new MainWindow(this);

        ApplyHotkey();
        if (Config.HotkeyEnabled && !_hotkeyRegistered)
        {
            _trayIcon.ShowBalloonTip(5000, "Clipboard History",
                $"Shortcut {FormatHotkey(Config.HotkeyMods, Config.HotkeyVk)} is in use by another app. Change it in Settings.",
                ToolTipIcon.Warning);
        }

        if (TestAutoStart()) SetAutoStart(true);

        if (!hidden) MainWin.Show();
        SoundService.Play(UiSound.Startup, Config);
    }

    private void InitHiddenMessageWindow()
    {
        var p = new HwndSourceParameters("ClipboardHistoryMsgHost")
        {
            Width = 0, Height = 0,
            WindowStyle = 0
        };
        _msgSource = new HwndSource(p);
        _msgSource.AddHook(WndProc);
        NativeHelper.AddClipboardFormatListener(_msgSource.Handle);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == NativeHelper.WM_CLIPBOARDUPDATE)
        {
            OnClipboardChanged();
            handled = true;
        }
        else if (msg == NativeHelper.WM_HOTKEY && wParam.ToInt32() == NativeHelper.HOTKEY_ID)
        {
            TogglePopup();
            handled = true;
        }
        return IntPtr.Zero;
    }

    private async void OnClipboardChanged()
    {
        try
        {
            if (IsPaused || IsBlockedApp()) return;

            string clip = null;
            Bitmap img = null;
            bool hasText = false;

            for (int n = 0; n < 5; n++)
            {
                try
                {
                    var doObj = System.Windows.Forms.Clipboard.GetDataObject();
                    if (Config.RespectPrivate && doObj != null &&
                        doObj.GetDataPresent("ExcludeClipboardContentFromMonitorProcessing"))
                        return;

                    hasText = System.Windows.Forms.Clipboard.ContainsText();
                    if (hasText) clip = System.Windows.Forms.Clipboard.GetText();

                    bool hasImg = System.Windows.Forms.Clipboard.ContainsImage();
                    if (hasImg && Config.ImageCapture && DateTime.Now >= _imgSuppressUntil &&
                        (!hasText || Config.ImageMode != "text"))
                    {
                        var rawImg = System.Windows.Forms.Clipboard.GetImage();
                        if (rawImg != null)
                        {
                            img = new Bitmap(rawImg);
                            rawImg.Dispose();
                        }
                    }
                    break;
                }
                catch { Thread.Sleep(60); }
            }

            bool textOk = !string.IsNullOrWhiteSpace(clip) && clip.Trim().Length >= Config.MinLength;
            if (textOk && clip.Length > Config.MaxLength)
                clip = clip[..Config.MaxLength] + "\r\n[...truncated...]";

            if (img != null)
            {
                string pair = (textOk && Config.ImageMode == "pair") ? clip : null;
                var res = await Storage.SaveImageAsync(img, pair, Config.ImageMaxMB);
                if (res.ok)
                {
                    var item = new ClipItem
                    {
                        Src = "D",
                        Day = res.when.ToString("yyyy-MM-dd"),
                        Time = res.when.ToString("HH:mm:ss"),
                        Text = res.text,
                        Idx = -1
                    };
                    ClipAdded?.Invoke(item);
                }
                else if (res.err != null && res.err.StartsWith("SIZE_LIMIT:", StringComparison.Ordinal))
                {
                    Logger.Log($"Skipped image ({res.err[11..]} MB > {Config.ImageMaxMB} MB limit).");
                }
                else if (res.err != null)
                {
                    Logger.Log("Image save failed: " + res.err);
                }
                return;
            }

            if (!textOk || clip == _lastText) return;
            _lastText = clip;

            var when = Storage.SaveClip(clip);
            var textItem = new ClipItem
            {
                Src = "D",
                Day = when.ToString("yyyy-MM-dd"),
                Time = when.ToString("HH:mm:ss"),
                Text = StorageService.ProtectText(clip),
                Idx = -1
            };
            ClipAdded?.Invoke(textItem);
        }
        catch (Exception ex)
        {
            Logger.Log("Could not save clip: " + ex);
        }
    }

    private bool IsBlockedApp()
    {
        if (string.IsNullOrWhiteSpace(Config.AppBlocklist)) return false;
        var proc = NativeHelper.GetForegroundProcessName();
        if (string.IsNullOrWhiteSpace(proc)) return false;
        foreach (var raw in Config.AppBlocklist.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var name = raw.Trim();
            if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) name = name[..^4];
            if (name.Equals(proc, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    public void PutClipOnClipboard(string text)
    {
        var imgPath = Storage.GetImagePath(text);
        if (imgPath != null)
        {
            if (!System.IO.File.Exists(imgPath)) throw new System.IO.FileNotFoundException("The image file is missing.");
            _imgSuppressUntil = DateTime.Now.AddSeconds(2);
            using var img = Image.FromFile(imgPath);
            using var bmp = new Bitmap(img);
            var doObj = new System.Windows.Forms.DataObject(System.Windows.Forms.DataFormats.Bitmap, bmp);
            var pair = StorageService.GetImagePairText(text);
            if (!string.IsNullOrEmpty(pair))
                doObj.SetData(System.Windows.Forms.DataFormats.UnicodeText, pair);
            System.Windows.Forms.Clipboard.SetDataObject(doObj, true, 10, 100);
        }
        else
        {
            _lastText = text;
            System.Windows.Forms.Clipboard.SetDataObject(text, true, 5, 100);
        }
    }

    public void RefreshFavorites()
    {
        Favorites = Storage.ReadFavs();
        FavoriteKeys = new HashSet<string>(Favorites.Select(f => f.ClipKey));
    }

    public void TogglePause()
    {
        IsPaused = !IsPaused;
        _miPause.Checked = IsPaused;
        _trayIcon.Text = IsPaused ? "Clipboard History - paused" : "Clipboard History - recording";
        PauseStateChanged?.Invoke();
    }

    public void ShowMainWindow(string searchFilter = null)
    {
        if (!MainWin.IsVisible) MainWin.Show();
        if (MainWin.WindowState == WindowState.Minimized) MainWin.WindowState = WindowState.Normal;
        MainWin.Activate();
        if (!string.IsNullOrEmpty(searchFilter)) MainWin.ApplySearchFromPopup(searchFilter);
    }

    public void HideMainWindowToTray()
    {
        MainWin.Hide();
        if (Config.ShowBalloon && !_balloonShown)
        {
            _balloonShown = true;
            _trayIcon.ShowBalloonTip(2500, "Clipboard History",
                "Still recording in the tray. Right-click the icon to exit.", ToolTipIcon.Info);
        }
    }

    public void TogglePopup() => PopupWin.TogglePopup();

    public void ShowSettings()
    {
        if (SettingsWin == null || !SettingsWin.IsLoaded)
            SettingsWin = new SettingsWindow(this);
        SettingsWin.RefreshFromConfig();
        if (!SettingsWin.IsVisible) SettingsWin.Show();
        if (SettingsWin.WindowState == WindowState.Minimized) SettingsWin.WindowState = WindowState.Normal;
        SettingsWin.Activate();
    }

    public void NotifyDataReset() => DataReset?.Invoke();

    public bool ApplyHotkey()
    {
        if (_msgSource == null) return false;
        NativeHelper.UnregisterHotKey(_msgSource.Handle, NativeHelper.HOTKEY_ID);
        if (!Config.HotkeyEnabled || Config.HotkeyVk == 0)
        {
            _hotkeyRegistered = false;
            UpdateHotkeyMenu();
            HotkeyStateChanged?.Invoke();
            return true;
        }
        _hotkeyRegistered = NativeHelper.RegisterHotKey(
            _msgSource.Handle, NativeHelper.HOTKEY_ID,
            (uint)Config.HotkeyMods | 0x4000, (uint)Config.HotkeyVk);
        UpdateHotkeyMenu();
        HotkeyStateChanged?.Invoke();
        return _hotkeyRegistered;
    }

    public void ClearHotkey()
    {
        if (_msgSource != null) NativeHelper.UnregisterHotKey(_msgSource.Handle, NativeHelper.HOTKEY_ID);
    }

    public bool TrySetHotkey(int mods, int vk)
    {
        int oldM = Config.HotkeyMods, oldV = Config.HotkeyVk;
        if (Config.HotkeyEnabled)
        {
            NativeHelper.UnregisterHotKey(_msgSource.Handle, NativeHelper.HOTKEY_ID);
            bool ok = NativeHelper.RegisterHotKey(_msgSource.Handle, NativeHelper.HOTKEY_ID, (uint)mods | 0x4000, (uint)vk);
            if (!ok)
            {
                NativeHelper.RegisterHotKey(_msgSource.Handle, NativeHelper.HOTKEY_ID, (uint)oldM | 0x4000, (uint)oldV);
                return false;
            }
            _hotkeyRegistered = true;
        }
        Config.HotkeyMods = mods;
        Config.HotkeyVk = vk;
        Config.Save();
        UpdateHotkeyMenu();
        HotkeyStateChanged?.Invoke();
        return true;
    }

    public static string FormatHotkey(int mods, int vk)
    {
        var list = new List<string>();
        if ((mods & 2) != 0) list.Add("Ctrl");
        if ((mods & 1) != 0) list.Add("Alt");
        if ((mods & 4) != 0) list.Add("Shift");
        if ((mods & 8) != 0) list.Add("Win");
        var key = ((Keys)vk).ToString();
        if (key.Length == 2 && key[0] == 'D' && char.IsDigit(key[1])) key = key[1].ToString();
        list.Add(key);
        return string.Join(" + ", list);
    }

    private void UpdateHotkeyMenu()
    {
        if (_miPopup == null) return;
        _miPopup.Text = (Config.HotkeyEnabled && _hotkeyRegistered)
            ? $"Quick popup      {FormatHotkey(Config.HotkeyMods, Config.HotkeyVk)}"
            : "Quick popup";
    }

    public static bool TestAutoStart()
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(RunKeyPath, false);
            return k?.GetValue(RunValueName) != null;
        }
        catch { return false; }
    }

    public static void SetAutoStart(bool enabled)
    {
        try
        {
            using var k = Registry.CurrentUser.CreateSubKey(RunKeyPath);
            if (enabled)
            {
                var exe = Process.GetCurrentProcess().MainModule?.FileName ?? "";
                k.SetValue(RunValueName, $"\"{exe}\" -Hidden", RegistryValueKind.String);
            }
            else
            {
                k.DeleteValue(RunValueName, false);
            }
        }
        catch (Exception ex) { Logger.Log("Start with Windows failed: " + ex.Message); }
    }

    private void InitTrayIcon()
    {
        _trayIcon = new NotifyIcon
        {
            Icon = CreateTrayIcon(),
            Text = "Clipboard History - recording",
            Visible = true
        };

        var menu = new ContextMenuStrip();
        var miOpen = new ToolStripMenuItem("Open Clipboard History") { Font = new Font("Segoe UI", 9, System.Drawing.FontStyle.Bold) };
        miOpen.Click += (_, _) => ShowMainWindow();

        _miPopup = new ToolStripMenuItem("Quick popup");
        _miPopup.Click += (_, _) => TogglePopup();

        var miSettings = new ToolStripMenuItem("Settings...");
        miSettings.Click += (_, _) => ShowSettings();

        _miPause = new ToolStripMenuItem("Pause recording") { CheckOnClick = true };
        _miPause.Click += (_, _) =>
        {
            IsPaused = _miPause.Checked;
            _trayIcon.Text = IsPaused ? "Clipboard History - paused" : "Clipboard History - recording";
            PauseStateChanged?.Invoke();
        };

        var miClear5 = new ToolStripMenuItem("Clear last 5 minutes");
        miClear5.Click += (_, _) =>
        {
            int n = Storage.ClearRecentClips(5);
            DataReset?.Invoke();
            _trayIcon.ShowBalloonTip(3000, "Clipboard History", $"Removed {n} clip(s) from the last 5 minutes.", ToolTipIcon.Info);
        };

        _miAuto = new ToolStripMenuItem("Start with Windows") { CheckOnClick = true, Checked = TestAutoStart() };
        _miAuto.Click += (_, _) =>
        {
            SetAutoStart(_miAuto.Checked);
            _miAuto.Checked = TestAutoStart();
        };

        var miFolder = new ToolStripMenuItem("Open history folder");
        miFolder.Click += (_, _) =>
        {
            if (Storage.EnsureFolder()) Process.Start(new ProcessStartInfo("explorer.exe", $"\"{Storage.Folder}\"") { UseShellExecute = true });
        };

        var miExit = new ToolStripMenuItem("Exit");
        miExit.Click += (_, _) => ExitApp();

        menu.Items.AddRange(new ToolStripItem[]
        {
            miOpen, _miPopup, miSettings,
            new ToolStripSeparator(),
            _miPause, miClear5, _miAuto, miFolder,
            new ToolStripSeparator(),
            miExit
        });

        _trayIcon.ContextMenuStrip = menu;
        _trayIcon.MouseClick += (_, ev) => { if (ev.Button == MouseButtons.Left) ShowMainWindow(); };
    }

    private static Icon CreateTrayIcon()
    {
        using var bmp = new Bitmap(32, 32);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);
        using var fill = new SolidBrush(Color.FromArgb(22, 25, 32));
        using var pen = new Pen(Color.FromArgb(56, 189, 248), 2.2f);
        using var clip = new SolidBrush(Color.FromArgb(56, 189, 248));
        g.FillRectangle(fill, 5, 6, 22, 23);
        g.DrawRectangle(pen, 5, 6, 22, 23);
        g.FillRectangle(clip, 11, 3, 10, 5);
        g.DrawLine(pen, 10, 15, 22, 15);
        g.DrawLine(pen, 10, 20, 22, 20);
        g.DrawLine(pen, 10, 25, 17, 25);
        return Icon.FromHandle(bmp.GetHicon());
    }

    public void ExitApp()
    {
        _expireTimer?.Stop();
        if (_msgSource != null)
        {
            NativeHelper.RemoveClipboardFormatListener(_msgSource.Handle);
            NativeHelper.UnregisterHotKey(_msgSource.Handle, NativeHelper.HOTKEY_ID);
            _msgSource.Dispose();
        }
        if (_trayIcon != null)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
        }
        try { _mutex?.ReleaseMutex(); } catch { }
        Shutdown();
    }
}
