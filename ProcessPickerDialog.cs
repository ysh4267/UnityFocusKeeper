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
            ClientSize = new Size(520, 460),
            MinimumSize = new Size(420, 320),
        };

        var imageList = new ImageList
        {
            ImageSize = new Size(32, 32),
            ColorDepth = ColorDepth.Depth32Bit,
        };

        var listView = new ListView
        {
            Dock = DockStyle.Top,
            Height = 380,
            View = View.Details,
            HeaderStyle = ColumnHeaderStyle.None,
            FullRowSelect = true,
            MultiSelect = false,
            GridLines = false,
            SmallImageList = imageList,
            Font = new Font("Segoe UI", 9.5f),
        };
        listView.Columns.Add("Process", -2);

        var refreshButton = new Button
        {
            Text = "Refresh",
            Location = new Point(12, 390),
            Size = new Size(90, 30),
            Anchor = AnchorStyles.Bottom | AnchorStyles.Left,
        };

        var okButton = new Button
        {
            Text = "OK",
            DialogResult = DialogResult.OK,
            Location = new Point(330, 390),
            Size = new Size(85, 30),
            Anchor = AnchorStyles.Bottom | AnchorStyles.Right,
            Enabled = false,
        };

        var cancelButton = new Button
        {
            Text = "Cancel",
            DialogResult = DialogResult.Cancel,
            Location = new Point(423, 390),
            Size = new Size(85, 30),
            Anchor = AnchorStyles.Bottom | AnchorStyles.Right,
        };

        form.AcceptButton = okButton;
        form.CancelButton = cancelButton;
        form.Controls.AddRange([listView, refreshButton, okButton, cancelButton]);

        List<ProcessEntry> entries = new();

        void DisposeImages()
        {
            foreach (Image img in imageList.Images)
                img.Dispose();
            imageList.Images.Clear();
        }

        void Reload()
        {
            DisposeImages();
            entries = CollectVisibleProcesses();

            listView.BeginUpdate();
            listView.Items.Clear();

            int selectIndex = -1;
            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                int imageIndex = -1;

                if (!string.IsNullOrEmpty(entry.ExePath))
                {
                    try
                    {
                        using Icon? icon = Icon.ExtractAssociatedIcon(entry.ExePath);
                        if (icon is not null)
                        {
                            Bitmap bmp = icon.ToBitmap();
                            imageList.Images.Add(bmp);
                            imageIndex = imageList.Images.Count - 1;
                        }
                    }
                    catch
                    {
                    }
                }

                var item = new ListViewItem(entry.Display) { ImageIndex = imageIndex };
                listView.Items.Add(item);

                if (currentSelection is not null &&
                    string.Equals(entry.ProcessName, currentSelection, StringComparison.OrdinalIgnoreCase))
                {
                    selectIndex = i;
                }
            }
            listView.EndUpdate();

            if (selectIndex >= 0)
            {
                listView.Items[selectIndex].Selected = true;
                listView.Items[selectIndex].EnsureVisible();
            }
            okButton.Enabled = listView.SelectedIndices.Count > 0;
            listView.Focus();
        }

        refreshButton.Click += (_, _) => Reload();
        listView.SelectedIndexChanged += (_, _) => okButton.Enabled = listView.SelectedIndices.Count > 0;
        listView.DoubleClick += (_, _) =>
        {
            if (listView.SelectedIndices.Count > 0) form.DialogResult = DialogResult.OK;
        };
        form.FormClosed += (_, _) =>
        {
            DisposeImages();
            imageList.Dispose();
        };

        Reload();

        var dr = form.ShowDialog();
        if (dr != DialogResult.OK) return null;
        if (listView.SelectedIndices.Count == 0) return null;
        int idx = listView.SelectedIndices[0];
        if (idx < 0 || idx >= entries.Count) return null;
        return entries[idx].ProcessName;
    }

    private sealed record ProcessEntry(string ProcessName, string SampleTitle, string? ExePath)
    {
        public string Display => string.IsNullOrEmpty(SampleTitle)
            ? ProcessName
            : $"{ProcessName}  —  {SampleTitle}";
    }

    private static List<ProcessEntry> CollectVisibleProcesses()
    {
        int selfPid = Environment.ProcessId;
        var byName = new Dictionary<string, (string Title, string? ExePath)>(StringComparer.OrdinalIgnoreCase);

        NativeMethods.EnumWindows((hWnd, _) =>
        {
            if (!NativeMethods.IsWindowVisible(hWnd)) return true;

            NativeMethods.GetWindowThreadProcessId(hWnd, out uint pid);
            if (pid == 0 || (int)pid == selfPid) return true;

            string title = NativeMethods.GetWindowText(hWnd);
            if (string.IsNullOrEmpty(title)) return true;

            string processName;
            string? exePath;
            try
            {
                using var p = Process.GetProcessById((int)pid);
                processName = p.ProcessName;
                try { exePath = p.MainModule?.FileName; }
                catch { exePath = null; }
            }
            catch
            {
                return true;
            }

            if (!byName.ContainsKey(processName))
            {
                byName[processName] = (title, exePath);
            }

            return true;
        }, IntPtr.Zero);

        return byName
            .OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)
            .Select(kv => new ProcessEntry(kv.Key, kv.Value.Title, kv.Value.ExePath))
            .ToList();
    }
}
