namespace LogViewer;

internal sealed class ExportSelectionDialog : Form
{
    private readonly List<string> availableSources;
    private readonly List<string> selectedSources = new();
    private readonly List<string> historySources;

    private readonly TextBox searchBox = new();
    private readonly ListBox availableList = new();
    private readonly ListBox selectedList = new();
    private readonly ListBox historyList = new();

    private readonly Button addButton = new();
    private readonly Button removeButton = new();
    private readonly Button addHistoryButton = new();
    private readonly Button addAllHistoryButton = new();
    private readonly Button clearHistoryButton = new();
    private readonly Button okButton = new();

    private readonly CheckBox onlyLastSourceTagCheckBox = new();

    public IReadOnlyList<string> SelectedSources => selectedSources.ToList();

    public bool OnlyLastSourceTag => onlyLastSourceTagCheckBox.Checked;

    public bool HistoryCleared { get; private set; }

    public ExportSelectionDialog(
        IReadOnlyList<string> sources,
        IReadOnlyList<string> previousHistory,
        bool onlyLastSourceTag)
    {
        availableSources = sources
            .Distinct(StringComparer.Ordinal)
            .OrderBy(source => source, StringComparer.OrdinalIgnoreCase)
            .ToList();

        historySources = previousHistory
            .Distinct(StringComparer.Ordinal)
            .ToList();

        Text = "Export - Select Sources";
        Width = 1250;
        Height = 720;
        MinimumSize = new Size(980, 520);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.Sizable;
        MinimizeBox = false;
        ShowInTaskbar = false;
        Font = new Font("Segoe UI", 9F);

        BuildLayout();

        onlyLastSourceTagCheckBox.Checked = onlyLastSourceTag;
        RefreshAvailableSources();
        RefreshSelectedSources();
        RefreshHistory();
        UpdateButtons();
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(10),
            ColumnCount = 4,
            RowCount = 2
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 37));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 108));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 31.5F));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 31.5F));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        Controls.Add(root);

        // Left section: all available sources and the search field.
        var availablePanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = new Padding(0, 0, 6, 0)
        };
        availablePanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        availablePanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        availablePanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        availablePanel.Controls.Add(new Label
        {
            Text = "All Sources",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = new Font(Font, FontStyle.Bold)
        }, 0, 0);

        searchBox.Dock = DockStyle.Fill;
        searchBox.PlaceholderText = "Search sources...";
        searchBox.TextChanged += (_, _) => RefreshAvailableSources();
        availablePanel.Controls.Add(searchBox, 0, 1);

        ConfigureListBox(availableList);
        availableList.SelectedIndexChanged += (_, _) => UpdateButtons();
        availableList.DoubleClick += (_, _) => AddSelectedAvailableSource();
        availableList.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                AddSelectedAvailableSource();
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
        };
        availablePanel.Controls.Add(availableList, 0, 2);
        root.Controls.Add(availablePanel, 0, 0);

        // Button for moving the selected source to the center section.
        var addPanel = new Panel { Dock = DockStyle.Fill };
        addButton.Text = "Add →";
        addButton.Width = 94;
        addButton.Height = 34;
        addButton.Anchor = AnchorStyles.None;
        addButton.Click += (_, _) => AddSelectedAvailableSource();
        addPanel.Controls.Add(addButton);
        addPanel.Resize += (_, _) =>
        {
            addButton.Left = (addPanel.ClientSize.Width - addButton.Width) / 2;
            addButton.Top = (addPanel.ClientSize.Height - addButton.Height) / 2;
        };
        root.Controls.Add(addPanel, 1, 0);

        // Center section: sources that will be included in the export.
        var selectedPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = new Padding(4, 0, 4, 0)
        };
        selectedPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        selectedPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        selectedPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));

        selectedPanel.Controls.Add(new Label
        {
            Text = "Selected for Export (Filter)",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = new Font(Font, FontStyle.Bold)
        }, 0, 0);

        ConfigureListBox(selectedList);
        selectedList.SelectedIndexChanged += (_, _) => UpdateButtons();
        selectedList.DoubleClick += (_, _) => RemoveSelectedSource();
        selectedPanel.Controls.Add(selectedList, 0, 1);

        removeButton.Text = "← Remove Selected";
        removeButton.Dock = DockStyle.Right;
        removeButton.Width = 150;
        removeButton.Height = 32;
        removeButton.Click += (_, _) => RemoveSelectedSource();
        selectedPanel.Controls.Add(removeButton, 0, 2);
        root.Controls.Add(selectedPanel, 2, 0);

        // Right section: persistent history of previously used sources.
        var historyPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = new Padding(6, 0, 0, 0)
        };
        historyPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        historyPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        historyPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 76));

        historyPanel.Controls.Add(new Label
        {
            Text = "History",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = new Font(Font, FontStyle.Bold)
        }, 0, 0);

        ConfigureListBox(historyList);
        historyList.SelectedIndexChanged += (_, _) => UpdateButtons();
        historyList.DoubleClick += (_, _) => AddSelectedHistorySource();
        historyPanel.Controls.Add(historyList, 0, 1);

        var historyButtons = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2,
            Padding = new Padding(0, 4, 0, 0)
        };
        historyButtons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        historyButtons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        historyButtons.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        historyButtons.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));

        addHistoryButton.Text = "Add";
        addHistoryButton.Dock = DockStyle.Fill;
        addHistoryButton.Margin = new Padding(0, 0, 3, 3);
        addHistoryButton.Click += (_, _) => AddSelectedHistorySource();
        historyButtons.Controls.Add(addHistoryButton, 0, 0);

        addAllHistoryButton.Text = "Add All";
        addAllHistoryButton.Dock = DockStyle.Fill;
        addAllHistoryButton.Margin = new Padding(3, 0, 0, 3);
        addAllHistoryButton.Click += (_, _) => AddAllHistorySources();
        historyButtons.Controls.Add(addAllHistoryButton, 1, 0);

        clearHistoryButton.Text = "Clear History";
        clearHistoryButton.Dock = DockStyle.Fill;
        clearHistoryButton.Margin = new Padding(0, 0, 0, 0);
        historyButtons.Controls.Add(clearHistoryButton, 0, 1);
        historyButtons.SetColumnSpan(clearHistoryButton, 2);
        clearHistoryButton.Click += (_, _) => ClearHistory();

        historyPanel.Controls.Add(historyButtons, 0, 2);
        root.Controls.Add(historyPanel, 3, 0);

        // Footer with the header-shortening option and dialog buttons.
        var footer = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1
        };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 65));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35));

        onlyLastSourceTagCheckBox.Text = "Keep only the final logger name segment (c instead of a.b.c)";
        onlyLastSourceTagCheckBox.AutoSize = true;
        onlyLastSourceTagCheckBox.Anchor = AnchorStyles.Left | AnchorStyles.Top;
        onlyLastSourceTagCheckBox.TextAlign = ContentAlignment.MiddleLeft;
        onlyLastSourceTagCheckBox.Margin = new Padding(3, 0, 0, 0);
        footer.Controls.Add(onlyLastSourceTagCheckBox, 0, 0);

        var resultButtons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false
        };

        var cancelButton = new Button
        {
            Text = "Cancel",
            Width = 88,
            Height = 30,
            DialogResult = DialogResult.Cancel
        };
        resultButtons.Controls.Add(cancelButton);

        okButton.Text = "Export";
        okButton.Width = 88;
        okButton.Height = 30;
        okButton.Click += (_, _) =>
        {
            if (selectedSources.Count == 0)
            {
                MessageBox.Show(
                    this,
                    "Add at least one source to the Selected for Export list.",
                    "No Sources Selected",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            DialogResult = DialogResult.OK;
            Close();
        };
        resultButtons.Controls.Add(okButton);
        footer.Controls.Add(resultButtons, 1, 0);

        root.Controls.Add(footer, 0, 1);
        root.SetColumnSpan(footer, 4);

        AcceptButton = okButton;
        CancelButton = cancelButton;
    }

    private static void ConfigureListBox(ListBox list)
    {
        list.Dock = DockStyle.Fill;
        list.IntegralHeight = false;
        list.HorizontalScrollbar = true;
        list.SelectionMode = SelectionMode.One;
    }

    private void RefreshAvailableSources()
    {
        string search = searchBox.Text.Trim();
        string? previousSelection = availableList.SelectedItem?.ToString();

        availableList.BeginUpdate();
        availableList.Items.Clear();

        IEnumerable<string> filtered = availableSources;
        if (search.Length > 0)
        {
            filtered = filtered.Where(source =>
                source.Contains(search, StringComparison.OrdinalIgnoreCase));
        }

        foreach (string source in filtered)
            availableList.Items.Add(source);

        if (previousSelection is not null)
            availableList.SelectedItem = previousSelection;

        availableList.EndUpdate();
        UpdateButtons();
    }

    private void RefreshSelectedSources()
    {
        selectedList.BeginUpdate();
        selectedList.Items.Clear();
        foreach (string source in selectedSources)
            selectedList.Items.Add(source);
        selectedList.EndUpdate();
    }

    private void RefreshHistory()
    {
        historyList.BeginUpdate();
        historyList.Items.Clear();
        foreach (string source in historySources)
            historyList.Items.Add(source);
        historyList.EndUpdate();
    }

    private void AddSelectedAvailableSource()
    {
        string? source = availableList.SelectedItem?.ToString();
        if (source is null)
            return;

        AddToSelected(source);
    }

    private void AddSelectedHistorySource()
    {
        string? source = historyList.SelectedItem?.ToString();
        if (source is null)
            return;

        AddToSelected(source);
    }

    private void AddAllHistorySources()
    {
        foreach (string source in historySources.ToArray())
            AddToSelected(source, refresh: false);

        RefreshAvailableSources();
        RefreshSelectedSources();
        UpdateButtons();
    }

    private void AddToSelected(string source, bool refresh = true)
    {
        if (!selectedSources.Contains(source, StringComparer.Ordinal))
        {
            selectedSources.Add(source);
            selectedSources.Sort(StringComparer.OrdinalIgnoreCase);
        }

        availableSources.RemoveAll(item =>
            string.Equals(item, source, StringComparison.Ordinal));

        if (refresh)
        {
            RefreshAvailableSources();
            RefreshSelectedSources();
            UpdateButtons();
        }
    }

    private void RemoveSelectedSource()
    {
        string? source = selectedList.SelectedItem?.ToString();
        if (source is null)
            return;

        selectedSources.RemoveAll(item =>
            string.Equals(item, source, StringComparison.Ordinal));

        if (!availableSources.Contains(source, StringComparer.Ordinal))
            availableSources.Add(source);

        availableSources.Sort(StringComparer.OrdinalIgnoreCase);
        RefreshAvailableSources();
        RefreshSelectedSources();
        UpdateButtons();
    }

    private void ClearHistory()
    {
        if (historySources.Count == 0)
            return;

        DialogResult answer = MessageBox.Show(
            this,
            "Clear the export history? This change will be saved even if you cancel the current export.",
            "Clear History",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question);

        if (answer != DialogResult.Yes)
            return;

        historySources.Clear();
        HistoryCleared = true;
        RefreshHistory();
        UpdateButtons();
    }

    private void UpdateButtons()
    {
        addButton.Enabled = availableList.SelectedItem is not null;
        removeButton.Enabled = selectedList.SelectedItem is not null;
        addHistoryButton.Enabled = historyList.SelectedItem is not null;
        addAllHistoryButton.Enabled = historySources.Count > 0;
        clearHistoryButton.Enabled = historySources.Count > 0;
        okButton.Enabled = selectedSources.Count > 0;
    }
}
