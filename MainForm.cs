using System.Diagnostics;
using System.Text;

namespace LogViewer;

internal sealed class MainForm : Form
{
    private readonly Button openButton = new();
    private readonly Button exportButton = new();
    private readonly Button openAndFilterButton = new();
    private readonly ComboBox sourceCombo = new();
    private readonly TextBox searchBox = new();
    private readonly ListBox messageList = new();
    private readonly RichTextBox detailsBox = new();
    private readonly Label statusLabel = new();

    private List<LogEntry> allEntries = new();
    private List<LogEntry> visibleEntries = new();
    private List<LogRawRecord> rawRecords = new();

    private string? loadedFilePath;
    private Encoding loadedEncoding = new UTF8Encoding(false);
    private byte[] loadedPreamble = Array.Empty<byte>();

    public MainForm()
    {
        Text = "Log Viewer";
        Width = 1350;
        Height = 820;
        MinimumSize = new Size(900, 600);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 9F);

        BuildLayout();
        UpdateStatus("Open a .log or .txt file");
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            Padding = new Padding(10)
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 66));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 45));
        Controls.Add(root);

        var top = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false
        };

        openButton.Text = "Open Log (browse)...";
        openButton.Width = 125;
        openButton.Height = 30;
        openButton.Click += (_, _) => OpenLog();
        top.Controls.Add(openButton);

        exportButton.Text = "Export...";
        exportButton.Width = 100;
        exportButton.Height = 30;
        exportButton.Enabled = false;
        exportButton.Click += (_, _) => ExportFilteredLog();
        top.Controls.Add(exportButton);

        openAndFilterButton.Text = "Select file and auto-export using filter history (browse)...";
        openAndFilterButton.Width = 315;
        openAndFilterButton.Height = 30;
        openAndFilterButton.Click += (_, _) => OpenAndFilterLog();
        top.Controls.Add(openAndFilterButton);

        statusLabel.AutoSize = false;
        statusLabel.Width = 620;
        statusLabel.Height = 30;
        statusLabel.TextAlign = ContentAlignment.MiddleLeft;
        statusLabel.Padding = new Padding(10, 0, 0, 0);
        top.Controls.Add(statusLabel);
        root.Controls.Add(top, 0, 0);

        var filters = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2
        };
        filters.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62));
        filters.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));
        filters.RowStyles.Add(new RowStyle(SizeType.Absolute, 20));
        filters.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        filters.Controls.Add(new Label { Text = "Log Source", Dock = DockStyle.Fill }, 0, 0);
        filters.Controls.Add(new Label { Text = "Search Messages", Dock = DockStyle.Fill }, 1, 0);

        sourceCombo.Dock = DockStyle.Fill;
        sourceCombo.DropDownStyle = ComboBoxStyle.DropDownList;
        sourceCombo.SelectedIndexChanged += (_, _) => RefreshMessageList();
        filters.Controls.Add(sourceCombo, 0, 1);

        searchBox.Dock = DockStyle.Fill;
        searchBox.PlaceholderText = "Search text...";
        searchBox.TextChanged += (_, _) => RefreshMessageList();
        filters.Controls.Add(searchBox, 1, 1);
        root.Controls.Add(filters, 0, 1);

        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Horizontal,
            SplitterDistance = 280,
            Panel1MinSize = 100,
            Panel2MinSize = 100
        };

        messageList.Dock = DockStyle.Fill;
        messageList.HorizontalScrollbar = true;
        messageList.IntegralHeight = false;
        messageList.Font = new Font("Consolas", 9F);
        messageList.SelectedIndexChanged += (_, _) => ShowSelectedEntry();
        split.Panel1.Controls.Add(messageList);

        detailsBox.Dock = DockStyle.Fill;
        detailsBox.ReadOnly = true;
        detailsBox.WordWrap = false;
        detailsBox.Font = new Font("Consolas", 9F);
        detailsBox.BackColor = Color.FromArgb(250, 250, 250);
        split.Panel2.Controls.Add(detailsBox);

        root.Controls.Add(split, 0, 2);
        root.SetRowSpan(split, 2);
    }

    private void OpenLog()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Select a log file",
            Filter = "Log files (*.log;*.txt)|*.log;*.txt|All files (*.*)|*.*",
            CheckFileExists = true
        };

        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;

        try
        {
            string newText = ReadTextFile(
                dialog.FileName,
                out Encoding newEncoding,
                out byte[] newPreamble);

            List<LogEntry> newEntries = LogParser.Parse(newText);
            List<LogRawRecord> newRawRecords = LogExportParser.Parse(newText);

            loadedEncoding = newEncoding;
            loadedPreamble = newPreamble;
            loadedFilePath = dialog.FileName;
            allEntries = newEntries;
            rawRecords = newRawRecords;

            searchBox.Clear();
            Text = $"Log Viewer — {Path.GetFileName(dialog.FileName)}";
            PopulateSources();
            exportButton.Enabled = rawRecords.Count > 0;
            UpdateStatus($"Loaded events: {allEntries.Count:N0}");
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                this,
                $"Failed to read file:\n{ex.Message}",
                "Error",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    private void PopulateSources()
    {
        string? previous = sourceCombo.SelectedItem?.ToString();

        var displaySources = allEntries
            .Select(entry => SourceNameFormatter.Format(entry.Source))
            .Where(source => !string.IsNullOrWhiteSpace(source))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        bool hasJavaErrors = displaySources.Remove("Java Errors");
        displaySources.Sort(StringComparer.OrdinalIgnoreCase);

        sourceCombo.BeginUpdate();
        sourceCombo.Items.Clear();

        if (hasJavaErrors)
            sourceCombo.Items.Add("Java Errors");

        sourceCombo.Items.Add("All Sources");

        foreach (string source in displaySources)
            sourceCombo.Items.Add(source);

        int index = previous is null ? -1 : sourceCombo.Items.IndexOf(previous);
        if (index < 0)
            index = sourceCombo.Items.IndexOf("All Sources");

        sourceCombo.SelectedIndex = index >= 0 ? index : 0;
        sourceCombo.EndUpdate();

        RefreshMessageList();
    }

    private void RefreshMessageList()
    {
        if (sourceCombo.SelectedItem is null)
            return;

        string selectedSource = sourceCombo.SelectedItem.ToString()!;
        string search = searchBox.Text.Trim();

        IEnumerable<LogEntry> query = allEntries;

        if (selectedSource != "All Sources")
        {
            query = query.Where(entry =>
                SourceNameFormatter.Format(entry.Source) == selectedSource);
        }

        if (search.Length > 0)
        {
            query = query.Where(entry =>
                entry.MainMessage.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                entry.FullText.Contains(search, StringComparison.OrdinalIgnoreCase));
        }

        visibleEntries = query.ToList();

        messageList.BeginUpdate();
        messageList.Items.Clear();

        foreach (LogEntry entry in visibleEntries)
            messageList.Items.Add(entry);

        messageList.EndUpdate();

        detailsBox.Clear();
        UpdateStatus($"Events: {visibleEntries.Count:N0} of {allEntries.Count:N0}");
    }

    private void ShowSelectedEntry()
    {
        int index = messageList.SelectedIndex;
        if (index < 0 || index >= visibleEntries.Count)
            return;

        LogEntry entry = visibleEntries[index];
        detailsBox.Text = entry.FullText;
        detailsBox.SelectionStart = 0;
        detailsBox.SelectionLength = 0;
    }

    private void ExportFilteredLog()
    {
        if (string.IsNullOrWhiteSpace(loadedFilePath) || rawRecords.Count == 0)
            return;

        ExportHistorySettings settings = ExportHistoryStore.Load();
        List<string> sources = LogExportParser.GetDisplaySources(rawRecords);

        using var dialog = new ExportSelectionDialog(
            sources,
            settings.HistorySources,
            settings.OnlyLastSourceTag);

        DialogResult dialogResult = dialog.ShowDialog(this);

        // Clearing the history is saved even when the dialog is closed with Cancel.
        if (dialog.HistoryCleared)
        {
            settings.HistorySources.Clear();
            SaveExportHistory(settings);
        }

        if (dialogResult != DialogResult.OK)
            return;

        string filteredText = LogExportParser.BuildFilteredText(
            rawRecords,
            dialog.SelectedSources.ToHashSet(StringComparer.Ordinal),
            dialog.OnlyLastSourceTag);

        string outputPath = GetFilteredFilePath(loadedFilePath);
        if (!ConfirmOverwrite(outputPath))
            return;

        try
        {
            WriteTextFile(outputPath, filteredText, loadedEncoding, loadedPreamble);

            // Save the used sources and checkbox state after a successful export.
            for (int i = dialog.SelectedSources.Count - 1; i >= 0; i--)
            {
                string source = dialog.SelectedSources[i];
                settings.HistorySources.RemoveAll(item =>
                    string.Equals(item, source, StringComparison.Ordinal));
                settings.HistorySources.Insert(0, source);
            }

            settings.OnlyLastSourceTag = dialog.OnlyLastSourceTag;
            SaveExportHistory(settings);

            MessageBox.Show(
                this,
                $"Filtered log saved:\n{outputPath}",
                "Export Complete",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                this,
                $"Failed to save file:\n{ex.Message}",
                "Export Error",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    private void OpenAndFilterLog()
    {
        ExportHistorySettings settings = ExportHistoryStore.Load();
        if (settings.HistorySources.Count == 0)
        {
            MessageBox.Show(
                this,
                "Export history is empty. Run a regular export and select sources first; they will be saved to history.",
                "No Saved Sources",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return;
        }

        using var dialog = new OpenFileDialog
        {
            Title = "Select a log file for automatic filtering",
            Filter = "Log files (*.log;*.txt)|*.log;*.txt|All files (*.*)|*.*",
            CheckFileExists = true
        };

        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;

        try
        {
            string inputText = ReadTextFile(
                dialog.FileName,
                out Encoding encoding,
                out byte[] preamble);

            List<LogRawRecord> records = LogExportParser.Parse(inputText);
            string filteredText = LogExportParser.BuildFilteredText(
                records,
                settings.HistorySources.ToHashSet(StringComparer.Ordinal),
                settings.OnlyLastSourceTag);

            if (filteredText.Length == 0)
            {
                MessageBox.Show(
                    this,
                    "No sources from export history were found in the selected file. No output file was created.",
                    "No Matches",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            string outputPath = GetFilteredFilePath(dialog.FileName);
            if (!ConfirmOverwrite(outputPath))
                return;

            WriteTextFile(outputPath, filteredText, encoding, preamble);

            Process.Start(new ProcessStartInfo
            {
                FileName = outputPath,
                UseShellExecute = true
            });

            UpdateStatus($"Automatic filtering complete: {Path.GetFileName(outputPath)}");
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                this,
                $"Failed to process or open file:\n{ex.Message}",
                "Automatic Filtering Error",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    private bool ConfirmOverwrite(string outputPath)
    {
        if (!File.Exists(outputPath))
            return true;

        DialogResult overwrite = MessageBox.Show(
            this,
            $"The file already exists:\n{outputPath}\n\nOverwrite it?",
            "Confirm Overwrite",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question);

        return overwrite == DialogResult.Yes;
    }

    private static string GetFilteredFilePath(string inputPath)
    {
        string directory = Path.GetDirectoryName(inputPath)!;
        string fileName = Path.GetFileNameWithoutExtension(inputPath);
        string extension = Path.GetExtension(inputPath);
        return Path.Combine(directory, $"{fileName}_FILTERED{extension}");
    }

    private void SaveExportHistory(ExportHistorySettings settings)
    {
        try
        {
            ExportHistoryStore.Save(settings);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                this,
                $"Failed to save export history:\n{ex.Message}",
                "Warning",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
    }

    private static string ReadTextFile(
        string path,
        out Encoding encoding,
        out byte[] preamble)
    {
        byte[] bytes = File.ReadAllBytes(path);

        // Check UTF-32 before UTF-16 because their BOMs share the same prefix.
        if (StartsWith(bytes, 0xFF, 0xFE, 0x00, 0x00))
        {
            encoding = new UTF32Encoding(false, false);
            preamble = new byte[] { 0xFF, 0xFE, 0x00, 0x00 };
        }
        else if (StartsWith(bytes, 0x00, 0x00, 0xFE, 0xFF))
        {
            encoding = new UTF32Encoding(true, false);
            preamble = new byte[] { 0x00, 0x00, 0xFE, 0xFF };
        }
        else if (StartsWith(bytes, 0xEF, 0xBB, 0xBF))
        {
            encoding = new UTF8Encoding(false);
            preamble = new byte[] { 0xEF, 0xBB, 0xBF };
        }
        else if (StartsWith(bytes, 0xFF, 0xFE))
        {
            encoding = new UnicodeEncoding(false, false);
            preamble = new byte[] { 0xFF, 0xFE };
        }
        else if (StartsWith(bytes, 0xFE, 0xFF))
        {
            encoding = new UnicodeEncoding(true, false);
            preamble = new byte[] { 0xFE, 0xFF };
        }
        else
        {
            encoding = new UTF8Encoding(false);
            preamble = Array.Empty<byte>();
        }

        return encoding.GetString(bytes, preamble.Length, bytes.Length - preamble.Length);
    }

    private static void WriteTextFile(
        string path,
        string content,
        Encoding encoding,
        byte[] preamble)
    {
        byte[] contentBytes = encoding.GetBytes(content);

        using var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
        stream.Write(preamble, 0, preamble.Length);
        stream.Write(contentBytes, 0, contentBytes.Length);
    }

    private static bool StartsWith(byte[] bytes, params byte[] prefix)
    {
        if (bytes.Length < prefix.Length)
            return false;

        for (int i = 0; i < prefix.Length; i++)
        {
            if (bytes[i] != prefix[i])
                return false;
        }

        return true;
    }

    private void UpdateStatus(string text) => statusLabel.Text = text;
}
