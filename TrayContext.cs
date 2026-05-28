using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Reflection;

namespace UnityFocusKeeper;

internal sealed class TrayContext : ApplicationContext
{
    private const string AppName = "UnityFocusKeeper";

    private static readonly MethodInfo? ShowContextMenuMethod =
        typeof(NotifyIcon).GetMethod("ShowContextMenu",
            BindingFlags.Instance | BindingFlags.NonPublic);

    private static readonly string AppVersion =
        Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.0.0";

    private readonly NotifyIcon _trayIcon;
    private readonly System.Windows.Forms.Timer _timer;
    private readonly FocusKeeperConfig _config;

    private readonly ToolStripMenuItem _enableItem;
    private readonly ToolStripMenuItem _targetItem;
    private readonly ToolStripMenuItem _selectItem;

    private readonly Icon _fallbackIcon;
    private Icon? _targetIcon;
    private string? _targetIconSource;

    public TrayContext()
    {
        _config = FocusKeeperConfig.Load();
        _fallbackIcon = CreateFallbackIcon();

        _enableItem = new ToolStripMenuItem("Enable Focus Keeping") { CheckOnClick = true, Checked = _config.Enabled };
        _enableItem.Click += (_, _) => SetEnabled(_enableItem.Checked);

        _targetItem = new ToolStripMenuItem(BuildTargetLabel()) { Enabled = false };

        _selectItem = new ToolStripMenuItem("Select target process…");
        _selectItem.Click += (_, _) => PickProcess();

        var menu = new ContextMenuStrip();
        menu.Items.Add(_enableItem);
        menu.Items.Add(_targetItem);
        menu.Items.Add(_selectItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => ExitApp());

        _trayIcon = new NotifyIcon
        {
            Icon = _fallbackIcon,
            Text = $"{AppName} v{AppVersion}",
            Visible = true,
            ContextMenuStrip = menu,
        };
        _trayIcon.MouseUp += OnTrayMouseUp;

        _timer = new System.Windows.Forms.Timer { Interval = Math.Max(250, _config.IntervalMs) };
        _timer.Tick += (_, _) => Tick();
        _timer.Start();

        Tick();
    }

    private void OnTrayMouseUp(object? sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            ShowContextMenuMethod?.Invoke(_trayIcon, null);
        }
    }

    private void SetEnabled(bool enabled)
    {
        _config.Enabled = enabled;
        _enableItem.Checked = enabled;
        _config.Save();
    }

    private void PickProcess()
    {
        string? selected = ProcessPickerDialog.Show(_config.TargetProcessName);
        if (selected is null) return;
        if (string.Equals(selected, _config.TargetProcessName, StringComparison.OrdinalIgnoreCase)) return;

        _config.TargetProcessName = selected;
        _config.Save();

        DisposeIcon(ref _targetIcon);
        _targetIconSource = null;
        _trayIcon.Icon = _fallbackIcon;

        _targetItem.Text = BuildTargetLabel();
        Tick();
    }

    private void ExitApp()
    {
        _timer.Stop();
        _trayIcon.Visible = false;
        _trayIcon.Icon = null;
        _trayIcon.Dispose();
        DisposeIcon(ref _targetIcon);
        DisposeFallbackIcon();
        Application.Exit();
    }

    private void DisposeFallbackIcon()
    {
        IntPtr h = _fallbackIcon.Handle;
        _fallbackIcon.Dispose();
        NativeMethods.DestroyIcon(h);
    }

    private static void DisposeIcon(ref Icon? icon)
    {
        if (icon is null) return;
        IntPtr h = icon.Handle;
        icon.Dispose();
        NativeMethods.DestroyIcon(h);
        icon = null;
    }

    private void Tick()
    {
        var targets = FindTargetWindows();

        TryAdoptTargetIcon(targets);

        if (_config.Enabled)
        {
            foreach (var (hWnd, _) in targets)
            {
                NativeMethods.PostMessageW(hWnd, NativeMethods.WM_ACTIVATEAPP, (IntPtr)1, IntPtr.Zero);
                NativeMethods.PostMessageW(hWnd, NativeMethods.WM_ACTIVATE, (IntPtr)NativeMethods.WA_ACTIVE, IntPtr.Zero);
                NativeMethods.PostMessageW(hWnd, NativeMethods.WM_NCACTIVATE, (IntPtr)1, IntPtr.Zero);
            }
        }
    }

    private string BuildTargetLabel()
    {
        string name = string.IsNullOrEmpty(_config.TargetProcessName) ? "(none)" : _config.TargetProcessName;
        return $"Target: {name}";
    }

    private void TryAdoptTargetIcon(List<(IntPtr Hwnd, string Title)> targets)
    {
        if (targets.Count == 0) return;
        if (_targetIcon is not null) return;

        NativeMethods.GetWindowThreadProcessId(targets[0].Hwnd, out uint pid);
        if (pid == 0) return;

        string? exePath;
        try
        {
            using var p = Process.GetProcessById((int)pid);
            exePath = p.MainModule?.FileName;
        }
        catch
        {
            return;
        }

        if (string.IsNullOrEmpty(exePath)) return;
        if (string.Equals(exePath, _targetIconSource, StringComparison.OrdinalIgnoreCase)) return;

        try
        {
            Icon? extracted = Icon.ExtractAssociatedIcon(exePath);
            if (extracted is null) return;
            _targetIcon = extracted;
            _targetIconSource = exePath;
            _trayIcon.Icon = extracted;
        }
        catch
        {
        }
    }

    private static Icon CreateFallbackIcon()
    {
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

            using var bg = new SolidBrush(Color.FromArgb(34, 34, 34));
            g.FillRectangle(bg, 0, 0, 32, 32);

            using var accent = new Pen(Color.FromArgb(0, 180, 220), 2f);
            g.DrawRectangle(accent, 1, 1, 29, 29);

            using var font = new Font("Segoe UI", 16f, FontStyle.Bold, GraphicsUnit.Pixel);
            using var sf = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center,
            };
            g.DrawString("U", font, Brushes.White, new RectangleF(0, 0, 32, 32), sf);
        }
        return Icon.FromHandle(bmp.GetHicon());
    }

    private List<(IntPtr Hwnd, string Title)> FindTargetWindows()
    {
        var results = new List<(IntPtr, string)>();
        string? targetName = _config.TargetProcessName;
        if (string.IsNullOrEmpty(targetName)) return results;

        NativeMethods.EnumWindows((hWnd, _) =>
        {
            if (!NativeMethods.IsWindowVisible(hWnd)) return true;

            NativeMethods.GetWindowThreadProcessId(hWnd, out uint pid);
            if (pid == 0) return true;

            string processName;
            try
            {
                using var p = Process.GetProcessById((int)pid);
                processName = p.ProcessName;
            }
            catch
            {
                return true;
            }

            if (!string.Equals(processName, targetName, StringComparison.OrdinalIgnoreCase))
                return true;

            string title = NativeMethods.GetWindowText(hWnd);
            if (string.IsNullOrEmpty(title)) return true;

            results.Add((hWnd, title));
            return true;
        }, IntPtr.Zero);

        return results;
    }
}
