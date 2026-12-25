using System.Diagnostics;
using System.Drawing;
using Microsoft.Win32;

namespace PhantomScreenGuard;

internal sealed class TrayAppContext : ApplicationContext
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValueName = "PhantomScreenGuard";

    private readonly NotifyIcon _tray;
    private readonly MessageWindow _messageWindow;
    private readonly System.Windows.Forms.Timer _timer;
    private readonly GuardEngine _engine;
    private readonly SoundKeeper _soundKeeper;
    private IntPtr _iconHandle;
    private bool _paused;

    public TrayAppContext()
    {
        _messageWindow = new MessageWindow();
        _messageWindow.WndMessage += OnWindowMessage;
        _engine = new GuardEngine(_messageWindow.Handle);
        _soundKeeper = new SoundKeeper();
        SystemEvents.PowerModeChanged += OnPowerModeChanged;

        if (AppSettings.Current.KeepAudioAlive)
            _soundKeeper.Start();

        _tray = new NotifyIcon
        {
            Text = L10n.Get("TrayText"),
            Visible = true
        };
        SetTrayIcon();
        RebuildMenu();
        _tray.DoubleClick += (_, _) => TogglePause();

        _timer = new System.Windows.Forms.Timer { Interval = AppSettings.Current.PollMs };
        _timer.Tick += (_, _) => Tick();
        _timer.Start();

        if (!Win32.RegisterHotKey(_messageWindow.Handle, Win32.HOTKEY_ID,
                Win32.MOD_CONTROL | Win32.MOD_ALT | Win32.MOD_SHIFT, Win32.VK_C))
        {
            Logger.Log(L10n.Get("HotkeyFailed"));
        }

        Tick();
    }

    private void Tick()
    {
        _soundKeeper.EnsureRunning();

        if (_paused || !AppSettings.Current.Enabled)
            return;

        _engine.ApplyOnce();
    }

    private void TogglePause()
    {
        _paused = !_paused;

        if (_paused)
            _engine.ReleaseCursor();
        else
            _engine.ApplyOnce();

        SetTrayIcon();
        RebuildMenu();
        ShowBalloon(_paused ? L10n.Get("BalloonPaused") : L10n.Get("BalloonResumed"));
    }

    private void RebuildMenu()
    {
        var old = _tray.ContextMenuStrip;
        var menu = new ContextMenuStrip();
        var settings = AppSettings.Current;

        menu.Items.Add(new ToolStripMenuItem(
            _paused ? L10n.Get("Resume") : L10n.Get("Pause"),
            null,
            (_, _) => TogglePause()));

        menu.Items.Add(new ToolStripMenuItem(L10n.Get("EnableGuard"), null, (_, _) =>
        {
            settings.Enabled = !settings.Enabled;
            AppSettings.Save();
            if (!settings.Enabled)
                _engine.ReleaseCursor();
            else
                _engine.ApplyOnce();
            SetTrayIcon();
            RebuildMenu();
        }) { Checked = settings.Enabled });

        menu.Items.Add(new ToolStripSeparator());

        var target = new ToolStripMenuItem(L10n.Get("PhantomTarget"));
        var monitors = MonitorHelper.Enum();

        foreach (var monitor in monitors)
        {
            bool selected = string.Equals(settings.PhantomDevice, monitor.DeviceName, StringComparison.OrdinalIgnoreCase);
            var item = new ToolStripMenuItem(monitor.ToString(), null, (_, _) =>
            {
                settings.PhantomDevice = monitor.DeviceName;
                AppSettings.Save();
                _engine.ApplyOnce();
                RebuildMenu();
            })
            {
                Checked = selected,
                Enabled = !monitor.IsPrimary
            };
            target.DropDownItems.Add(item);
        }

        target.DropDownItems.Add(new ToolStripSeparator());
        target.DropDownItems.Add(new ToolStripMenuItem(L10n.Get("AutoSecondary"), null, (_, _) =>
        {
            settings.PhantomDevice = "";
            AppSettings.Save();
            _engine.ApplyOnce();
            RebuildMenu();
        })
        {
            Checked = string.IsNullOrWhiteSpace(settings.PhantomDevice)
        });

        menu.Items.Add(target);

        menu.Items.Add(new ToolStripMenuItem(L10n.Get("ConfineCursor"), null, (_, _) =>
        {
            settings.ConfineCursor = !settings.ConfineCursor;
            AppSettings.Save();
            if (!settings.ConfineCursor)
                _engine.ReleaseCursor();
            RebuildMenu();
        }) { Checked = settings.ConfineCursor });

        menu.Items.Add(new ToolStripMenuItem(L10n.Get("RescueWindows"), null, (_, _) =>
        {
            settings.RescueWindows = !settings.RescueWindows;
            AppSettings.Save();
            RebuildMenu();
        }) { Checked = settings.RescueWindows });

        menu.Items.Add(new ToolStripSeparator());

        menu.Items.Add(new ToolStripMenuItem(L10n.Get("KeepAudioAlive", _soundKeeper.Status), null, (_, _) =>
        {
            settings.KeepAudioAlive = !settings.KeepAudioAlive;
            AppSettings.Save();

            if (settings.KeepAudioAlive)
                _soundKeeper.Start();
            else
                _soundKeeper.Stop();

            RebuildMenu();
            ShowBalloon(settings.KeepAudioAlive ? L10n.Get("BalloonAudioOn") : L10n.Get("BalloonAudioOff"));
        }) { Checked = settings.KeepAudioAlive });

        var audioTarget = new ToolStripMenuItem(L10n.Get("AudioDevices"));
        audioTarget.DropDownItems.Add(new ToolStripMenuItem(L10n.Get("SystemDefault"), null, (_, _) =>
        {
            settings.SoundDeviceId = "";
            AppSettings.Save();
            _soundKeeper.Restart();
            RebuildMenu();
        })
        {
            Checked = string.IsNullOrWhiteSpace(settings.SoundDeviceId)
        });

        foreach (var device in SoundKeeper.EnumerateDevices())
        {
            string deviceId = device.Id;
            audioTarget.DropDownItems.Add(new ToolStripMenuItem(device.ToString(), null, (_, _) =>
            {
                settings.SoundDeviceId = deviceId;
                AppSettings.Save();
                _soundKeeper.Restart();
                RebuildMenu();
            })
            {
                Checked = string.Equals(settings.SoundDeviceId, deviceId, StringComparison.OrdinalIgnoreCase)
            });
        }

        menu.Items.Add(audioTarget);

        menu.Items.Add(new ToolStripMenuItem(L10n.Get("RescueNow"), null, (_, _) => _engine.ApplyOnce()));

        menu.Items.Add(new ToolStripSeparator());

        menu.Items.Add(new ToolStripMenuItem(L10n.Get("RunAtLogin"), null, (_, _) =>
        {
            SetRunAtLogin(!IsRunAtLogin());
            RebuildMenu();
        }) { Checked = IsRunAtLogin() });

        var language = new ToolStripMenuItem(L10n.Get("Language"));
        language.DropDownItems.Add(new ToolStripMenuItem(L10n.Get("LanguageAuto"), null, (_, _) => SetLanguage(L10n.Auto))
        {
            Checked = L10n.IsAuto(settings.Language)
        });
        language.DropDownItems.Add(new ToolStripMenuItem(L10n.Get("LanguageZh"), null, (_, _) => SetLanguage(L10n.ZhCN))
        {
            Checked = string.Equals(settings.Language, L10n.ZhCN, StringComparison.OrdinalIgnoreCase)
        });
        language.DropDownItems.Add(new ToolStripMenuItem(L10n.Get("LanguageEn"), null, (_, _) => SetLanguage(L10n.EnUS))
        {
            Checked = string.Equals(settings.Language, L10n.EnUS, StringComparison.OrdinalIgnoreCase)
        });
        menu.Items.Add(language);

        menu.Items.Add(new ToolStripMenuItem(L10n.Get("OpenLog"), null, (_, _) => OpenLog()));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem(L10n.Get("Exit"), null, (_, _) => Exit()));

        _tray.ContextMenuStrip = menu;
        old?.Dispose();
    }

    private void SetLanguage(string code)
    {
        AppSettings.Current.Language = code;
        AppSettings.Save();
        L10n.Initialize(code);
        _tray.Text = L10n.Get("TrayText");
        RebuildMenu();
    }

    private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume)
            _soundKeeper.OnSystemResume();
    }

    private void OnWindowMessage(int msg, IntPtr wParam)
    {
        if (msg == Win32.WM_HOTKEY && wParam.ToInt32() == Win32.HOTKEY_ID)
        {
            TogglePause();
            return;
        }

        if (msg == Win32.WM_DISPLAYCHANGE)
        {
            Logger.Log(L10n.Get("DisplayChanged"));
            RebuildMenu();
            _engine.ApplyOnce();
        }
    }

    private void SetTrayIcon()
    {
        Icon icon = IconFactory.Create(!_paused && AppSettings.Current.Enabled);

        if (_iconHandle != IntPtr.Zero)
            Win32.DestroyIcon(_iconHandle);

        _iconHandle = icon.Handle;
        _tray.Icon = icon;
    }

    private void ShowBalloon(string text)
    {
        _tray.ShowBalloonTip(1500, L10n.Get("BalloonTitle"), text, ToolTipIcon.Info);
    }

    private static bool IsRunAtLogin()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false);
            return !string.IsNullOrWhiteSpace(key?.GetValue(RunValueName) as string);
        }
        catch
        {
            return false;
        }
    }

    private static void SetRunAtLogin(bool enable)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true)
                            ?? Registry.CurrentUser.CreateSubKey(RunKeyPath);

            if (key == null)
                return;

            if (enable)
                key.SetValue(RunValueName, $"\"{Application.ExecutablePath}\"");
            else
                key.DeleteValue(RunValueName, false);
        }
        catch (Exception ex)
        {
            Logger.Log(L10n.Get("RunAtLoginFailed") + ex.Message);
        }
    }

    private static void OpenLog()
    {
        string path = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PhantomScreenGuard",
            "guard.log");

        if (!File.Exists(path))
        {
            MessageBox.Show(L10n.Get("LogNotFound"), L10n.Get("BalloonTitle"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show(L10n.Get("OpenLogFailed") + ex.Message, L10n.Get("BalloonTitle"), MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void Exit()
    {
        _timer.Stop();
        Win32.UnregisterHotKey(_messageWindow.Handle, Win32.HOTKEY_ID);
        _engine.ReleaseCursor();
        _soundKeeper.Dispose();
        _tray.Visible = false;
        _messageWindow.Close();

        if (_iconHandle != IntPtr.Zero)
            Win32.DestroyIcon(_iconHandle);

        ExitThread();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            SystemEvents.PowerModeChanged -= OnPowerModeChanged;
            _timer.Dispose();
            _soundKeeper.Dispose();
            _tray.ContextMenuStrip?.Dispose();
            _tray.Dispose();
            _messageWindow.Close();
        }

        base.Dispose(disposing);
    }

    private sealed class MessageWindow : NativeWindow
    {
        public event Action<int, IntPtr> WndMessage;

        public MessageWindow()
        {
            var cp = new CreateParams
            {
                Caption = "PhantomScreenGuardMessageWindow",
                Parent = new IntPtr(-3),
                Style = 0,
                ExStyle = 0
            };
            CreateHandle(cp);
        }

        protected override void WndProc(ref Message m)
        {
            WndMessage?.Invoke(m.Msg, m.WParam);
            base.WndProc(ref m);
        }

        public void Close()
        {
            if (Handle != IntPtr.Zero)
                DestroyHandle();
        }
    }
}

internal static class IconFactory
{
    public static Icon Create(bool active)
    {
        using var bmp = new Bitmap(32, 32);
        using var g = Graphics.FromImage(bmp);

        g.Clear(Color.Transparent);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

        Color fill = active ? Color.FromArgb(30, 150, 95) : Color.FromArgb(135, 135, 135);
        using var brush = new SolidBrush(fill);
        g.FillEllipse(brush, 2, 2, 28, 28);

        using var font = new Font("Segoe UI", 15, FontStyle.Bold, GraphicsUnit.Pixel);
        using var format = new StringFormat
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center
        };
        g.DrawString("P", font, Brushes.White, new RectangleF(2, 2, 28, 28), format);

        return Icon.FromHandle(bmp.GetHicon());
    }
}
