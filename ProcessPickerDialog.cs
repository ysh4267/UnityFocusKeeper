using System.Diagnostics;

namespace UnityFocusKeeper;

internal static class ProcessPickerDialog
{
    public static string? Show(string? currentSelection)
    {
        using var form = new Form
        {
            Text = "Select target process",
            StartPosition = FormStartPosition.CenterScreen,
            FormBorderStyle = FormBorderStyle.Sizable,
            MinimizeBox = false,
            MaximizeBox = true,
            ShowInTaskbar = false,
            ClientSize = new Size(500, 420),
            MinimumSize = new Size(420, 320),
        };

        var listBox = new ListBox
        {
            Dock = DockStyle.Top,
            Height = 340,
            IntegralHeight = false,
            Font = new Font("Segoe UI", 9.5f),
        };

        var refreshButton = new Button
        {
            Text = "Refresh",
            Location = new Point(12, 350),
            Size = new Size(90, 30),
            Anchor = AnchorStyles.Bottom | AnchorStyles.Left,
        };

        var okButton = new Button
        {
            Text = "OK",
            DialogResult = DialogResult.OK,
            Location = new Point(310, 350),
            Size = new Size(85, 30),
            Anchor = AnchorStyles.Bottom | AnchorStyles.Right,
            Enabled = false,
        };

        var cancelButton = new Button
        {
            Text = "Cancel",
            DialogResult = DialogResult.Cancel,
            Location = new Point(403, 350),
            Size = new Size(85, 30),
            Anchor = AnchorStyles.Bottom | AnchorStyles.Right,
        };

        form.AcceptButton = okButton;
        form.CancelButton = cancelButton;
        form.Controls.AddRange([listBox, refreshButton, okButton, cancelButton]);

        List<ProcessEntry> entries = new();

        void Reload()
        {
            entries = CollectVisibleProcesses();
            listBox.BeginUpdate();
            listBox.Items.Clear();
            int selectIndex = -1;
            for (int i = 0; i < entries.Count; i++)
            {
                listBox.Items.Add(entries[i].Display);
                if (currentSelection is not null &&
                    string.Equals(entries[i].ProcessName, currentSelection, StringComparison.OrdinalIgnoreCase))
                {
                    selectIndex = i;
                }
            }
            listBox.EndUpdate();
            if (selectIndex >= 0) listBox.SelectedIndex = selectIndex;
            okButton.Enabled = listBox.SelectedIndex >= 0;
        }

        refreshButton.Click += (_, _) => Reload();
        listBox.SelectedIndexChanged += (_, _) => okButton.Enabled = listBox.SelectedIndex >= 0;
        listBox.DoubleClick += (_, _) =>
        {
            if (listBox.SelectedIndex >= 0) form.DialogResult = DialogResult.OK;
        };

        Reload();

        var dr = form.ShowDialog();
        if (dr != DialogResult.OK) return null;
        if (listBox.SelectedIndex < 0 || listBox.SelectedIndex >= entries.Count) return null;
        return entries[listBox.SelectedIndex].ProcessName;
    }

    private readonly record struct ProcessEntry(string ProcessName, string SampleTitle)
    {
        public string Display => string.IsNullOrEmpty(SampleTitle)
            ? ProcessName
            : $"{ProcessName}  —  {SampleTitle}";
    }

    private static List<ProcessEntry> CollectVisibleProcesses()
    {
        int selfPid = Environment.ProcessId;
        var byName = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        NativeMethods.EnumWindows((hWnd, _) =>
        {
            if (!NativeMethods.IsWindowVisible(hWnd)) return true;

            NativeMethods.GetWindowThreadProcessId(hWnd, out uint pid);
            if (pid == 0 || (int)pid == selfPid) return true;

            string title = NativeMethods.GetWindowText(hWnd);
            if (string.IsNullOrEmpty(title)) return true;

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

            if (!byName.ContainsKey(processName))
            {
                byName[processName] = title;
            }

            return true;
        }, IntPtr.Zero);

        return byName
            .Select(kv => new ProcessEntry(kv.Key, kv.Value))
            .OrderBy(e => e.ProcessName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}
