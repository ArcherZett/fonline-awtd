#nullable enable

// FOnline Quest Viewer — автономный, древовидный справочник.
// Вся база квестов, текст и имена изображений встроены ниже в этот единственный файл.
// Приложение не содержит сетевых запросов, кэша, внешних ресурсов или файлов данных.
// Сборка: dotnet new winforms -n FOnlineQuestViewer -f net8.0
// Заменить Program.cs этим файлом, затем: dotnet build -c Release

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }
}

internal sealed class MainForm : Form
{
    internal static readonly Color BackgroundColor = Color.FromArgb(22, 25, 29);
    internal static readonly Color HeaderColor = Color.FromArgb(31, 35, 41);
    internal static readonly Color SidebarColor = Color.FromArgb(27, 31, 36);
    internal static readonly Color CardColor = Color.FromArgb(36, 42, 49);
    internal static readonly Color CardAltColor = Color.FromArgb(43, 50, 58);
    internal static readonly Color AccentColor = Color.FromArgb(224, 180, 91);
    internal static readonly Color TextColor = Color.FromArgb(230, 233, 237);
    internal static readonly Color MutedColor = Color.FromArgb(157, 167, 178);

    private readonly List<Quest> _quests;
    private readonly TextBox _searchBox = new();
    private readonly Label _countLabel = new();
    private readonly Label _statusLabel = new();
    private readonly TreeView _tree = new();
    private readonly SplitContainer _mainSplit = new();
    private readonly Panel _detailViewport = new();
    private Quest? _activeQuest;
    private string? _activeCity;
    private bool _buildingTree;
    private bool _rendering;
    private bool _initialized;

    private sealed record CityNodeInfo(string Name);
    private sealed class AllNodeInfo { }

    public MainForm()
    {
        _quests = QuestCatalog.Load();

        Text = "FOnline — автономный справочник квестов";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(960, 650);
        Size = new Size(1480, 940);
        BackColor = BackgroundColor;
        ForeColor = TextColor;
        Font = new Font("Segoe UI", 9.25f, FontStyle.Regular, GraphicsUnit.Point);
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        KeyPreview = true;

        BuildShell();
        BuildTree(null, null);
        _initialized = true;

        _searchBox.TextChanged += (_, _) =>
        {
            int? selectedId = _activeQuest?.Id;
            string? selectedCity = _activeCity;
            BuildTree(selectedId, selectedCity);
        };

        _detailViewport.SizeChanged += (_, _) =>
        {
            if (_initialized && !_rendering)
                RenderCurrentSelection(keepScroll: true);
        };

        _mainSplit.SizeChanged += (_, _) => AdjustSplitter();
        Shown += (_, _) => AdjustSplitter();
    }

    private void BuildShell()
    {
        var shell = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = BackgroundColor,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 86F));
        shell.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F));
        Controls.Add(shell);

        var header = BuildHeader();
        shell.Controls.Add(header, 0, 0);

        _mainSplit.Dock = DockStyle.Fill;
        _mainSplit.Size = new Size(1200, 700);
        _mainSplit.Orientation = Orientation.Vertical;
        _mainSplit.SplitterWidth = 6;
        _mainSplit.Panel1MinSize = 245;
        _mainSplit.Panel2MinSize = 430;
        _mainSplit.BackColor = BackgroundColor;
        _mainSplit.BorderStyle = BorderStyle.None;
        shell.Controls.Add(_mainSplit, 0, 1);

        BuildNavigationPanel();
        BuildDetailsPanel();

        _statusLabel.Dock = DockStyle.Fill;
        _statusLabel.BackColor = HeaderColor;
        _statusLabel.ForeColor = MutedColor;
        _statusLabel.TextAlign = ContentAlignment.MiddleLeft;
        _statusLabel.Padding = new Padding(14, 0, 10, 0);
        _statusLabel.Font = new Font("Segoe UI", 8.2f, FontStyle.Regular);
        shell.Controls.Add(_statusLabel, 0, 2);
    }

    private Control BuildHeader()
    {
        var header = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = HeaderColor,
            Padding = new Padding(20, 10, 20, 8)
        };

        var title = new Label
        {
            Text = "FONLINE  /  КВЕСТЫ",
            AutoSize = true,
            Font = new Font("Segoe UI", 15F, FontStyle.Bold),
            ForeColor = AccentColor,
            Location = new Point(20, 10)
        };
        var subtitle = new Label
        {
            Text = "Локальная база • данные и подписи изображений встроены в приложение",
            AutoSize = true,
            Font = new Font("Segoe UI", 8.6F),
            ForeColor = MutedColor,
            Location = new Point(22, 43)
        };
        header.Controls.Add(title);
        header.Controls.Add(subtitle);

        _searchBox.BorderStyle = BorderStyle.FixedSingle;
        _searchBox.BackColor = Color.FromArgb(20, 23, 27);
        _searchBox.ForeColor = TextColor;
        _searchBox.Font = new Font("Segoe UI", 9.2F);
        _searchBox.PlaceholderText = "Поиск: название, NPC, условия, награда…";
        _searchBox.Height = 30;
        _searchBox.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        header.Controls.Add(_searchBox);

        _countLabel.AutoSize = true;
        _countLabel.ForeColor = MutedColor;
        _countLabel.Font = new Font("Segoe UI", 8.2F);
        _countLabel.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        header.Controls.Add(_countLabel);

        void LayoutHeader()
        {
            int rightWidth = Math.Min(520, Math.Max(250, (int)(header.ClientSize.Width * 0.40)));
            _searchBox.Width = rightWidth;
            _searchBox.Left = header.ClientSize.Width - rightWidth - 20;
            _searchBox.Top = 16;
            _countLabel.Top = 53;
            _countLabel.Left = Math.Max(250, _searchBox.Right - _countLabel.PreferredWidth);
        }
        header.Resize += (_, _) => LayoutHeader();
        LayoutHeader();
        return header;
    }

    private void BuildNavigationPanel()
    {
        var nav = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = SidebarColor,
            Padding = new Padding(9, 8, 6, 8)
        };

        var navHeader = new Panel
        {
            Dock = DockStyle.Top,
            Height = 47,
            BackColor = SidebarColor
        };
        var navTitle = new Label
        {
            Text = "КАТАЛОГ КВЕСТОВ",
            Dock = DockStyle.Top,
            Height = 21,
            ForeColor = AccentColor,
            Font = new Font("Segoe UI", 9F, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft
        };
        var navSubTitle = new Label
        {
            Text = "Город  →  квест",
            Dock = DockStyle.Bottom,
            Height = 19,
            ForeColor = MutedColor,
            Font = new Font("Segoe UI", 8F),
            TextAlign = ContentAlignment.MiddleLeft
        };
        navHeader.Controls.Add(navSubTitle);
        navHeader.Controls.Add(navTitle);

        _tree.Dock = DockStyle.Fill;
        _tree.BackColor = SidebarColor;
        _tree.ForeColor = TextColor;
        _tree.BorderStyle = BorderStyle.None;
        _tree.Font = new Font("Segoe UI", 9.1F);
        _tree.ItemHeight = 25;
        _tree.FullRowSelect = true;
        _tree.HideSelection = false;
        _tree.HotTracking = true;
        _tree.ShowLines = false;
        _tree.ShowRootLines = false;
        _tree.ShowPlusMinus = true;
        _tree.ShowNodeToolTips = true;
        _tree.AfterSelect += (_, e) =>
        {
            if (!_buildingTree)
                RenderNode(e.Node);
        };

        nav.Controls.Add(_tree);
        nav.Controls.Add(navHeader);
        _mainSplit.Panel1.Controls.Add(nav);
    }

    private void BuildDetailsPanel()
    {
        _detailViewport.Dock = DockStyle.Fill;
        _detailViewport.BackColor = BackgroundColor;
        _detailViewport.AutoScroll = true;
        _detailViewport.BorderStyle = BorderStyle.None;
        _mainSplit.Panel2.Padding = new Padding(7, 8, 9, 8);
        _mainSplit.Panel2.Controls.Add(_detailViewport);
    }

    private void AdjustSplitter()
    {
        if (_mainSplit.Width <= _mainSplit.Panel1MinSize + _mainSplit.Panel2MinSize + _mainSplit.SplitterWidth)
            return;
        int available = _mainSplit.ClientSize.Width - _mainSplit.SplitterWidth;
        int desired = Math.Clamp((int)(available * 0.285), 270, 405);
        desired = Math.Min(desired, available - _mainSplit.Panel2MinSize);
        desired = Math.Max(_mainSplit.Panel1MinSize, desired);
        if (Math.Abs(_mainSplit.SplitterDistance - desired) > 3)
        {
            try { _mainSplit.SplitterDistance = desired; }
            catch (ArgumentOutOfRangeException) { /* Container is in the middle of DPI/resize layout. */ }
        }
    }

    private void BuildTree(int? selectedQuestId, string? selectedCity)
    {
        _buildingTree = true;
        _tree.BeginUpdate();
        _tree.Nodes.Clear();

        string query = _searchBox.Text.Trim();
        List<Quest> matches = _quests.Where(q => q.Matches(query)).ToList();
        var root = new TreeNode($"Все города  ({matches.Count}/{_quests.Count})")
        {
            Tag = new AllNodeInfo(),
            ToolTipText = "Полный каталог квестов, сгруппированный по городам"
        };
        root.ForeColor = AccentColor;

        var groups = matches
            .GroupBy(q => q.City)
            .OrderBy(g => g.Key, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        foreach (var group in groups)
        {
            var cityNode = new TreeNode($"{group.Key}  ({group.Count()})")
            {
                Tag = new CityNodeInfo(group.Key),
                ToolTipText = $"Раздел: {group.Key}. Квестов: {group.Count()}"
            };
            cityNode.ForeColor = TextColor;

            foreach (Quest quest in group.OrderBy(q => q.Id))
            {
                cityNode.Nodes.Add(new TreeNode($"#{quest.Id}  {quest.Title}")
                {
                    Tag = quest,
                    ToolTipText = $"#{quest.Id} — {quest.Title}"
                });
            }
            root.Nodes.Add(cityNode);
            if (!string.IsNullOrWhiteSpace(query))
                cityNode.Expand();
        }

        if (matches.Count == 0)
            root.Nodes.Add(new TreeNode("Совпадений не найдено") { ForeColor = MutedColor });

        _tree.Nodes.Add(root);
        root.Expand();

        TreeNode target = root;
        if (selectedQuestId.HasValue)
        {
            TreeNode? found = FindQuestNode(root, selectedQuestId.Value);
            if (found != null) target = found;
        }
        if (target == root && !string.IsNullOrWhiteSpace(selectedCity))
        {
            TreeNode? foundCity = root.Nodes.Cast<TreeNode>()
                .FirstOrDefault(n => n.Tag is CityNodeInfo info &&
                    string.Equals(info.Name, selectedCity, StringComparison.CurrentCultureIgnoreCase));
            if (foundCity != null) target = foundCity;
        }

        if (string.IsNullOrEmpty(query) && target == root && root.Nodes.Count > 0)
        {
            // City groups stay collapsed initially; expand only the first city to hint at the tree structure.
        }
        _tree.SelectedNode = target;
        target.EnsureVisible();
        _tree.EndUpdate();
        _buildingTree = false;

        RenderNode(target);
        _countLabel.Text = $"НАЙДЕНО  {matches.Count} / {_quests.Count}";
        _countLabel.Left = Math.Max(250, _searchBox.Right - _countLabel.PreferredWidth);
        _statusLabel.Text = $"ОФЛАЙН-БАЗА  •  {_quests.Count} квестов  •  по текущему запросу: {matches.Count}  •  данные хранятся в этом файле; сетевых обращений нет";
    }

    private static TreeNode? FindQuestNode(TreeNode parent, int questId)
    {
        foreach (TreeNode child in parent.Nodes)
        {
            if (child.Tag is Quest q && q.Id == questId)
                return child;
            TreeNode? nested = FindQuestNode(child, questId);
            if (nested != null) return nested;
        }
        return null;
    }

    private void RenderNode(TreeNode? node)
    {
        if (node?.Tag is Quest quest)
        {
            _activeQuest = quest;
            _activeCity = quest.City;
            RenderQuest(quest, keepScroll: false);
        }
        else if (node?.Tag is CityNodeInfo city)
        {
            _activeQuest = null;
            _activeCity = city.Name;
            node.Expand();
            RenderCityOverview(city.Name);
        }
        else
        {
            _activeQuest = null;
            _activeCity = null;
            RenderAllOverview();
        }
    }

    private void RenderCurrentSelection(bool keepScroll)
    {
        if (_activeQuest != null)
            RenderQuest(_activeQuest, keepScroll);
        else if (_activeCity != null)
            RenderCityOverview(_activeCity, keepScroll);
        else
            RenderAllOverview(keepScroll);
    }

    private void BeginDocument(bool keepScroll, out Panel content, out int width)
    {
        int oldScroll = keepScroll ? _detailViewport.VerticalScroll.Value : 0;
        _rendering = true;
        _detailViewport.SuspendLayout();
        foreach (Control oldControl in _detailViewport.Controls.Cast<Control>().ToArray())
        {
            _detailViewport.Controls.Remove(oldControl);
            oldControl.Dispose();
        }
        _detailViewport.AutoScrollPosition = Point.Empty;

        width = Math.Max(300, _detailViewport.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 30);
        content = new Panel
        {
            BackColor = BackgroundColor,
            Location = Point.Empty,
            Width = width,
            Height = 100,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
        };
        _detailViewport.Controls.Add(content);
        _detailViewport.ResumeLayout(true);
        if (oldScroll > 0)
            _detailViewport.BeginInvoke(new Action(() =>
            {
                if (!_detailViewport.IsDisposed)
                    _detailViewport.AutoScrollPosition = new Point(0, oldScroll);
            }));
    }

    private void FinishDocument(Panel content, int totalHeight)
    {
        content.Height = Math.Max(80, totalHeight);
        _detailViewport.AutoScrollMinSize = new Size(0, totalHeight + 18);
        _rendering = false;
    }

    private int AddCard(Panel content, int y, int width, string title, params CardEntry[] rows)
    {
        var card = new InfoCard(title, rows)
        {
            Left = 16,
            Top = y,
            Width = Math.Max(260, width - 32)
        };
        content.Controls.Add(card);
        return y + card.Height + 12;
    }

    private int AddCardGrid(Panel content, int y, int width,
        IReadOnlyList<(string Title, CardEntry[] Rows)> specs)
    {
        int index = 0;
        int usableWidth = Math.Max(260, width - 32);
        int columns = usableWidth >= 760 ? 2 : 1;
        const int gap = 12;
        while (index < specs.Count)
        {
            int count = Math.Min(columns, specs.Count - index);
            int cardWidth = count == 1 ? usableWidth : (usableWidth - gap) / 2;
            var rowCards = new List<InfoCard>(count);
            for (int col = 0; col < count; col++)
            {
                var spec = specs[index + col];
                var card = new InfoCard(spec.Title, spec.Rows)
                {
                    Left = 16 + col * (cardWidth + gap),
                    Top = y,
                    Width = cardWidth
                };
                content.Controls.Add(card);
                rowCards.Add(card);
            }
            y += rowCards.Max(c => c.Height) + 12;
            index += count;
        }
        return y;
    }

    private void RenderQuest(Quest quest, bool keepScroll)
    {
        BeginDocument(keepScroll, out Panel content, out int width);
        int y = 16;

        y = AddCard(content, y, width, $"#{quest.Id}  ·  {quest.Title}",
            new CardEntry("ГОРОД / РАЗДЕЛ", quest.City),
            new CardEntry("КТО ВЫДАЁТ", Fallback(quest.Giver)),
            new CardEntry("УЧАСТВУЮЩИЕ NPC", Fallback(quest.Npcs)));

        var overview = new List<(string Title, CardEntry[] Rows)>();
        if (!string.IsNullOrWhiteSpace(quest.Description))
            overview.Add(("ОПИСАНИЕ", new[] { new CardEntry("СУТЬ ЗАДАНИЯ", quest.Description) }));
        if (!string.IsNullOrWhiteSpace(quest.Precondition))
            overview.Add(("ПРЕДВАРИТЕЛЬНЫЕ УСЛОВИЯ", new[] { new CardEntry("ДО ВЗЯТИЯ КВЕСТА", quest.Precondition) }));
        y = AddCardGrid(content, y, width, overview);

        var notes = new List<(string Title, CardEntry[] Rows)>();
        if (quest.Restrictions.Count > 0)
            notes.Add(("ОГРАНИЧЕНИЯ ПЕРСОНАЖА", quest.Restrictions
                .Select((x, i) => new CardEntry($"ОГРАНИЧЕНИЕ {i + 1}", x)).ToArray()));
        if (quest.Features.Count > 0)
            notes.Add(("ОСОБЕННОСТИ И ПРЕДУПРЕЖДЕНИЯ", quest.Features
                .Select((x, i) => new CardEntry($"ПРИМЕЧАНИЕ {i + 1}", x)).ToArray()));
        y = AddCardGrid(content, y, width, notes);

        if (quest.Options.Count > 0)
        {
            y = AddCard(content, y, width, "ВАРИАНТЫ ПРОХОЖДЕНИЯ",
                new CardEntry("КОЛИЧЕСТВО ВАРИАНТОВ", quest.Options.Count.ToString()),
                new CardEntry("СТРУКТУРА", "Каждый вариант ниже отдельно показывает действие, требования и награду."));
            var optionCards = new List<(string Title, CardEntry[] Rows)>();
            for (int i = 0; i < quest.Options.Count; i++)
            {
                QuestOption option = quest.Options[i];
                var rows = new List<CardEntry>();
                if (!string.IsNullOrWhiteSpace(option.Description))
                    rows.Add(new CardEntry("ЧТО НУЖНО СДЕЛАТЬ", option.Description));
                if (!string.IsNullOrWhiteSpace(option.Requirements))
                    rows.Add(new CardEntry("ТРЕБОВАНИЯ", option.Requirements));
                if (!string.IsNullOrWhiteSpace(option.Reward))
                    rows.Add(new CardEntry("НАГРАДА", option.Reward));
                if (rows.Count == 0)
                    rows.Add(new CardEntry("ДАННЫЕ", "Подробности варианта в источнике не указаны."));
                optionCards.Add(($"ВАРИАНТ {i + 1}  ·  {option.Title.ToUpperInvariant()}", rows.ToArray()));
            }
            y = AddCardGrid(content, y, width, optionCards);
        }

        var totals = new List<(string Title, CardEntry[] Rows)>();
        if (quest.Requirements.Count > 0)
            totals.Add(("ОБЩИЕ ТРЕБОВАНИЯ", quest.Requirements
                .Select((x, i) => new CardEntry($"ТРЕБОВАНИЕ {i + 1}", x)).ToArray()));
        if (quest.Rewards.Count > 0)
            totals.Add(("ОБЩИЕ НАГРАДЫ", quest.Rewards
                .Select((x, i) => new CardEntry($"НАГРАДА {i + 1}", x)).ToArray()));
        y = AddCardGrid(content, y, width, totals);

        if (quest.Other.Count > 0)
            y = AddCard(content, y, width, "ДОПОЛНИТЕЛЬНАЯ ИНФОРМАЦИЯ", quest.Other
                .Select((x, i) => new CardEntry($"ЗАПИСЬ {i + 1}", x)).ToArray());

        if (quest.ImageFiles.Count > 0)
        {
            var gallery = new ImageGalleryPanel(quest.ImageFiles.Distinct(StringComparer.CurrentCultureIgnoreCase).ToList())
            {
                Left = 16,
                Top = y,
                Width = Math.Max(260, width - 32)
            };
            content.Controls.Add(gallery);
            y += gallery.Height + 12;
        }

        FinishDocument(content, y + 8);
    }

    private void RenderAllOverview(bool keepScroll = false)
    {
        BeginDocument(keepScroll, out Panel content, out int width);
        int y = 16;
        string query = _searchBox.Text.Trim();
        var groups = _quests.Where(q => q.Matches(query)).GroupBy(q => q.City)
            .OrderBy(g => g.Key, StringComparer.CurrentCultureIgnoreCase).ToList();
        y = AddCard(content, y, width, "АВТОНОМНЫЙ СПРАВОЧНИК FONLINE",
            new CardEntry("БАЗА", $"В приложении встроено {_quests.Count} записей квестов."),
            new CardEntry("СТРУКТУРА", "В левом дереве квесты сгруппированы по городам и разделам исходного справочника. Раскройте нужный город и выберите квест."),
            new CardEntry("ПОИСК", "Поиск учитывает название, город, NPC, описание, предварительные условия, требования, награды и примечания."),
            new CardEntry("РЕЖИМ РАБОТЫ", "Полностью офлайн. Никаких сетевых обращений и внешних файлов данных.") );
        y = AddCard(content, y, width, "ГОРОДА И РАЗДЕЛЫ", groups
            .Select(g => new CardEntry($"{g.Key.ToUpperInvariant()}  ·  {g.Count()} КВЕСТОВ", "Раскройте этот раздел в дереве слева, чтобы увидеть список квестов."))
            .ToArray());
        FinishDocument(content, y + 8);
    }

    private void RenderCityOverview(string city, bool keepScroll = false)
    {
        BeginDocument(keepScroll, out Panel content, out int width);
        int y = 16;
        string query = _searchBox.Text.Trim();
        List<Quest> cityQuests = _quests.Where(q => string.Equals(q.City, city, StringComparison.CurrentCultureIgnoreCase) && q.Matches(query))
            .OrderBy(q => q.Id).ToList();
        y = AddCard(content, y, width, city.ToUpperInvariant(),
            new CardEntry("КОЛИЧЕСТВО КВЕСТОВ", cityQuests.Count.ToString()),
            new CardEntry("НАВИГАЦИЯ", "Квесты этого раздела находятся дочерними узлами под названием города слева. Выберите нужный квест, чтобы открыть подробную карточку."));
        y = AddCard(content, y, width, "КВЕСТЫ РАЗДЕЛА", cityQuests
            .Select(q => new CardEntry($"#{q.Id}", q.Title)).ToArray());
        FinishDocument(content, y + 8);
    }

    private static string Fallback(string? value) => string.IsNullOrWhiteSpace(value) ? "Не указано" : value;
}

internal sealed record CardEntry(string Caption, string Text);

internal sealed class InfoCard : Panel
{
    private readonly Label _heading;
    private readonly List<(Label Caption, Label Value)> _rows = new();
    private bool _layingOut;

    public InfoCard(string title, IReadOnlyList<CardEntry> entries, bool hero = false)
    {
        BackColor = MainForm.CardColor;
        BorderStyle = BorderStyle.FixedSingle;
        Padding = new Padding(17, 14, 17, 15);
        Width = 700;
        Height = 100;

        _heading = new Label
        {
            Text = title,
            AutoSize = false,
            Font = new Font("Segoe UI", hero ? 13.2F : 10F, FontStyle.Bold),
            ForeColor = MainForm.AccentColor,
            UseMnemonic = false,
            BackColor = Color.Transparent
        };
        Controls.Add(_heading);

        foreach (CardEntry entry in entries)
        {
            var caption = new Label
            {
                Text = entry.Caption,
                AutoSize = false,
                Font = new Font("Segoe UI", 8F, FontStyle.Bold),
                ForeColor = Color.FromArgb(190, 169, 126),
                UseMnemonic = false,
                BackColor = Color.Transparent
            };
            var value = new Label
            {
                Text = entry.Text,
                AutoSize = false,
                Font = new Font("Segoe UI", 9.35F, FontStyle.Regular),
                ForeColor = MainForm.TextColor,
                UseMnemonic = false,
                BackColor = Color.Transparent
            };
            Controls.Add(caption);
            Controls.Add(value);
            _rows.Add((caption, value));
        }

        SizeChanged += (_, _) => LayoutCard();
        LayoutCard();
    }

    private void LayoutCard()
    {
        if (_layingOut || IsDisposed) return;
        _layingOut = true;
        int innerWidth = Math.Max(160, ClientSize.Width - Padding.Horizontal);
        int y = Padding.Top;
        int titleHeight = Measure(_heading.Text, _heading.Font, innerWidth);
        _heading.SetBounds(Padding.Left, y, innerWidth, titleHeight);
        y += titleHeight + 10;

        foreach (var (caption, value) in _rows)
        {
            if (!string.IsNullOrWhiteSpace(caption.Text))
            {
                int capHeight = Measure(caption.Text, caption.Font, innerWidth);
                caption.SetBounds(Padding.Left, y, innerWidth, capHeight);
                caption.Visible = true;
                y += capHeight + 3;
            }
            else
            {
                caption.Visible = false;
            }

            int valueHeight = Measure(value.Text, value.Font, innerWidth);
            value.SetBounds(Padding.Left, y, innerWidth, valueHeight);
            y += valueHeight + 9;
        }

        int desiredHeight = Math.Max(72, y + Padding.Bottom - 6);
        if (Height != desiredHeight) Height = desiredHeight;
        _layingOut = false;
    }

    private static int Measure(string text, Font font, int width)
    {
        if (string.IsNullOrEmpty(text)) return font.Height + 4;
        Size measured = TextRenderer.MeasureText(text, font,
            new Size(Math.Max(80, width), 100000),
            TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPadding);
        return Math.Max(font.Height + 4, measured.Height + 4);
    }
}

internal sealed class ImageGalleryPanel : Panel
{
    private readonly List<Panel> _tiles = new();
    private readonly Label _title;
    private readonly int _tileWidth = 150;
    private readonly int _tileHeight = 82;
    private const int Gap = 10;
    private bool _layout;

    public ImageGalleryPanel(IReadOnlyList<string> fileNames)
    {
        BackColor = MainForm.BackgroundColor;
        _title = new Label
        {
            Text = "НАЗВАНИЯ ОТСУТСТВУЮЩИХ ИЗОБРАЖЕНИЙ",
            ForeColor = MainForm.AccentColor,
            Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleLeft,
            UseMnemonic = false
        };
        Controls.Add(_title);

        foreach (string file in fileNames)
        {
            var tile = new Panel
            {
                BackColor = MainForm.CardAltColor,
                BorderStyle = BorderStyle.FixedSingle,
                Size = new Size(_tileWidth, _tileHeight)
            };
            var symbol = new Label
            {
                Dock = DockStyle.Top,
                Height = 31,
                Text = "▧",
                ForeColor = MainForm.AccentColor,
                Font = new Font("Segoe UI Symbol", 16F, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleCenter
            };
            var name = new Label
            {
                Dock = DockStyle.Fill,
                Text = file,
                ForeColor = MainForm.TextColor,
                Font = new Font("Segoe UI", 8.3F, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleCenter,
                Padding = new Padding(4),
                UseMnemonic = false
            };
            tile.Controls.Add(name);
            tile.Controls.Add(symbol);
            Controls.Add(tile);
            _tiles.Add(tile);
        }

        Width = 700;
        Height = 120;
        SizeChanged += (_, _) => LayoutTiles();
        LayoutTiles();
    }

    private void LayoutTiles()
    {
        if (_layout || IsDisposed) return;
        _layout = true;
        int innerWidth = Math.Max(150, ClientSize.Width - 4);
        _title.SetBounds(0, 0, innerWidth, 26);
        int columns = Math.Max(1, (innerWidth + Gap) / (_tileWidth + Gap));
        for (int i = 0; i < _tiles.Count; i++)
        {
            int col = i % columns;
            int row = i / columns;
            _tiles[i].SetBounds(col * (_tileWidth + Gap), 32 + row * (_tileHeight + Gap), _tileWidth, _tileHeight);
        }
        int rows = _tiles.Count == 0 ? 0 : (int)Math.Ceiling(_tiles.Count / (double)columns);
        Height = 32 + rows * (_tileHeight + Gap) + 4;
        _layout = false;
    }
}

internal sealed class Quest
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string City { get; set; } = "Без указанного города";
    public string Precondition { get; set; } = "";
    public string Giver { get; set; } = "";
    public string Npcs { get; set; } = "";
    public string Description { get; set; } = "";
    public List<string> Restrictions { get; } = new();
    public List<string> Features { get; } = new();
    public List<QuestOption> Options { get; } = new();
    public List<string> Requirements { get; } = new();
    public List<string> Rewards { get; } = new();
    public List<string> Other { get; } = new();
    public List<string> ImageFiles { get; } = new();

    public bool Matches(string query)
    {
        if (string.IsNullOrWhiteSpace(query)) return true;
        string haystack = string.Join("\n", new[]
        {
            Id.ToString(), Title, City, Precondition, Giver, Npcs, Description,
            string.Join(" ", Restrictions), string.Join(" ", Features),
            string.Join(" ", Options.Select(o => o.Title + " " + o.Description + " " + o.Requirements + " " + o.Reward)),
            string.Join(" ", Requirements), string.Join(" ", Rewards),
            string.Join(" ", Other), string.Join(" ", ImageFiles)
        });
        return haystack.Contains(query, StringComparison.CurrentCultureIgnoreCase);
    }
}

internal sealed class QuestOption
{
    public string Title { get; set; } = "Вариант прохождения";
    public string Description { get; set; } = "";
    public string Requirements { get; set; } = "";
    public string Reward { get; set; } = "";
}

internal static class QuestCatalog
{
    private static readonly Regex FieldRegex = new(
        @"(?<![\p{L}\p{N}_])(?<key>Кто выдает|Участвующие NPC|Описание|Особенности|Первый вариант|Второй вариант|Третий вариант|Четвертый вариант|Пятый вариант|Шестой вариант|Седьмой вариант|Восьмой вариант|Девятый вариант|Десятый вариант|Варианты|Требования|Награда|Прохождение)\s*:",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Dictionary<int, string> ImageFileNames = new()
    {
        [6] = "Cat.gif", [7] = "Mola.gif", [8] = "Cap2.gif", [9] = "Jet.gif",
        [11] = "Condomrd.gif", [12] = "Scorp.gif", [13] = "Pump2.gif", [14] = "Oilcan.gif",
        [15] = "Suprtool.gif", [16] = "Deans.gif", [17] = "Knife3.gif", [18] = "Radio3.gif",
        [19] = "Hrifle.gif", [20] = "Hrifle2.gif", [21] = "Syring2.gif", [22] = "Dxboost2.gif",
        [23] = "Lastdrug.gif", [24] = "Iguana.gif", [25] = "Drymeat.gif", [26] = "Schlager.gif",
        [27] = "Stimx.gif", [28] = "Shotgun6.gif", [29] = "Uzi.gif", [30] = "Smgpstle.gif",
        [31] = "Ltharmor.gif", [32] = "Rubrboot.gif", [33] = "Pistol.gif", [34] = "Dcells.gif",
        [35] = "Brsknkls.gif", [36] = "Wrench.gif", [37] = "10mmjhp.gif", [38] = "Beer.gif",
        [39] = "Rubrbod1.gif", [40] = "bott_full.gif", [41] = "Pelt1.gif", [42] = "Sledge.gif",
        [43] = "Iv.gif", [44] = "Healpwdr.gif", [45] = "Fruit.gif", [46] = "Drug_bot.gif",
        [47] = "Spear2.gif", [48] = "Pelt2.gif", [49] = "Condombl.gif", [50] = "Motor.gif",
        [51] = "Brahmin_skin.gif", [52] = "Maxinv.gif", [53] = "Stimpak.gif", [54] = "Docbag2.gif",
        [55] = "Rock.gif", [56] = "Jet2.gif", [57] = "Knife2.gif", [58] = "Hkg11e.gif",
        [59] = "4_7mm.gif", [60] = "Aminigun.gif", [61] = "5mmap.gif", [62] = "Heartpil.gif",
        [63] = "buggy1-0.gif", [64] = "223fmj.gif", [65] = "Gaussptl.gif", [66] = "Rambox1.gif",
        [67] = "Tape_ply.gif", [68] = "Bug.gif", [69] = "Assrifl2.gif", [70] = "762mm.gif",
        [71] = "Grenadeo.gif", [72] = "Plastic.gif", [73] = "Mtlarmr2.gif", [74] = "Minigun.gif",
        [75] = "Grenadep.gif", [76] = "Ssledge2.gif", [77] = "Elockpk2.gif", [78] = "Cbtarmor.gif",
        [79] = "Plasma.gif", [80] = "Vblade.gif", [81] = "Ccells.gif", [82] = "Pwrarmor.gif",
        [83] = "axe1.gif", [84] = "Motion.gif", [85] = "V15comp.gif", [86] = "tube.gif",
        [87] = "Shell2.gif", [88] = "Wknife.gif", [89] = "Flamethr.gif", [90] = "Rock3.gif",
        [91] = "Deagle2.gif", [92] = "Boxglove.gif", [93] = "Gamabeer.gif", [94] = "cigarettes.gif",
        [95] = "Exchip.gif", [96] = "Brain2.gif", [97] = "Dynon.gif", [98] = "Jetanti.gif",
        [99] = "Vminigun.gif", [100] = "M72gauss.gif", [101] = "Robotprt.gif", [102] = "Xander.gif",
        [103] = "Brocflwr.gif", [104] = "Plas2.gif", [105] = "Tesla.gif", [106] = "Science.gif",
        [107] = "Jewel.gif", [108] = "Cprod3.gif", [109] = "Grifle.gif", [110] = "5mmjhp.gif",
        [111] = "Lasergun.gif", [112] = "Gaunt.gif", [113] = "jumpsuit.png", [114] = "Assshot.gif",
        [115] = "Ssshells.gif", [116] = "Rope.gif", [117] = "Docbag7.gif", [118] = "Iguan2.gif",
        [119] = "Sunglass.gif", [120] = "Cosmetic.gif", [121] = "Mpwrfist.gif", [122] = "2mmec.gif",
        [123] = "Cbtarmr2.gif", [124] = "Jackhamr.gif"
    };

    // Номера ссылок на изображения из исходной таблицы сопоставлены с реальными именами файлов.
    // В приложении используются только эти текстовые имена — сами файлы не загружаются.
    private static readonly Dictionary<int, int[]> ImageRefsByQuest = new()
    {
        [145] = new[] { 6, 7, 8, 9 },
        [3100] = new[] { 11, 8 }, [3101] = new[] { 9, 8 }, [3102] = new[] { 12, 8 },
        [3104] = new[] { 13, 14, 15, 16 }, [3105] = new[] { 7, 8 }, [3107] = new[] { 8 },
        [3109] = new[] { 17, 8 }, [3110] = new[] { 9, 8 }, [3111] = new[] { 8 },
        [3112] = new[] { 8 }, [3113] = new[] { 18, 8 }, [3115] = new[] { 19, 20, 8 },
        [3116] = new[] { 21, 22, 23, 8 }, [3117] = new[] { 8 }, [3121] = new[] { 24, 25, 8 },
        [3122] = new[] { 26, 8 }, [3123] = new[] { 27, 8 }, [3124] = new[] { 28, 29, 30, 8 },
        [3125] = new[] { 31, 8 }, [3128] = new[] { 32, 8 }, [3131] = new[] { 33, 8 },
        [3135] = new[] { 9, 8 }, [3137] = new[] { 27, 8 }, [3139] = new[] { 34, 35 },
        [3140] = new[] { 36, 37, 27 }, [3141] = new[] { 37 }, [3142] = new[] { 38, 8 },
        [3145] = new[] { 39, 8 }, [3146] = new[] { 39, 8 }, [3201] = new[] { 40, 8 },
        [3206] = new[] { 41, 8 }, [3213] = new[] { 42 },
        [3223] = new[] { 43, 44, 45, 46, 25, 27, 47, 41, 48 }, [3224] = new[] { 8 },
        [3229] = new[] { 8, 49 }, [3300] = new[] { 34, 50, 14 }, [3302] = new[] { 51, 8 },
        [3303] = new[] { 52, 8 }, [3306] = new[] { 45, 8 }, [3307] = new[] { 8 },
        [3308] = new[] { 8, 53, 54, 55, 56, 57, 35 }, [3600] = new[] { 8 },
        [3604] = new[] { 58, 59, 8 }, [3608] = new[] { 60, 61, 8 }, [4218] = new[] { 8 },
        [4220] = new[] { 8 }, [4228] = new[] { 8 }, [4231] = new[] { 21, 22, 62, 8 },
        [4232] = new[] { 8 }, [4242] = new[] { 14, 15, 50, 8, 63 }, [4244] = new[] { 8 },
        [4246] = new[] { 64 }, [4248] = new[] { 8 }, [4263] = new[] { 8 }, [4265] = new[] { 8 },
        [4266] = new[] { 65 }, [4269] = new[] { 66, 8 }, [4270] = new[] { 8 },
        [4271] = new[] { 67, 68, 69, 70, 71, 72, 73, 74, 75, 76, 77, 78, 79, 80, 81, 82 },
        [4273] = new[] { 8 }, [4274] = new[] { 8 }, [4276] = new[] { 8 }, [4284] = new[] { 8 },
        [4286] = new[] { 8 }, [4292] = new[] { 8 }, [4300] = new[] { 8 }, [4301] = new[] { 8 },
        [4302] = new[] { 8 }, [4303] = new[] { 45 }, [4311] = new[] { 46, 8 }, [4330] = new[] { 18, 8 },
        [4410] = new[] { 102, 103, 22 }, [4411] = new[] { 8 }, [4416] = new[] { 78, 104 },
        [4417] = new[] { 8 }, [4420] = new[] { 8 }, [4421] = new[] { 8 }, [4424] = new[] { 8 },
        [4428] = new[] { 8, 105 }, [4506] = new[] { 77, 106, 16 }, [4601] = new[] { 107 },
        [4602] = new[] { 41, 46, 44 }, [4603] = new[] { 44 }, [4604] = new[] { 106 },
        [4701] = new[] { 14, 8 }, [4702] = new[] { 108, 109, 110, 111, 112 }, [4705] = new[] { 8 },
        [4706] = new[] { 113, 8 }, [4707] = new[] { 8 }, [5387] = new[] { 8 },
        [8802] = new[] { 114, 115, 8, 43, 53, 65, 116 }, [8803] = new[] { 43, 117, 54, 8 },
        [8805] = new[] { 24, 118, 25, 8 }, [8808] = new[] { 54, 53, 11, 8 },
        [8811] = new[] { 8, 15 }, [8813] = new[] { 8, 107, 119, 120 }, [8822] = new[] { 69 },
        [8832] = new[] { 8, 121, 65, 122 }, [8834] = new[] { 8, 99, 100, 123 },
        [8836] = new[] { 8 }, [8841] = new[] { 8, 114 }, [8843] = new[] { 8, 124 },
        [8845] = new[] { 8, 121, 76 }, [8848] = new[] { 8 }
    };

    public static List<Quest> Load()
    {
        // Ручной разбор заголовков устойчив к CRLF/LF, отступам raw string
        // и форматированию исходника редактором.
        string normalized = EmbeddedData.Replace("\r\n", "\n").Replace('\r', '\n');
        string[] lines = normalized.Split('\n');

        var result = new List<Quest>();
        int lineIndex = 0;

        while (lineIndex < lines.Length)
        {
            if (!TryParseHeader(lines[lineIndex], out int id, out string title, out string meta))
            {
                lineIndex++;
                continue;
            }

            int bodyStart = lineIndex + 1;
            int nextHeader = bodyStart;

            while (nextHeader < lines.Length &&
                   !TryParseHeader(lines[nextHeader], out _, out _, out _))
            {
                nextHeader++;
            }

            string body = string.Join("\n", lines, bodyStart, nextHeader - bodyStart);

            var quest = new Quest
            {
                Id = id,
                Title = CleanText(title),
                City = ExtractCity(meta),
                Precondition = Regex.Replace(
                    meta,
                    @"\s*\|?\s*Вкладка\s*:.*$",
                    "",
                    RegexOptions.IgnoreCase).Trim(' ', '|', '.', '\t')
            };

            ParseBody(quest, body);

            if (ImageRefsByQuest.TryGetValue(quest.Id, out int[]? refs))
            {
                foreach (int imageRef in refs)
                {
                    if (ImageFileNames.TryGetValue(imageRef, out string? fileName))
                        quest.ImageFiles.Add(fileName);
                }
            }

            result.Add(quest);
            lineIndex = nextHeader;
        }

        if (result.Count == 0)
            throw new InvalidOperationException(
                "Не найдено ни одной записи во встроенной базе. Проверьте формат блока EmbeddedData.");

        return result;
    }

    private static bool TryParseHeader(
        string line,
        out int id,
        out string title,
        out string meta)
    {
        id = 0;
        title = "";
        meta = "";

        string candidate = line.Trim();
        int firstPipe = candidate.IndexOf('|');
        if (firstPipe <= 0)
            return false;

        string idText = candidate[..firstPipe].Trim();
        if (!int.TryParse(idText, out id) || id < 0 || id > 99999)
            return false;

        int secondPipe = candidate.IndexOf('|', firstPipe + 1);
        if (secondPipe < 0)
        {
            id = 0;
            return false;
        }

        title = candidate.Substring(firstPipe + 1, secondPipe - firstPipe - 1).Trim();
        meta = candidate[(secondPipe + 1)..].Trim();
        return !string.IsNullOrWhiteSpace(title);
    }

    private static string ExtractCity(string meta)
    {
        Match match = Regex.Match(meta, @"Вкладка\s*:\s*([^|]+)", RegexOptions.IgnoreCase);
        return match.Success ? CleanText(match.Groups[1].Value) : "Без указанного города";
    }

    private static void ParseBody(Quest quest, string body)
    {
        MatchCollection fields = FieldRegex.Matches(body);
        QuestOption? currentOption = null;
        int cursor = 0;

        for (int i = 0; i < fields.Count; i++)
        {
            Match field = fields[i];
            string preceding = CleanText(body.Substring(cursor, field.Index - cursor));
            if (!string.IsNullOrWhiteSpace(preceding))
            {
                if (IsRestrictionText(preceding))
                    quest.Restrictions.Add(preceding);
                else
                    quest.Other.Add(preceding);
            }

            int valueStart = field.Index + field.Length;
            int valueEnd = i + 1 < fields.Count ? fields[i + 1].Index : body.Length;
            string value = CleanText(body.Substring(valueStart, valueEnd - valueStart));
            string key = field.Groups["key"].Value;
            cursor = valueEnd;

            if (string.IsNullOrWhiteSpace(value))
                continue;

            if (key.Equals("Кто выдает", StringComparison.OrdinalIgnoreCase))
                quest.Giver = value;
            else if (key.Equals("Участвующие NPC", StringComparison.OrdinalIgnoreCase))
                quest.Npcs = value;
            else if (key.Equals("Описание", StringComparison.OrdinalIgnoreCase))
                quest.Description = AppendText(quest.Description, value);
            else if (key.Equals("Особенности", StringComparison.OrdinalIgnoreCase))
                quest.Features.Add(value);
            else if (key.EndsWith("вариант", StringComparison.OrdinalIgnoreCase))
            {
                currentOption = new QuestOption { Title = key, Description = value };
                quest.Options.Add(currentOption);
            }
            else if (key.Equals("Требования", StringComparison.OrdinalIgnoreCase))
            {
                if (currentOption != null)
                    currentOption.Requirements = AppendText(currentOption.Requirements, value);
                else
                    quest.Requirements.Add(value);
            }
            else if (key.Equals("Награда", StringComparison.OrdinalIgnoreCase))
            {
                if (currentOption != null)
                    currentOption.Reward = AppendText(currentOption.Reward, value);
                else
                    quest.Rewards.Add(value);
            }
            else if (key.Equals("Варианты", StringComparison.OrdinalIgnoreCase))
                quest.Other.Add("Варианты прохождения: " + value);
            else if (key.Equals("Прохождение", StringComparison.OrdinalIgnoreCase))
                quest.Other.Add("Прохождение: " + value);
        }

        string trailing = CleanText(body[cursor..]);
        if (!string.IsNullOrWhiteSpace(trailing))
        {
            if (IsRestrictionText(trailing))
                quest.Restrictions.Add(trailing);
            else
                quest.Other.Add(trailing);
        }
    }

    private static bool IsRestrictionText(string value)
    {
        string trimmed = value.TrimStart();
        return trimmed.StartsWith("Квест не может быть взят", StringComparison.CurrentCultureIgnoreCase)
            || trimmed.StartsWith("Для взятия квеста", StringComparison.CurrentCultureIgnoreCase)
            || trimmed.StartsWith("Требуется интеллект", StringComparison.CurrentCultureIgnoreCase);
    }

    private static string AppendText(string current, string value)
        => string.IsNullOrWhiteSpace(current) ? value : current + "\n" + value;

    private static string CleanText(string value)
    {
        string text = value.Replace("\r", "");
        text = Regex.Replace(text, @"[ \t]*\|[ \t]*", "\n");
        text = Regex.Replace(text, @"[ \t]*\n[ \t]*", "\n");
        text = Regex.Replace(text, @"\n{3,}", "\n\n");
        return text.Trim(' ', '\t', '\n', '|');
    }

    private const string EmbeddedData = """
    145  | Найти журналы Кошачья Лапка  | Вкладка: Кламат
    Кто выдает: Юрасик Долл
    Участвующие NPC: Юрасик Долл
    Описание: Несмотря на свою отвратительную физическую форму, Юрасик все еще желает радоваться половой жизни. Так как он не женат, то единственная радость для него – журналы с порнографическим содержанием. Нужно принести 3 журнала.
    Квест не может быть взят глупыми персонажами, интеллект которых менее 4.
    Первый вариант: Принести три журнала старику, тогда игрок получит свою награду.
    Требования: 3 журнала
    Награда: +150 опыта; +5 карма; 50 монет
    Второй вариант: Если навык красноречия более 30, можно принести только один журнал.
    Требования: Навык красноречия более 30; 1 журнал
    Награда: +150 опыта; +5 карма; 50 монет
    Третий вариант: Для этого варианта у игрока должна быть наркотическая зависимость, 1 джет и навык красноречия более 30.
    Требования: Навык красноречия более 30; наркотическая зависимость; 1 джет
    Награда: +500 опыта; -30 карма; 50 монет
    3040  | Найти старый заброшенный склад  | Вкладка: Поиск заброшенного склада
    Кто выдает: Старик
    Участвующие NPC: Старик
    Описание: Старик просит найти его дочь-наркоманку, чтобы проститься с ней перед своей смертью. Взамен он обещает рассказать о местонахождении заброшенного склада. Квест имеет несколько стадий и определенные требования для прохождения.
    В исходной записи упоминается отдельное обсуждение прохождения на форуме; ссылка в автономную копию не включена.
    3100  | Леанна попросила вас принести это. Обещала вознаградить  | Вкладка: Яма
    Кто выдает: Леанна
    Участвующие NPC: Леанна, Китти
    Описание: Леанна просит принести вас "кое-что" для "кое-кого". Под этим загадочным товаром подразумевается партия контрацепции, которую нужно принести из Нью-Рено. Квест циклический.
    Квест не может быть взят глупыми персонажами, интеллект которых менее 4.
    Первый вариант: Принести 5 презервативов от Китти.
    Требования: 5 презервативов
    Награда: +1000 опыта; +1 репутации Ямы; 500 монет
    3101  | Избавьте Мамочку от присутствия Вирджинии  | Вкладка: Яма
    Кто выдает: Мама
    Участвующие NPC: Мама, Вирджиния
    Описание: "Мамочке" очень докучает шлюха Вирджиния. Она просит вас о том, чтобы вы решили эту проблему и прогнали проститутку. С помощью денег, красноречия, наркотиков или собственной привлекательности – решать только вам.
    Квест не может быть взят глупыми персонажами, интеллект которых менее 4.
    Первый вариант: Уговорить уйти Вирджинию за джет.
    Требования: 1 джет
    Награда: +600 опыта; +2 репутации Ямы; +5 карма
    Второй вариант: Уговорить уйти Вирджинию за деньги.
    Требования: 100 монет
    Награда: +600 опыта; +2 репутации Ямы; +5 карма
    Третий вариант: Уговорить уйти Вирджинию, если вы привлекательны.
    Требования: Наличие перка «Привлекательность»
    Награда: +600 опыта; +2 репутации Ямы; +5 карма
    Четвертый вариант: Уговорить уйти Вирджинию при помощи своих ораторских способностей.
    Требования: Навык красноречия 30 и более
    Награда: +600 опыта; +2 репутации Ямы; +5 карма
    3102  | Принесите Маме 4 хвоста скорпиона  | Вкладка: Яма
    Кто выдает: Мама
    Участвующие NPC: Мама
    Описание: Для приготовления фирменной похлебки Маме нужны несколько хвостов скорпионов. Принесите их ей, она вас бесплатно покормит и отблагодарит.
    Квест не может быть взят глупыми персонажами, интеллект которых менее 4.
    Первый вариант: Принести 4 хвоста радскорпионов Мамочке.
    Требования: 4 хвоста радскорпиона
    Награда: +30 очков жизней; +150 опыта
    3103  | Избавтесь от призрака!  | Вкладка: Яма
    Кто выдает: Псих
    Участвующие NPC: Псих, Призрак, Смитти, Леанна, Мальчик, Клифф
    Описание: Какой-то псих просит вас избавить город от древнего зла, которой проснулось недавно в виде призрака. Призрак оказывается настолько неуязвимым, что ваши атаки для него ничего не значат. Если узнать у людей, как бороться с призраком, то можно успешно разрешить эту головоломку.
    Первый вариант: Использовать пузырь на призраке.
    Требования: Квест не может быть взят глупыми персонажами, интеллект которых менее 4.
    Награда: +25 опыта за совет Мамы; +25 опыта за совет Леанны; +500 опыта; +50 кармы
    3104  | Почините Мистера Хенди  | Вкладка: Яма
    Кто выдает: Смитти
    Участвующие NPC: Смитти, Мистер Хенди, Вик, Рамирес
    Описание: Смитти просит починить Мистера Хенди, своего робота. При выяснении, там не хватает некоторых деталей.
    Особенности: Если во время выполнения квеста обратиться к Вику, то за 2000 монет он подкинет всякого мусора, но так робота вам не починить. Машинное масло и суперремнабор можно взять у Рамиреса, в Модоке, но он попросит мотор и 100 больших ядерных батареек за масло и 3000 монет за суперремнабор. После прохождения этого квеста будет недоступен квест «Найдите батарейки и мотор для Хосе Рамиреса», а также пропадет возможность купить у него набор.
    Квест не может быть взят глупыми персонажами, интеллект которых менее 4.
    Первый вариант: Чините робота при помощи знаний в области ремонта и инструментов.
    Требования: Навык ремонта 60 и более; машинное масло; суперремнабор; детали
    Награда: +100 опыта за починку; +1 репутации Ямы; +2000 опыта; +5 кармы
    3105  | Доставьте коктейль Молотова  | Вкладка: Яма
    Кто выдает: Лара
    Участвующие NPC: Лара, Джеймс
    Описание: Лара просит принести вам 5 коктейлей Молотова Джеймсу.
    Квест не может быть взят глупыми персонажами, интеллект которых менее 4.
    Первый вариант: Принесите коктейли Джеймсу.
    Требования: Карма на момент взятия квеста ниже 15; 5 коктейлей Молотова
    Награда: +500 опыта за доставку Джеймсу; +500 опыта; 500+200 монет
    3107  | Дать Джою денег на рост  | Вкладка: Яма
    Кто выдает: Джой
    Участвующие NPC: Джой
    Описание: Джою нужны некоторые капиталовложения в свое дело. Вложив в него небольшую сумму нужно вернуться чуть позже, чтоб собрать проценты и свою сумму с жалкого наркомана.
    Квест не может быть взят глупыми персонажами, интеллект которых менее 4.
    Первый вариант: Дайте деньги Джою в долг и вернитесь чуть позже за ними.
    Требования: 500 монет
    Награда: +100 опыта; 700 монет
    3109  | Достать 3 боевых ножа для Джоя  | Квест «Дать Джою денег на рост» должен быть выполнен. Вкладка: Яма
    Кто выдает: Джой
    Участвующие NPC: Джой
    Описание: Джой со своими ребятами недавно сцепились с какими-то отморозками и понесли потери в виде оружия. Помогите ему восполнить запасы рабочего инструментария.
    Особенности: Если во время диалога с Джоем вы пошлете его куда подальше с его ножами, то квест будет провален и пройти его вы не сможете. Еще можно попробовать впарить Джою обычные ножи, но он их не возьмет.
    Квест не может быть взят глупыми персонажами, интеллект которых менее 4.
    Первый вариант: Принести ножи Джою.
    Требования: 3 боевых ножа
    Награда: +250 опыта; 500 монет
    3110  | Принести партию джета Джою  | Квест «Дать Джою денег на рост» должен быть выполнен. Вкладка: Яма
    Кто выдает: Джой
    Участвующие NPC: Джой, Иисус Мордино
    Описание: У Джоя кончились запасы джета. Он просит вам принести новую партию от Мордино, отправившись в Нью-Рено. Мордино потребует 1000 монет за джет.
    Особенности: Если вы откажетесь от поставки, то квест будет провален и пройти его вы не сможете. Партия джета может быть куплена у Мордино, но какие именно 10 джета после этого вы принесете Джою – не имеет значения.
    Квест не может быть взят глупыми персонажами, интеллект которых менее 4.
    Первый вариант: Выполните поставку джета.
    Требования: 10 джета; 1000 монет за партию
    Награда: +1500 опыта; -10 кармы; 1500 монет
    3111  | Поговорить с Ларой за Джоя  | Вкладка: Яма
    Кто выдает: Джой
    Участвующие NPC: Джой, Лара
    Описание: Один из самых элементарных квестов. Нужно всего лишь пробежаться к Ларе, поговорить с ней и вернуться обратно к Джою.
    Особенности: Квест может быть взят сразу после начала выполнения квеста «Принести партию джета Джою» и даже если вы отказались от его выполнения. Если вы сразу не согласитесь помогать Джою с Ларой, то квест будет провален и вы не сможете его завершить.
    Первый вариант: Пойдите и поговорите с Ларой.
    Требования: Квест не может быть взят глупыми персонажами, интеллект которых менее 4.
    Награда: +100 опыта; 50 монет
    3112  | Верните Джою должок Флика  | Квест «Поговорить с Ларой за Джоя» должен быть выполнен. Вкладка: Яма
    Кто выдает: Джой
    Участвующие NPC: Джой, Флик
    Описание: Джой сообщает, что один козел, по имени Флик, работающий на Фреда, задолжал ему две тысячи. Неплохой денек, чтоб выбить долг.
    Особенности: Если вы сразу не согласитесь помогать Джою с Фликом, то квест будет провален и вы не сможете его завершить. Если вы нападете на Флика, то тоже провалите квест.
    Квест не может быть взят глупыми персонажами, интеллект которых менее 4.
    Первый вариант: Заметить, как Флик прячет деньги и отобрать у него их.
    Требования: Восприятие больше 6; 2000 монет
    Награда: -5 кармы; +200 опыта; 2000 монет
    Второй вариант: Заплатить за Флика долг.
    Требования: 2000 монет
    Награда: +5 кармы; +100 опыта за оплату долга; +200 опыта
    3113  | Почините рации Джеймса  | Вкладка: Яма
    Кто выдает: Джеймс
    Участвующие NPC: Джеймс, Вик
    Описание: У Джеймса завалялись старые довоенные рации. Он хочет, чтобы вы сходили в Кламат, починили их и вернули обратно несколько целых экземпляров.
    Особенности: Рации можно и починить самому, не обязательно для этого куда-то идти.
    Квест не может быть взят глупыми персонажами, интеллект которых менее 4.
    Первый вариант: Принесите одну рацию Джеймсу. Требования: У Джеймса не должно быть целых раций; 1 рация. Награда: +300 опыта; 350 монет
    Второй вариант: Принесите две рации Джеймсу. Требования: У Джеймса не должно быть целых раций; 2 рации. Награда: +350 опыта; +1 репутации Ямы; 400 монет
    Третий вариант: Принесите все десять целых раций Джеймсу. Требования: У Джеймса не должно быть целых раций; 10 раций. Награда: +1200 опыта; +1 репутации Ямы; 700 монет
    3115  | Достаньте охотничью винтовку для Джеймса  | Вкладка: Яма
    Кто выдает: Джеймс
    Участвующие NPC: Джеймс
    Описание: Джеймс на охоте потерял свою охотничью винтовку. Если вы принесете ему новую, то он будет несказанно рад и отблагодарит вас.
    Квест не может быть взят глупыми персонажами, интеллект которых менее 4.
    Первый вариант: Принесите Джеймсу обычную охотничью винтовку. Требования: У Джеймса не должно быть охотничьих винтовок; 1 винтовка. Награда: +400 опыта; 400 монет
    Второй вариант: Принесите Джеймсу охотничью винтовку с прицелом. Требования: У Джеймса не должно быть охотничьих винтовок; 1 винтовка с прицелом. Награда: +500 опыта; 500 монет
    3116  | Найдите наркоты для Джеймса  | Вкладка: Яма
    Кто выдает: Джеймс
    Участвующие NPC: Джеймс
    Описание: Если вы спросите у Джеймса о возможности продажи им наркотиков, то он ответит, что такого товара у него в наличии нет, но он с удовольствием приобретет такую для последующей продажи различного рода клиентам.
    Квест не может быть взят глупыми персонажами, интеллект которых менее 4.
    Первый вариант: Принесите Джеймсу стандартный набор наркотиков.
    Требования: У Джеймса не должно быть Ментата, Баффаута и Психо; по 1 каждого
    Награда: +100 опыта; +1 репутации Ямы; 600 монет
    3117  | Соберите плату у торговцев за товары Джеймса  | Вкладка: Яма
    Кто выдает: Джеймс
    Участвующие NPC: Джеймс, Фред, Мама, Леанна
    Описание: Джеймсу задолжали денег местные торговцы. Пройдитесь по должникам и соберите дань, после чего принесите ее Джеймсу.
    Особенности: Если вы скажете Маме, что та должна не 800 монет, а больше, то у вас упадет карма, -5 за 1000 монет и -10 за 2000 монет. Просто отдать деньги не получится, нужно обойти всех торговцев. Но полученную сумму можно и не возвращать Джеймсу, а оставить себе, он не обидится.
    Квест не может быть взят глупыми персонажами, интеллект которых менее 4.
    Первый вариант: Собрать дань и принести Джеймсу деньги.
    Требования: Уровень персонажа выше 2; 400, 500 и 800 монет
    Награда: +400 опыта; 1500 монет
    3121  | Мясо от Дантонов  | Вкладка: Яма
    Кто выдает: Джеймс
    Участвующие NPC: Джеймс, Дантон
    Описание: Джеймс по горло в делах, поэтому ему некогда ездить за мясом в Кламат. Помогите ему с доставкой еды и он отблагодарит вас.
    Особенности: Если вы сразу откажетесь от квеста, то больше не сможете его пройти.
    Квест не может быть взят глупыми персонажами, интеллект которых менее 4.
    Первый вариант: Сходить в Кламат, забрать еду и донести ее обратно Джеймсу.
    Требования: 20 мяса и 30 другого товара
    Награда: +300 опыта; +1 репутации Ямы; 300 монет
    3122  | Самогон от Виски Боба  | Вкладка: Яма
    Кто выдает: Джеймс
    Участвующие NPC: Джеймс, Боб
    Описание: Джеймс продаст вам самогон, но после того, как вы сами за ним сходите в Кламат, к Виски Бобу. Принесите партию и Джеймс отблагодарит вас. Партия стоит 250 монет.
    Особенности: Если у Виски Боба не окажется более 50 самогона, то вам придется выполнить квест «Найдите кристаллизированую воду для завода Виски Боба».
    Квест не может быть взят глупыми персонажами, интеллект которых менее 4.
    Первый вариант: Принести партию самогона от Виски Боба.
    Требования: 50 самогона; 250 монет за партию
    Награда: +600 опыта; +1 репутации Ямы; 600 монет
    3123  | Медпомощь из Реддинга  | Вкладка: Яма
    Кто выдает: Джеймс
    Участвующие NPC: Джеймс, Доктор
    Описание: Джеймс как обычно занят, поэтому его работу можете выполнить и вы, всего лишь прогулявшись к Реддингу. Закупите у доктора партию стимпаков и принесите ее Джеймсу.
    Квест не может быть взят глупыми персонажами, интеллект которых менее 4.
    Первый вариант: Принести партию медикаментов из Реддинга.
    Требования: Уровень персонажа выше 2; 10 стимпаков; 1500 монет за партию
    Награда: +300 опыта; +1 репутации Ямы; 1900 монет
    3124  | Поставки оружия для Джеймса  | Вкладка: Яма
    Кто выдает: Джеймс
    Участвующие NPC: Джеймс, Элдридж
    Описание: Джеймсу как обычно не хватает времени, поэтому, не удивляйтесь, он снова вас пошел куда-нибудь за чем-нибудь. На этот раз – в Нью-Рено за оружием. Купить его можно у Элдриджа.
    Квест не может быть взят глупыми персонажами, интеллект которых менее 4.
    Первый вариант: Принести оружие из Нью-Рено.
    Требования: Уровень персонажа выше 2; 1 каждого вида; 3000 монет за партию
    Награда: +350 опыта; +1 репутации Ямы; 3500 монет
    3125  | Джеймс ждет кожаную броню из Модока  | Вкладка: Яма
    Кто выдает: Джеймс
    Участвующие NPC: Джеймс, Балтас
    Описание: Джеймсу нужно, чтобы кто-то сходил в Модок и принес парочку бронекомплектов. Этим "кто-то" являетесь именно вы.
    Квест не может быть взят глупыми персонажами, интеллект которых менее 4.
    Первый вариант: Принести броню из Модока.
    Требования: Уровень персонажа выше 2; 1 кожаная броня
    Награда: +1000 опыта; +1 репутации Ямы; 2000 монет
    3128  | Кирзачи для Смитти  | Вкладка: Яма
    Кто выдает: Смитти
    Участвующие NPC: Смитти
    Описание: Смитти "попил пивка" и в виде приключений на свою задницу нашел злого волка. Убежать-то он успел, а вот сапоги там остались. Поэтому нужно принести новые.
    Квест не может быть взят глупыми персонажами, интеллект которых менее 4.
    Первый вариант: Принести обувь для Смитти.
    Требования: 1 пара обуви
    Награда: +150 опыта; +1 репутации Ямы; 100 монет
    3130  | Лара любит негодяев  | Вкладка: Яма
    Кто выдает: Лара
    Участвующие NPC: Лара
    Описание: Простая проверка на то, что значение кармы вашего персонажа отрицательное. Это нужно для вступления в банду Лары.
    Квест не может быть взят глупыми персонажами, интеллект которых менее 4.
    Первый вариант: Показать Ларе, что вы злой.
    Требования: Карма ниже 0
    Награда: Доверие Лары
    3131  | Посылка для Джоя  | Квест «Лара любит негодяев» должен быть выполнен. Вкладка: Яма
    Кто выдает: Лара
    Участвующие NPC: Лара, Джой
    Описание: Лара находит в Джое своего помощника и просит вас передать ему пистолет.
    Квест не может быть взят глупыми персонажами, интеллект которых менее 4.
    Первый вариант: Отнести пистолет Джою.
    Требования: 1 пистолет
    Награда: +200 опыта; +1 репутации Ямы; 100 монет
    3132  | Шпион Лары  | Квест «Посылка для Джоя» должен быть выполнен. Вкладка: Яма
    Кто выдает: Лара
    Участвующие NPC: Лара, Джошуа, Родригес
    Описание: Лара просит пронюхать, чем же заняты представители Братства Стали. Спрашивать нужно у Джошуа и Родригеса, они дадут кое-какие ответы на этот волнующий Лару вопрос.
    Квест не может быть взят глупыми персонажами, интеллект которых менее 4.
    Первый вариант: Выяснить, чем занимается Братство Стали в Дене.
    Требования: Уровень персонажа выше 2
    Награда: Информация для Лары; +150 опыта; +1 репутации Ямы; 500 монет
    3134  | Вступить в банду Лары  | Квест «Лара любит негодяев» должен быть выполнен. Вкладка: Яма
    Кто выдает: Лара
    Участвующие NPC: Лара
    Описание: После того, как вы получите доверие, нужно будет поговорить с Ларой по поводу вступления в банду.
    Первый вариант: Показать Ларе, что вы злой.
    Требования: Квест не может быть взят глупыми персонажами, интеллект которых менее 4
    Награда: Членство в банде Лары
    3135  | Наркокурьер из Дена  | Вкладка: Яма
    Кто выдает: Флик
    Участвующие NPC: Флик, Иисус Мордино
    Описание: Флик отправляет вас за партией наркотиков в Нью-Рено и просит, чтобы вы ничего не говорили об этом Фреду.
    Особенности: Если вы откажетесь от поставки, то квест будет провален и пройти его вы не сможете. Партия джета может быть куплена у Мордино, но какие именно 10 джета после этого вы принесете Флику – не имеет значения.
    Квест не может быть взят глупыми персонажами, интеллект которых менее 4.
    Первый вариант: Принести партию наркотиков из Рено.
    Требования: 10 джета; 1500 монет за партию
    Награда: +1200 опыта; -5 кармы; 2500 монет
    3137  | Пополнить запас стимпаков для Фреда  | Вкладка: Яма
    Кто выдает: Фред
    Участвующие NPC: Фред
    Описание: Фред продает стимпаки, но в данный момент они у него отсутствуют. Принеси ему немного и получишь за это вознаграждение.
    Особенности: Квест циклический.
    Квест не может быть взят глупыми персонажами, интеллект которых менее 4.
    Первый вариант: Принести 3 стимулятора для Фреда.
    Требования: У Фреда не должно быть стимуляторов; 3 стимулятора
    Награда: +200 опыта; 600 монет
    3138  | Вор в баре  | Вкладка: Яма
    Кто выдает: Леанна
    Участвующие NPC: Леанна, Постоянный клиент
    Описание: В баре Леанны завелся карманник. Помогите девушке найти злодея и при помощи своего восприятия, либо навыка воровства, вычислить грабителя.
    Особенности: Если вы сразу откажетесь от квеста, то больше не сможете его пройти. Не понятно почему, но чтобы взять квест нужно восприятие более 6, но чтобы пройти его будет достаточно и 4.
    Квест не может быть взят глупыми персонажами, интеллект которых менее 4.
    Первый вариант: Если вы тоже владеете навыками воровства, то сразу заподозрите вора.
    Требования: Уровень персонажа выше 2; восприятие выше 6 при взятии; навык воровства более 65
    Награда: +200 опыта; +2 репутации Ямы; 500 монет
    Второй вариант: С помощью своего развитого восприятия вы замечаете, как карманник в очередной раз проделывает свое черное дельце.
    Требования: Уровень персонажа выше 2; восприятие выше 6 при взятии; восприятие выше 3 при выполнении
    Награда: +200 опыта; +2 репутации Ямы; 500 монет
    3139  | Батарея Смитти  | Вкладка: Яма
    Кто выдает: Смитти
    Участвующие NPC: Смитти
    Описание: Для опытов Смитти понадобилась атомная батарейка. Принесите ему ее и он вас наградит.
    Особенности: Если вы сразу откажетесь от квеста, то больше не сможете его пройти.
    Квест не может быть взят глупыми персонажами, интеллект которых менее 4.
    Первый вариант: Принести большую атомную батарейку для опытов Смитти.
    Требования: 1 большая атомная батарейка
    Награда: +500 опыта; +1 репутации Ямы; 1 монета
    3140  | Ремонтный ключ Смитти  | Вкладка: Яма
    Кто выдает: Смитти
    Участвующие NPC: Смитти
    Описание: Какая-то сволочь украла у Смитти его разводной ключ. Вашей задачей является доставка нового ключа к его заказчику.
    Особенности: Если вы сразу откажетесь от квеста, то больше не сможете его пройти.
    Квест не может быть взят глупыми персонажами, интеллект которых менее 4.
    Первый вариант: Принести гаечный ключ для Смитти.
    Требования: 1 гаечный ключ
    Награда: +500 опыта; +1 репутации Ямы; 20 монет и 1 предмет
    3141  | Оружейник Смитти  | Вкладка: Яма
    Кто выдает: Смитти
    Участвующие NPC: Смитти, Вик
    Описание: Смитти мог бы изготавливать пули, если вы узнаете, как именно это можно делать. Вик знает ответ на вопросы Смитти, но их нужно усвоить и понимать смысл всех его научных рассказов.
    Особенности: Если вы сразу откажетесь от квеста, то больше не сможете его пройти.
    Квест не может быть взят глупыми персонажами, интеллект которых менее 4.
    Первый вариант: Узнать рецепт изготовления пуль у Вика для Смитти.
    Требования: Уровень персонажа выше 2; навык науки более 39 для усвоения лекции Вика
    Награда: +1000 опыта; +1 репутации Ямы; 48 патронов
    3142  | Дегустатор Леанны  | Вкладка: Яма
    Кто выдает: Леанна
    Участвующие NPC: Леанна, Боб
    Описание: Если вы харизматичны, то при покупке спиртного можете возразить по поводу высокой цены спиртного. Тогда Леанна поделится с вами своей проблемой насчет неконкурентоспособности.
    Особенности: У Леанны должно быть пиво в наличии, иначе нельзя будет спросить о том, почему цена так завышена. Если вы сразу откажетесь от квеста, то больше не сможете его пройти.
    Квест не может быть взят глупыми персонажами, интеллект которых менее 4.
    Первый вариант: Купить виски у Боба для Леанны.
    Требования: Обаяние выше 6 при взятии; 10 виски; 50 монет за партию
    Награда: +200 опыта; +1 репутации Ямы; 250 монет
    3143  | Сухой закон  | Квест «Дегустатор Леанны» должен быть выполнен. Этот квест нужно брать сразу после выполнения предыдущего! Вкладка: Яма
    Кто выдает: Леанна
    Участвующие NPC: Леанна, Боб
    Описание: Продегустировав партию Боба, Леанна так и не выяснила причину столь низкой цены алкоголя, несмотря на то, что он был столь же качественным, как и обычный, дорогой. Чтобы выяснить секрет она посылает вас разузнать о тайных технологиях алкогольного мастера.
    Особенности: Если вы сразу откажетесь от квеста, то больше не сможете его пройти.
    Квест не может быть взят глупыми персонажами, интеллект которых менее 4.
    Первый вариант: При помощи навыка красноречия и приятного общения нужно разговорить Боба и узнать секрет дешевого производства алкоголя.
    Требования: Навык красноречия выше 64; 30 монет на угощение Боба
    Награда: +320 опыта; +1 репутации Ямы; 300 монет
    Второй вариант: Самый лучший способ выпытать информацию – напоить до синевы. Виски Боб тому не исключение!
    Требования: 130 монет на угощение Боба
    Награда: +320 опыта; +1 репутации Ямы; 300 монет
    3144  | Святотатство в церкви  | Вкладка: Яма
    Кто выдает: Клифф
    Участвующие NPC: Клифф, Наркоторговец
    Описание: Клифф обеспокоен одной проблемой. Эта проблема – торгующий наркотиками в храме наркодилер. Прогоните его, используя самый подходящий для вас вариант. Красноречие, авторитет, сила, деньги, секс – что из этого использовать на нечестивом барыге, решать только вам.
    Особенности: Если вы ввяжетесь в драку, то квест будет провален; более того, Клифф перестанет с вами разговаривать и попросит покинуть место. Этот квест можно пройти даже с низким интеллектом.
    Варианты: Выгнать дилера при помощи красноречия (уровень выше 1, красноречие выше 70); выгнать дилера, сказав, что вы в банде Лары (уровень выше 1, состоять в банде); выгнать дилера силой (уровень выше 1, сила выше 8); заплатить дилеру (уровень выше 1, 1000 монет); женский пол — сексуальный вариант.
    Награда по доступным вариантам: +800 опыта; +2 репутации Ямы; +1 к сексуальному опыту
    3145  | Кукольный работорговец  | Вкладка: Яма
    Кто выдает: Великий Ананиус
    Участвующие NPC: Великий Ананиус
    Описание: Ананиусу для своих «сеансов любви» нужны резиновые куклы.
    Особенности: С каждым сеансом кукла изнашивается. Куклы хватит на 50 сеансов.
    Квест не может быть взят глупыми персонажами, интеллект которых менее 4.
    Первый вариант: Доставить куклу Ананиусу.
    Требования: Уровень персонажа выше 2; 1 кукла
    Награда: +400 опыта; 500 монет
    3146  | Кукольный работорговец (повторно)  | Квест «Кукольный работорговец» должен быть выполнен. Вкладка: Яма
    Кто выдает: Великий Ананиус
    Участвующие NPC: Великий Ананиус
    Описание: Та кукла уже износилась. Пора заменить оборудование для новых сеансов.
    Квест не может быть взят глупыми персонажами, интеллект которых менее 4.
    Первый вариант: Доставить еще одну куклу Ананиусу.
    Требования: Уровень персонажа выше 2; 1 кукла
    Награда: +300 опыта; 400 монет
    3201  | Найдите кристаллизированую воду для завода Виски Боба  | Вкладка: Кламат
    Кто выдает: Боб
    Участвующие NPC: Боб, Мелинда, Гарри
    Описание: Когда вы приедете к Бобу за партией самогона для Джеймса и у него не окажется товара, нужно будет помочь Бобу с сырьем.
    Особенности: Во время выполнения этого квеста Мелинда может направить вас к веселому Гарри. После выполнения у Боба появится 200 самогона, этого достаточно, чтобы 4 раза выполнить квест «Самогон от Виски Боба».
    Квест не может быть взят глупыми персонажами, интеллект которых менее 4.
    Первый вариант: Помогите Бобу сырьем из ГУ.
    Требования: 20 единиц сырья; 200 монет за партию
    Награда: +300 опыта; 400 монет
    3206  | Распродажа шкур  | Вкладка: Кламат
    Кто выдает: Смайли
    Участвующие NPC: Смайли, Балтас
    Описание: У Смайли завалялось много шкур, которые можно хорошо продать. Купите у него подешевле и продайте в Модоке подороже.
    Квест не может быть взят глупыми персонажами, интеллект которых менее 4.
    Первый вариант: Продать партию шкур.
    Требования: Навык торговли более 80; у Смайли должно быть более 59 шкур гекко; 60 шкур; 1600 монет за партию
    Награда: +400 опыта; 2000 монет
    3210  | Убить выводок Гекко  | Вкладка: Кламат
    Кто выдает: Смайли
    Участвующие NPC: Смайли
    Описание: Нужно собрать определенную группу людей и уничтожить выводок гекко.
    Особенности: Этот квест можно пройти даже с низким интеллектом.
    Требования: По стандартным настройкам группа от 3 до 6 человек; уровень персонажей ниже четвертого.
    3213  | Пасти браминов  | Вкладка: Кламат
    Кто выдает: Торр
    Участвующие NPC: Торр
    Описание: Торр просит вас помочь охранять ему браминов от различного рода монстров.
    Особенности: Время между атаками составляет от 30 до 40 игровых минут. Уровень мобов равен половине уровня игрока, не может быть менее 2 и более 30. Количество мобов за одну атаку рассчитывается по формуле УровеньИгрока/3+3. Этот квест можно пройти даже с низким интеллектом.
    Требования: Помочь Торру охранять браминов.
    Награда: Опыт рассчитывается по формуле 500*(1-умерших браминов/живых браминов); +200 опыта, если все брамины останутся живы.
    3215  | Проучить алкоголика  | Вкладка: Кламат
    Кто выдает: Джо
    Участвующие NPC: Джо, Дантон
    Описание: Джо обещает вам парочку рукопашных приемов, если вы докажите, что на что-то способны.
    Особенности: Этот квест можно пройти даже с низким интеллектом.
    Требования: Проучить Дантона.
    Награда: +10% навыка рукопашного боя; +200 опыта
    3223  | Спасти траппера Брайана  | Вкладка: Кламат
    Кто выдает: Эмма
    Участвующие NPC: Эмма, Брайан Острое Копьё
    Описание: Вы встречаете очень расстроенную женщину, которая горюет по пропаже своего любимого человека, траппера Брайана. Помогите ей.
    Особенности: Если при взятии квеста вы нахамите Эмме, то карма понизится на 5 и квест будет провален. Этот квест можно пройти даже с низким интеллектом.
    Прохождение: Полечить Брайана рад-эвеем, если он еще заражен. Затем передать Эмме привет от Брайана. Есть несколько вариантов диалога: стандартное сообщение, вариант при интеллекте выше 5, вариант если Брайан здоров, ложь о смерти Брайана; для некоторых реплик требуется красноречие выше 49. Ложные варианты могут провалить квест и снизить карму.
    Награда: +500 опыта от Брауна; +10 карма; +5 карма если отказаться от подарков. За разговоры с Эммой и Брайаном: +100–250 опыта; +200 опыта за доклад; репутация Кламата ±1; карма ±5 или -10 в зависимости от выбора.
    3224  | Найти работницу  | Вкладка: Кламат
    Кто выдает: Салли
    Участвующие NPC: Салли, Вирджиния
    Описание: Одна из работниц Салли решила выйти замуж, поэтому нужно подыскать ей замену. Но так как в Кламате все друг друга знают, то почему бы не поискать в других городах?
    Квест не может быть взят глупыми персонажами, интеллект которых менее 4.
    Требования: Навык красноречия на момент взятия квеста должен быть более 24.
    Награда: +200 опыта за согласие Вирджинии; +500 опыта; +2 репутации Кламата; 450 монет
    3229  | Любовь зла  | Вкладка: Кламат
    Кто выдает: Вероничка
    Участвующие NPC: Вероничка, Уильям Смит
    Описание: Вероничка сегодня не сможет сходить со своим любимым, Уильямом, в бар, потому что ее заняли караванщики из Арройо. Просто скажите мужу о сегодняшней занятости его возлюбленной.
    Особенности: О работе можно спросить и у других работниц, но они не помогут.
    Первый вариант: Вежливо сообщить Смиту, что любимая не сможет пойти с ним в бар.
    Требования: Квест не может быть взят глупыми персонажами, интеллект которых менее 4.
    Награда: +5 карма; +50 опыта; +1 репутация Кламата; +150 опыта за уведомление Веронички
    Второй вариант: Грубо, но правдиво сообщить Смиту о работе возлюбленной.
    Награда: -5 карма; +50 опыта; +150 опыта за уведомление Веронички
    Третий вариант: Послать Вероничку.
    Награда: -5 карма; -1 репутация Кламата; +150 опыта
    3300  | Найдите батарейки и мотор для Хосе Рамиреса  | Квест доступен только во время выполнения квеста «Почините Мистера Хенди». Вкладка: Модок
    Кто выдает: Рамирес
    Участвующие NPC: Рамирес
    Описание: Хосе не против достать для вас машинного масла, но только если вы принесете ему батарейки и мотор.
    Особенности: Этот квест не требует интеллектуальных способностей персонажа, но квест «Почините Мистера Хенди» глупый персонаж взять не сможет.
    Требования: 100 больших батареек; 1 мотор
    Награда: +500 опыта; 1 машинное масло
    3302  | Шкуры браминов для Балтаса  | Вкладка: Модок
    Кто выдает: Балтас
    Участвующие NPC: Балтас, Смайли
    Описание: Если вы обладаете торговыми навыками, то просто транспортируйте партию шкур браминов из Кламата в Модок и получите за это вознаграждение.
    Квест не может быть взят глупыми персонажами, интеллект которых менее 4.
    Требования: Во время взятия квеста навык торговли должен быть выше 65; 15 шкур (партия)
    Награда: +1000 опыта; 1500 монет
    3303  | Кожанки от Балтаса  | Вкладка: Модок
    Кто выдает: Балтас
    Участвующие NPC: Балтас, Саджаг, Джеймс
    Описание: Балтас просит вас продать куртки в Кламате и Дене. И получить за это свои деньги, соответственно.
    Квест не может быть взят глупыми персонажами, интеллект которых менее 4.
    Требования: Навык торговли выше 65; 20 курток; 4000 монет за партию
    Награда: +2000 опыта; 500 монет
    3306  | За капустой!  | Вкладка: Модок
    Кто выдает: Джо
    Участвующие NPC: Джо, Фермер
    Описание: Джо просит вас сходить на ферму и собрать урожай.
    Особенности: Для взятия квеста карма персонажа должна быть выше 100.
    Первый вариант: Бороться с крысой, которая утащила капусту.
    Требования: Уровень персонажа выше 1; 10 единиц
    Награда: -20 очков жизней во время выполнения; +50 опыта во время выполнения; +2 уровня отравления во время выполнения; +200 опыта за выполнение; 10 монет
    Второй вариант: Отпустить первую крысу и потом бороться со всем стадом.
    Требования: Уровень персонажа выше 1; 10 единиц
    Награда: -20 очков жизней во время выполнения; +55 опыта во время выполнения; +200 опыта за выполнение; 10 монет
    3307  | Вредители на ферме  | Вкладка: Модок
    Кто выдает: Джо
    Участвующие NPC: Джо
    Описание: Джо просит вас сходить на ферму и разобраться с осой. Оса оказывается злым мутированным чудовищем.
    Особенности: Для взятия квеста карма персонажа должна быть выше 100. На карте можно найти книгу скитальца, пистолет 223 и другие предметы.
    Требования: Уровень персонажа выше 10; интеллект выше 4
    Награда: +7% к навыку «Бартер»; +1 репутация Модока; +10 карма; +2000 опыта; +1500 опыта за убийство; 1500 монет
    3308  | Ночь нежна  | Квесты «Вредители на ферме» и «За капустой!» должны быть выполнены. Вкладка: Модок
    Кто выдает: Джо
    Участвующие NPC: Джо, Гришем, Эмиель Регис
    Описание: Джо отправляет вас к Гришему. Тот жалуется на вялость браминов. Выясняя проблему, вы можете встретить вампира, который желает превратиться обратно в человека. Помогать ему или застрелить – выбор за вами.
    Особенности: При лечении вампира между навыком доктора 79 и 80 есть разница: при 80+ успех 100%, при 79% — случайный успех. Аптечка тоже учитывается. Дополнительные 100 опыта можно получить, договорившись с вампиром оставить браминов в покое, после чего убить его.
    Требования: Восприятие определяет, увидите ли вы летучую мышь; для поиска пещеры нужен навык скитальца 99+; для лечения — навык доктора выше 40 и красноречие более 99.
    Награда: В зависимости от варианта: +1000 или +2000 опыта; +1000 опыта за уговор; предметы в пещере; при лечении — перк «Дитя полуночи» или «Кровь Носферату»; 3000 монет
    3600  | Охрана каравана Брокен Хиллс - Гекко  | Вкладка: Брокен Хиллс
    Кто выдает: Кит
    Участвующие NPC: Кит, Билл
    Описание: Кит – проводник каравана Брокенхиллс-Гекко. Если вам нужны деньги, она примет вас охранять караван, если вы не накосячили в прошлый раз.
    Особенности: Если интеллект упадет ниже 4, вы не сможете подтвердить готовность идти дальше. Билл выдаст деньги за удачное сопровождение каравана.
    Требования: Интеллект 4+; не накосячить
    Награда: +3500 опыта; 1000 монет
    3604  | Рога изобилия  | Вкладка: Брокен Хиллс
    Кто выдает: Мертвяк
    Участвующие NPC: Мертвяк, АХС-7
    Описание: Мертвяк просит раздобыть более экономичную технологию обогащения урана; докажите, что достойны получения этой информации АХС-7.
    Особенности: После взятия квеста стычки с саботажниками появляются в 6,6 раз чаще. При навыке науки >119 можно прочитать полученный голодиск и пересказать его содержание гулю.
    Требования: Красноречие выше 79; скиталец выше 99; интеллект выше 5; убитых людей более 66; уничтожить 40 саботажников
    Награда: Репутация Сан-Франциско +5; +10000 опыта за саботажников; +3000 опыта за выполнение; репутация Брокен Хиллс +5; 25% скидка на покупку урана или альтернативная награда; 10000 монет
    3608  | Кошачья Лапка  | Вкладка: Брокен Хиллс
    Кто выдает: Маркус
    Участвующие NPC: Маркус, Зайус, Китти, Проститутка
    Описание: Маркус давно не держал в руках горячую и страстную укротительницу похоти и сексуального желания. Он просит доставить к нему проститутку.
    Особенности: Харизмы должно быть достаточно для сопровождения. Проститутка может не сразу согласиться. Если рассказать Зайусу, репутация БХ упадет на единицу, вы получите 100 монет. Маркус временно перестанет разговаривать.
    Требования: Красноречие выше 79; скиталец выше 99; интеллект выше 4; количество убитых людей более 66
    Награда: +3000 опыта; репутация Брокен Хиллс +1; +10% навыка большого оружия; +8% рукопашного боя
    4218  | Встретимся у Дасти!  | Вкладка: НКР
    Кто выдает: Смит
    Участвующие NPC: Смит, Капитан охраны, Охранник
    Описание: Смиту нужно добраться к Дасти, но его деятельность негативно влияет на оценку его личности. Помогите ему незаметно прокрасться к нужной цели.
    Особенности: В этом квесте очень важны ответы в диалоге со Смитом. Для согласия Смита на поход нужна его максимальная лояльность.
    Требования: Уровень персонажа выше 1; для варианта с капитаном харизма выше 7
    Варианты: Дать взятку охраннику (100 монет); поговорить с капитаном; поговорить с капитаном и дать взятку (500 монет)
    Награда: Проход в город; +100 опыта за проход в вариантах с капитаном; +250 опыта за выполнение; 200 монет
    4220  | «Припугнуть» Вейстина  | Квест «Встретимся у Дасти!» должен быть выполнен. После прохождения станет недоступен квест «Лекарство для Вейстина». Вкладка: НКР
    Кто выдает: Смит
    Участвующие NPC: Смит, Шериф Дюмонт, Охранник, Вейстин
    Описание: Смит просит помочь припугнуть одного человека. Из разговора со Смитом можно узнать политические подробности НКР. Можно помочь Смиту, Вейстину или остаться за пределами ранчо.
    Особенности: Для отвлекания охранника беседуйте с ним длительное время.
    Варианты: Сдать Смита шерифу Дюмонту; отвлечь охранника и встретить Смита в баре; помочь убить Вейстина; защитить Вейстина.
    Награда: Первый вариант +150 опыта и +1 репутация НКР; остальные варианты +500 опыта; в зависимости от варианта 200 или 500 монет
    4228  | Потерянный караван Даппо  | Вкладка: НКР
    Кто выдает: Даппо
    Участвующие NPC: Даппо, Бастер
    Описание: Около 15-ого Убежища пропал караван Даппо с ценным грузом от Бастера. Они в ссоре из-за этого; попробуйте решить их проблему с умом.
    Особенности: Чтобы познакомиться с Даппо, нужно сказать ему, что нужна работа. Не обязательно выполнять ее.
    Требования: Уровень персонажа выше 5; найти робота и использовать на нем голодиск для получения информации
    Награда: +1500 опыта от Бастера; +5000 опыта от Даппо; 3000 монет от Даппо; 1500 монет от Бастера
    4231  | Лекарство для Вейстина  | Нельзя взять, если выполнен квест «Припугнуть Вейстина». Вкладка: НКР
    Кто выдает: Вейстин
    Участвующие NPC: Вейстин, Элен Трой
    Описание: Вейстин испытывает проблемы с сердцем. Его человек покупал таблетки у Элен Трой, но на этой неделе не появился. Чтобы получить препарат, принесите Ментат и Баффаут, оплатите работу и сырье.
    Особенности: Вейстин не сразу согласится дать работу и не понимает шуток.
    Варианты: Выпросить работу; выпросить работу и попросить аванс (торговля выше 100). Затем попросить Элен изготовить препарат; при харизме выше 7 платить за препарат не нужно. Вернуться к Вейстину и отдать таблетки.
    Требования: 1 Ментат; 1 Баффаут; плата за лекарство 1000 монет (если нет нужной харизмы)
    Награда: +100 опыта; до +5000 опыта на стадии изготовления; +2000 опыта за передачу; аванс 1000 монет во втором варианте
    4232  | Медкомиссия для патрульного Кесса  | Вкладка: НКР
    Кто выдает: Кесс
    Участвующие NPC: Кесс, Доктор Клаус
    Описание: Кесс не может вступить в Рейнджеры, потому что доктор Клаус написал рапорт. Нужно повлиять на Клауса, чтобы он изменил свое решение.
    Особенности: Можно запугать доктора или дать взятку.
    Требования: Для угрозы сила персонажа выше 8; либо 300 монет для взятки
    Награда: +100 опыта; +1 репутация НКР
    4242  | Багги!  | Вкладка: НКР
    Кто выдает: Ретч
    Участвующие NPC: Ретч
    Описание: Ретч хвастается, что способен собрать машину. Нужно принести инструменты, заплатить за машину и пробраться на Сьерру. Чтобы квест стал доступным, помогайте Ретчу собирать хлам.
    Особенности: Счетчик УЕХР (условных единиц халявы Ретча): дать 3 кучи мусора +1 УЕХР; дать 1 трубу; дать 1 кусок стали +2 УЕХР; взять 1 порох -2 УЕХР; взять 1 микросхему -5 УЕХР. Для взятия требуется 10 УЕХР.
    Варианты: Собрать багги; альтернативно пройти с навыком торговли выше 99.
    Требования: Уровень выше 15; счетчик УЕХР 10+; двигатель, масло и инструменты; для второго варианта торговля выше 99
    Награда: +10000 опыта; +200 опыта за скидку; стоимость 10000 монет либо 8000 монет при торговле
    4244  | Охрана каравана НКР-Реддинг  | Вкладка: НКР
    Кто выдает: Даппо
    Участвующие NPC: Даппо, Абдалхи, Хэл, Джеймс
    Описание: Если нужны деньги, Даппо примет вас охранять караван. Это тот редкий случай, когда придется охранять караван, а не грабить.
    Особенности: Джеймс выдаст деньги за удачное сопровождение; с ним же можно поговорить, если что-то пошло не так.
    Требования: Интеллект 4+; не накосячить
    Награда: +6000 опыта; 2000 монет
    4246  | Охота на охотников  | Вкладка: НКР
    Кто выдает: Элизабет
    Участвующие NPC: Элизабет
    Описание: Элизабет просит помочь племени и расправиться с работорговцами.
    Особенности: Если вы член Анклава, говорили, что среди друзей есть работорговцы, или карма ниже -200, Элизабет не станет разговаривать. Отказ при получении задания провалит квест. Опыта и лута за убийство работорговцев не будет.
    Требования: Успеть помочь племени и перестрелять работорговцев; интеллект 4+
    Награда: +3 репутации НКР; 150 монет
    4248  | Почтальон  | Вкладка: НКР
    Кто выдает: Почтальон
    Участвующие NPC: Почтальон, Адресат
    Описание: Можно предложить почтальону помощь, если подходите под требования квеста.
    Требования: Количество убитых людей более 40
    Награда: От 0 до 2000 опыта по формуле, зависящей от базового опыта и дальности; или +20 / +25 кармы
    4263  | Осада НКР  | Вкладка: НКР
    Кто выдает: Сержант Кайл
    Участвующие NPC: Сержант Кайл
    Описание: Сержант Кайл жалуется на недостаток времени для борьбы с рейдерами и платит за работу вместо рейнджеров НКР.
    Квест не может быть взят глупыми персонажами, интеллект которых менее 4.
    Первый вариант: Зачистить весь лагерь.
    Требования: Уровень персонажа выше 4; уничтожить всех рейдеров
    Награда: +4000 опыта; +1 репутация НКР; 400 монет за каждого убитого рейдера (не более 4000) и еще 3000
    Второй вариант: Убить от 1 до 9 рейдеров и вернуться к Кайлу.
    Требования: Уровень выше 4; уничтожить до 10 рейдеров
    Награда: 400 монет за каждого убитого рейдера, не более 4000
    4265  | Атака рейдеров  | Вкладка: НКР
    Кто выдает: Элизабет
    Участвующие NPC: Элизабет
    Описание: Отправляйтесь помогать отбивать атаку. Для успеха нужно успеть убить хотя бы одного рейдера.
    Квест не может быть взят глупыми персонажами, интеллект которых менее 4.
    Требования: Убить хотя бы одного рейдера, защищая НКР
    Награда: +3000 опыта; +1 репутация НКР; 3000 монет
    4266  | Сынишка  | Вкладка: НКР
    Кто выдает: Президент Карлсон
    Участвующие NPC: Президент Карлсон, Сержант Кайл, Мальчик
    Описание: Президент рассказывает, что Кайл жалуется на его сорванца. Кайл просит отобрать пистолет у мальчика, чтобы вернуть его рядовому.
    Особенности: Не отбегайте далеко от мальчика.
    Варианты: Забрать пистолет у сорванца и оставить себе (репутация НКР выше 9); либо забрать и вернуть Кайлу.
    Награда: +150 опыта и пистолет; либо +1000 опыта и 200 монет
    4269  | Дипломатическая миссия  | Вкладка: НКР
    Кто выдает: Виктор Шейман
    Участвующие NPC: Виктор Шейман, Йактон Круз
    Описание: Виктор Шейман просит передать протест паладинам Братства Стали.
    Особенности: Не советуется идти к Крузу, пока красноречие ниже 101. Удача должна быть выше случайного числа в диапазоне от 2 до 15; на странице приведена таблица вероятностей.
    Первая стадия: Доставка протеста. Репутация НКР выше 10; красноречие при повторном разговоре с Крузом выше 100.
    Вторая стадия: Доставка ответа. Можно вскрыть чемодан (навык взлома выше 150 и подходящая удача) или принести чемодан.
    Награда: +5000 опыта; +1 репутация НКР; 2000 монет; либо квест считается проваленным с +500 опыта
    4270  | Разведка Реддинга  | Вкладка: НКР
    Кто выдает: Кайл
    Участвующие NPC: Кайл
    Описание: Кайл беспокоится, что около Реддинга могли затесаться представители Анклава, Братства Стали и прочая нечисть. Нужно доказать обратное, разведав местность.
    Особенности: Если выйти из диалога после прохождения квеста раньше времени, не получите +1 к репутации НКР.
    Требования: Для взятия количество убитых людей более 40; обследовать все сектора вокруг Реддинга
    Награда: +1000 опыта; +1 репутация НКР; 1000 монет
    4271  | Шпионская миссия в Городе Убежища  | Квест «Дипломатическая миссия» должен быть выполнен. Вкладка: НКР
    Кто выдает: Сантьяго
    Участвующие NPC: Сантьяго, Полицейский, Линетт
    Описание: Сантьяго доверяет сложную миссию: отправиться в Город Убежище и подслушать доклад, записав его на магнитофон. Затем доставить запись обратно к Сантьяго. Вас не должны заметить.
    Особенности: Разговор с полицейским о подозрительном даст 30 опыта. Для лучшей награды лучше проходить после 19 уровня.
    Первая стадия: Для взятия — количество убитых людей более 100; интеллект 4+. Вторая стадия: награда зависит от уровня персонажа и дополнительных условий; на странице перечислены 16 вариантов предметов и опыта.
    Награда: До +10000 опыта; при отказе от награды +3000 опыта, +25 карма и +2 репутации НКР
    4273  | Найти шпиона для Сантьяго  | Вкладка: НКР
    Кто выдает: Сантьяго
    Участвующие NPC: Сантьяго, Дороти, Шериф Дюмонт, Даппо, Дасти, Смит
    Описание: Слухи о нахождении одного из шпионов клана Нью-Рено беспокоят Сантьяго. Нужно опросить людей, подслушать шпиона и доложить Сантьяго.
    Особенности: Для взятия Смит должен находиться в баре у Дасти. Дасти ничего полезного не скажет и опыта за разговор не будет.
    Требования: Репутация НКР более 5; уровень персонажа выше 10; прослушать по рации (17 канал) разговор Смита
    Награда: +200 опыта за разговор с Дороти; +100 за разговор с шерифом; +150 за разговор с Даппо; +300 от Сантьяго; за завершение +1000 или +2000 опыта; +1 репутация НКР; 1000 монет
    4274  | Грязная работа  | Вкладка: НКР
    Кто выдает: Феликс
    Участвующие NPC: Феликс
    Описание: Феликсу, вернее его брамину, нужна помощь. Но помните, что брамина таблеткой не вылечить!
    Особенности: Квест доступен только когда брамин болен. Можно пройти с низким интеллектом. Если выпадет динамит, он взорвется через 10 минут.
    Варианты: Взять оплату или отказаться от оплаты (навык доктора выше 74 в обоих случаях).
    Награда: +300 опыта и 100 монет за платную помощь; либо +300 опыта и +1 репутация НКР без оплаты. Дополнительно из брамина выпадает предмет по таблице исходной страницы.
    4276  | Настоящий ковбой  | Вкладка: НКР
    Кто выдает: Феликс
    Участвующие NPC: Феликс и неудовлетворенный брамин
    Описание: Феликс просит словить для него брамина. С помощью цветка заманите брамина и приведите к нему.
    Особенности: Этот квест можно пройти даже с низким интеллектом.
    Требования: Привести брамина Феликсу
    Награда: +2000 опыта; +1 репутация НКР за прохождение; +1 репутация НКР за приручение; 300 монет
    4284  | Библиография Хаба  | Вкладка: НКР
    Кто выдает: Просветленная
    Участвующие NPC: Просветленная
    Описание: Просветленной нужно принести книги с военной базы Марипоза за ее благословение.
    Особенности: Этот квест можно пройти даже с низким интеллектом. Квест циклический.
    Варианты: Уровень персонажа для взятия выше 6; можно просить оплату или работать бесплатно.
    Награда: 500+ опыта (до 11 уровня), 1000+ опыта (11–20), 2000+ опыта (выше 20); при бесплатном варианте +2 репутации НКР
    4286  | Проблема со стволами  | Квест «Потерянный караван Даппо» должен быть пройден. Вкладка: НКР
    Кто выдает: Бастер
    Участвующие NPC: Бастер, Даппо, Охранник караванов, Джим, Хэл
    Описание: Даппо зол на Бастера за якобы плохое оружие. Можно оплатить ущерб или разобраться в настоящих причинах пропажи груза и помочь сторонам решить конфликт.
    Особенности: На исходной странице подробно описаны стадии и альтернативы решения.
    Требования: Репутация НКР выше 5; количество убитых людей более 49; положительная карма; далее требования зависят от выбранной стадии — навыка торговли и общения с охраной/Джимом.
    Награда: До +10000 опыта; +20 карма; +1 репутация НКР; деньги от Бастера/Даппо; предметы на выбор; возможно получение двигателя робота
    4292  | Патруль рейнджеров  | Вкладка: НКР
    Кто выдает: Кайл
    Участвующие NPC: Кайл, Хейт
    Описание: Запишитесь в патруль и выполняйте указания Кайла. Квест циклический.
    Требования: Для взятия квеста вы должны состоять в Рейнджерах НКР; не накосячить
    Награда: +3000 опыта; +1 репутация НКР; +500 к званию рейнджеров; 1000 монет
    4300  | Охрана каравана Реддинг - Город-Убежища  | Вкладка: Реддинг
    Кто выдает: Бен Вэйд
    Участвующие NPC: Бен Вэйд
    Описание: Сопроводите караван из Реддинга до Города-Убежища.
    Требования: Не накосячить; интеллект 4+
    Награда: +2500 опыта (2000 если повторно); 1000 монет (1200 если повторно)
    4301  | Охрана каравана Реддинг - Нью-Рено  | Вкладка: Реддинг
    Кто выдает: Савинелли
    Участвующие NPC: Савинелли
    Описание: Сопроводите караван из Реддинга до Нью-Рено.
    Требования: Не накосячить; интеллект 4+
    Награда: +5000 опыта; 1500 монет (1700 если повторно)
    4302  | Охрана каравана Реддинг - НКР  | Вкладка: Реддинг
    Кто выдает: Стэнвелл
    Участвующие NPC: Стэнвелл
    Описание: Сопроводите караван из Реддинга до НКР.
    Требования: Не накосячить; интеллект 4+
    Награда: +6000 опыта; 4000 монет
    4303  | Ванаминго в Реддинге  | Вкладка: Реддинг
    Кто выдает: Шериф
    Участвующие NPC: Шериф, Вдова Руни, Мадам Можеска, Джош, Ребенок
    Описание: Шериф просит решить проблему вдовы Руни. Она расскажет, что видела ванаминго, пытавшихся убить ее. На самом деле это проказы алконавта Джоша.
    Особенности: Награда зависит от того, кого вы выдадите. Если перед этим поговорить со вдовой, она попросит не выдавать салунщика и сказать шерифу, что ей причудилось.
    Требования: Интеллект 4+
    Награда: +200 опыта за каждый доклад Шерифу после разговоров с Руни, Можеской и Джошем; -10 кармы; +600 опыта; +1 репутация Реддинга
    4311  | Отравленный регулятор  | Вкладка: Реддинг
    Кто выдает: Доктор
    Участвующие NPC: Доктор, Регулятор
    Описание: Доктор должен вылечить регулятора, но не может определиться с решением: лечить или не лечить. Возьмите ответственность на себя и сами вылечите регулятора.
    Особенности: Этот квест можно пройти даже с низким интеллектом.
    Первый вариант: Взять деньги за лечение.
    Требования: 1 предмет для лечения
    Награда: +1 репутация Реддинга; +1000 опыта; 500 монет
    Второй вариант: Не брать ничего.
    Награда: +1 репутация Города-Убежища; +2 репутации Реддинга; +5 кармы; +1000 опыта
    4330  | На связи  | Вкладка: Реддинг
    Кто выдает: Доктор
    Участвующие NPC: Доктор, Док Холидей, Доктор Фунг, Доктор Трой
    Описание: Доктор просит раздобыть несколько раций и раздать их докторам, чтобы те подключились на волну 1717.
    Особенности: Прибавка к навыку зависит от навыка доктора при завершении: ниже 81 — +9%, 81–100 — +7%, 101+ — +5%.
    Требования: Навык скитальца более 89; 4 рации; интеллект 4+
    Награда: +1 репутация Реддинга; +5000 опыта; повышение навыка доктора; 3000 монет
    4402  | Чокнутый компьютер  | Вкладка: Сан-Франциско
    Кто выдает: Ева
    Участвующие NPC: Ева
    Описание: Нужно пройти виртуальную игру (Fallout в Fallout) или при помощи знаний починить мейнфрейм.
    Требования: Навык науки более 74 для первого варианта; либо пройти игру
    Награда: +3500 опыта за починку; +4500 опыта за прохождение игры
    4410  | Самый натуральный наркотик  | Вкладка: Сан-Франциско
    Кто выдает: Наркоман
    Участвующие NPC: Наркоман
    Описание: Наркоман поделится кайфом, если принесете ему 10 корней зандера и 10 цветков брока.
    Требования: 10 корней зандера; 10 цветков брока; интеллект 4+
    Награда: +1000 опыта; 1 предмет
    4411  | Сбор дани для Ло Пэна  | Вкладка: Сан-Франциско
    Кто выдает: Ло Пэн
    Участвующие NPC: Ло Пэн, Житель
    Описание: Ло Пэн просит собрать дань с 10 местных жителей (2000 монет) и вернуться с ней.
    Особенности: Придется драться; каждый третий может напасть. Если не собрать дань, а отдать свои 2000 монет, Ло Пэн отберет их и нападет.
    Требования: Собрать 2000 монет дани; интеллект 4+
    Награда: +1000 опыта; +1000 опыта во время сбора; +5000 опыта за выполнение; -10 кармы при сборе; -5 кармы за выполнение; -5 репутация СФ; возможность нанимать наемника Ло Пэна
    4416  | Зачистка трюмов  | Вкладка: Сан-Франциско
    Кто выдает: Капитан
    Участвующие NPC: Капитан
    Описание: Капитану Рону Мэйерсу нужна помощь с зачисткой трюмов. Покажите, на что способны в бою.
    Требования: Уровень персонажа выше 9; хотя бы один кентавр, флоатер, человек или чужой должен быть убит вами; полностью зачистить трюм; интеллект 4+
    Награда: +5000 опыта; +2 репутации СФ; один предмет на выбор
    4417  | Пропавшие панки  | Вкладка: Сан-Франциско
    Кто выдает: Капитан
    Участвующие NPC: Капитан
    Описание: Рон просит спуститься вниз и найти его ребят. Когда вы спуститесь, максимум, что сможете сделать, — обследовать трупы.
    Особенности: Чтобы дойти до СФ и никого не убить, требования квеста трудно выполнить.
    Требования: Обследовать 4 трупа; до взятия квеста не убивать людей, флоатеров, кентавров и чужих
    Награда: От 300 до 1000 опыта; +1000 опыта за выполнение; +1 репутация СФ; 1000 монет
    4420  | Возрождение Императора  | Вкладка: Сан-Франциско
    Кто выдает: Кен Ли
    Участвующие NPC: Кен Ли, Император
    Описание: Жесткие диски Императора отформатировал неизвестный. Нужно восстановить утерянные данные.
    Особенности: Если харизма меньше 3, Кен Ли не станет разговаривать. После прохождения при науке 80+ можно попросить открыть тайну изобретения суперкувалды (+2000 опыта).
    Требования: Навык науки выше 74; память компьютера не должна быть восстановленной или полностью удаленной
    Награда: По уровню науки: +1000 опыта/1000 монет; +3000 опыта/3000 монет; +5000 опыта/5000 монет; при 100% восстановлении: +10000, +30000 или +50000 опыта и соответствующая сумма монет
    4421  | Формат: С  | Квест нельзя взять, если выполнен «Возрождение Императора». Вкладка: Сан-Франциско
    Кто выдает: АХС-7
    Участвующие NPC: АХС-7, Император
    Описание: Нужно отформатировать часть данных на жестких дисках Императора, пока они полностью не восстановлены или удалены.
    Требования: Память компьютера не должна быть восстановленной или полностью удаленной; навык науки выше 74
    Награда: Наука 75–150: +1000 опыта, +3000 репликационных единиц; 150–230: +3000 опыта, +6000 единиц; 230+: +5000 опыта, +9000 единиц
    4424  | Нэнси и Сид  | Вкладка: Сан-Франциско
    Кто выдает: Слим
    Участвующие NPC: Слим, Панк, Женщина-панк
    Описание: Бармен Слим волнуется, что Нэнси и Сид, местная парочка, куда-то пропали и давно не возвращались. Попробуйте найти их.
    Особенности: На каждый вариант шанс 1 из 3.
    Требования: Выяснить, куда пропали Нэнси и Сид; интеллект 4+
    Награда: +12000 опыта; +3 репутации СФ; 3000 монет
    4428  | Введение в хабологию (Сюжетный квест)  | Игрок должен получить задание на поиск Избранного к моменту взятия квеста. Вкладка: Сан-Франциско
    Кто выдает: АХС-7
    Участвующие NPC: АХС-7, Волк, Пловец (1), Пловец (2), Грузчик (1), Грузчик (2)
    Описание: Нужно отправиться на Атолл, чтобы завербовать для хабов еще троих людей. Волк доставит вас до Атолла после принятия задания.
    Особенности: Дополнительный вариант зависит от навыка красноречия выше 59.
    Требования: Навык красноречия выше 79; оплата проезда 1000; 500 за каждого из некоторых кандидатов
    Награда: +3000 опыта; +2 репутация СФ; +999 опыта за каждого согласившегося; 1300 монет за Теслу
    4430  | Правосудие Хаба  | Вкладка: Сан-Франциско
    Кто выдает: АХС-7
    Участвующие NPC: АХС-7, Ингмар
    Описание: АХС-7 просит разобраться с предателем организации.
    Особенности: Для взятия нужно быть АХС-1. При провале больше нельзя брать задания у АХС-7. Если послать всё к черту при получении награды, получите награду и +30 кармы, но задания АХС-7 станут недоступны.
    Варианты: Спасти Ингмара и семью; либо перестрелять всех.
    Награда: +5000 опыта; +3 репутации СФ; +5 кармы за спасение
    4434  | Телохранитель для брата Хономера  | Вкладка: Сан-Франциско
    Кто выдает: АХС-7
    Участвующие NPC: АХС-7
    Описание: АХС-7 просит обеспечить личную охрану брату Хономеру, чтобы тот без приключений добрался до базы хабологов.
    Особенности: Для взятия квеста вы должны быть АХС-1.
    Требования: Сопроводить Хономера до точки назначения; интеллект 4+
    Награда: +1000 опыта
    4506  | Непыльная работа  | Вкладка: Наварро
    Кто выдает: Профессор Генри
    Участвующие NPC: Профессор Генри
    Описание: Генри интересуется боевыми роботами на базе «Сьерра». Нужно собрать информацию с банка памяти одного или нескольких роботов.
    Особенности: Для взятия квеста вы должны быть студентом Анклава.
    Требования: Собрать информацию; интеллект 4+
    Награда: +10000 опыта; +2 репутация Наварро; 1 предмет каждого типа
    4601  | Найдите ожерелье для Маноты  | Квест «Достаньте шкурки гекко и противоядия для Сулика» должен быть пройден. Вкладка: Примитивное Племя
    Кто выдает: Манота
    Участвующие NPC: Манота
    Описание: Манота во время путешествий видела у некоторых девушек прекрасные украшения и очень хочет и себе такие. Порадуйте тетю.
    Особенности: Если сразу не согласитесь помогать Маноте, квест будет провален. Можно пройти с низким интеллектом.
    Требования: Мужской пол; 1 ожерелье
    Награда: +400 опыта; +5 карма
    4602  | Достаньте шкурки гекко и противоядия для Сулика  | Вкладка: Примитивное Племя
    Кто выдает: Сулик
    Участвующие NPC: Сулик
    Описание: Сулик жалуется, что жителям племени не во что одеваться и нечем лечиться. Доставьте ему все необходимое.
    Особенности: Чтобы квест стал доступным, нужно послушать историю Маноты при знакомстве и спросить про шрам. Можно пройти с низким интеллектом.
    Требования: Мужской пол; 6 шкур гекко; 2 противоядия
    Награда: +1000 опыта; +15 карма; 5 монет
    4603  | Принесите Гоятлаю целебных порошков  | Квест «Достаньте шкурки гекко и противоядия для Сулика» должен быть пройден. Вкладка: Примитивное Племя
    Кто выдает: Гоятлай
    Участвующие NPC: Гоятлай
    Описание: Гоятлаю для подготовки к ритуалу нужно несколько целебных порошков.
    Особенности: Если сразу не согласитесь помогать Маноте, квест будет провален. Можно пройти с низким интеллектом.
    Требования: 3 целебных порошка
    Награда: +150 опыта; +5 карма
    4604  | Майаре нужна новая мудрость, найдите ей книгу  | Вкладка: Примитивное Племя
    Кто выдает: Майара
    Участвующие NPC: Майара
    Описание: Майара может рассказать секрет борьбы с главным воином племени, если вы выполнили задание Сулика или принесете ей научную книгу.
    Особенности: Если сразу не согласитесь помогать Майаре, квест будет провален. Можно пройти с низким интеллектом.
    Первый вариант: Принести книгу, если задание Сулика не пройдено.
    Требования: 1 научная книга
    Награда: +500 опыта; +10 карма; секрет борьбы с главным воином племени
    Второй вариант: Если задание Сулика пройдено.
    Награда: Секрет борьбы с главным воином племени
    4605  | Одолейте Мусковекуанa в сложном состязании  | Вкладка: Примитивное Племя
    Кто выдает: Мусковекуан
    Участвующие NPC: Мусковекуан
    Описание: Мусковекуан постоянно побеждает вас в игре. Нужно узнать секрет победы.
    Особенности: Этот квест можно пройти даже с низким интеллектом.
    Требования: Знать секрет (пройти квест «Майаре нужна новая мудрость, найдите ей книгу»)
    Награда: +300 опыта
    4701  | Принести маслёнку для Минока  | Вкладка: Арройо
    Кто выдает: Минок
    Участвующие NPC: Минок
    Описание: Принесите Миноку маслёнку, а то броня Избранного уже выглядит не лучшим образом.
    Особенности: Если сразу не согласитесь помогать Миноку, квест будет провален.
    Требования: 1 маслёнка; интеллект 4+
    Награда: +500 опыта; +1 репутация Арройо; +10 карма; 300 монет
    4702  | Помочь Арройо избавиться от рейдеров  | Вкладка: Арройо
    Кто выдает: Минок
    Участвующие NPC: Минок
    Описание: Минок просит разобраться с грабителями, которые доставляют неудобства, нападая на караваны. Уничтожив рейдеров в лагере, вы понимаете, что это только начало.
    Особенности: Если сразу не согласитесь, квест будет провален. На выполнение каждой стадии даются сутки.
    Требования: Группа от трех человек (уровень 5–24); карма группы выше -20; репутация Арройо выше -10
    Награда: +2 репутации Арройо; +20 карма; на выбор дополнительные предметы за первую стадию
    4705  | Письмо для Синди  | Вкладка: Арройо
    Кто выдает: Кэссиди
    Участвующие NPC: Кэссиди, Синди
    Описание: Кэссиди оставил управление баром на Синди и хочет поинтересоваться ее жизнью. Нужно доставить письмо в Город-Убежище.
    Особенности: Если сказать, что Синди без радости приняла письмо, карма снизится на 15.
    Варианты: Доставить письмо и не давать времени на ответ; попросить плату; насмехаться; дать время дописать письмо; доставить письмо и не донести ответ Кэссиди.
    Награда: От +1000 до +2000 опыта за выполнение; +600 опыта за доставку; карма от -5 до +100 в зависимости от выбора; 500–1500 монет
    4706  | Доказательства смерти Избранного  | Вкладка: Арройо
    Кто выдает: Тодд
    Участвующие NPC: Тодд
    Описание: Тодд просит принести какое-нибудь доказательство смерти Избранного.
    Особенности: Скорее всего, квест не доработан; автор исходной страницы не нашел способ добыть костюм или упоминание номера прототипа.
    Варианты: Настоящее доказательство или подделка.
    Награда: +10000 опыта; -55 (-50) карма; 9500 монет
    4707  | Письмо для Линетт  | Вкладка: Арройо
    Кто выдает: Тодд
    Участвующие NPC: Тодд, Линетт, Проконсул Грегори
    Описание: Нужно доставить голодиск Линетт. Так как к ней проход запрещен, отдайте его проконсулу Грегори.
    Особенности: К Линетт идти не нужно. Квест циклический.
    Требования: Доставить письмо и вернуться обратно; интеллект 4+
    Награда: +3000 опыта; 2950 монет
    4902  | Яйца смерти  | Вкладка: Убежище 13
    Кто выдает: Не указано
    Участвующие NPC: Профессор, Горрис
    Описание: Горрис просит отнести яйцо смертокогтя профессору в Брокен Хиллс, в надежде, что тот сможет вырастить разумного смертокогтя.
    Особенности: Этот квест можно пройти даже с низким интеллектом. Игрок не может съесть или изучить яйцо — функции закомментированы в исходном скрипте.
    Варианты: Передать яйцо профессору; при трейте «Дурной глаз» яйцо разобьется; либо передать яйцо и попросить вырастить малыша (красноречие выше 50, интеллект выше 3).
    Награда: +100 опыта от Горриса; +5000 опыта; +40 карма; альтернативно +2500 опыта и +10 карма; за выращивание +6500 опыта и +50 карма; 5000 монет
    5000  | Таинственное исчезновение (Сюжетный квест)  | Это главный квест. Он пока еще находится в стадии разработки.
    5387  | Охота на ванаминго  | Вкладка: Реддинг
    Кто выдает: Шериф
    Участвующие NPC: Шериф
    Описание: Шериф просит зачистить выводок ванаминго неподалеку от Реддинга.
    Требования: Группа от 5 до 10 человек; на выполнение сутки; интеллект 4+
    Награда: +3000 опыта; 10000 монет
    8802  | Счастливчик Чарли  | Вкладка: Город-Убежище
    Кто выдает: Чарли
    Участвующие NPC: Чарли
    Описание: Чарли считает себя никчемным, никому не нужным неудачником. Конечно, оно-то так и есть, но не в наших интересах разрешать идиоту совершать самосуд... А может и в наших.
    Особенности: Не забудьте разрядить дробовик, прежде чем отдавать его Чарли.
    Варианты: Отказаться помогать; принести дробовик; вариант с красноречием выше 79.
    Награда: При отказе +500 опыта, +10 карма, +1 репутация ГУ; другие варианты дают +380 или +1500 опыта, карму и репутацию в зависимости от выбора
    8803  | Медикаменты для доктора Эндрю  | Вкладка: Город-Убежище
    Кто выдает: Доктор
    Участвующие NPC: Доктор
    Описание: Эндрю понадобились медицинские инструменты. Принесите их ему и он вас отблагодарит.
    Требования: 2 медицинских предмета и по 1 двух других; интеллект 4+
    Награда: +500 опыта; +1 репутация ГУ; 1500 монет
    8805  | Натуральные продукты  | Вкладка: Город-Убежище
    Кто выдает: 200
    Участвующие NPC: 200
    Описание: Бармену нужно, чтобы кто-то доставил мясо.
    Требования: 5 единиц трех видов продуктов; интеллект 4+
    Награда: +500 опыта; +1 репутация ГУ; 450 монет
    8808  | Свежая кровь  | Вкладка: Город-Убежище
    Кто выдает: Доктор Трой
    Участвующие NPC: Доктор Трой, Гражданин
    Описание: Для улучшения демографической ситуации ГУ нужно оплодотворить трех горожанок. За это заплатят.
    Требования: Мужской пол; репутация ГУ выше 9; красноречие выше 79; харизма или выносливость выше 3; интеллект выше 4
    Награда: +1500 опыта за действие; +6 репутация ГУ; +10000 опыта через 9 месяцев; +3 репутация ГУ через 9 месяцев
    8811  | Семья  | Вкладка: Город-Убежище
    Кто выдает: Валери
    Участвующие NPC: Валери, Вик
    Описание: В честь годовщины смерти матери Валери просит доставить письмо ее отцу, Вику из Кламата.
    Особенности: Если сказать Вику, что письмо потеряно, репутация Кламата упадет на единицу.
    Требования: Интеллект выше 5; красноречие выше 89; репутация ГУ выше 10; скиталец выше 99
    Награда: Вариант от Викa — +10% легкого оружия, +2 репутации Кламата, +2500 опыта, +20 карма; другие варианты дают до +1800 опыта, +2 репутации ГУ, +45 карма и +10% ремонта
    8813  | Свет мой, зеркальце  | Вкладка: Город-Убежище
    Кто выдает: Элен Трой
    Участвующие NPC: Элен Трой, Техник
    Описание: Элен Трой сделает пластическую операцию, если принесете программу пластической хирургии.
    Требования: Женский пол; репутация ГУ выше 7; красноречие выше 79; харизма ниже 3; интеллект выше 5
    Награда: +6 репутация ГУ; +2000 опыта; +1 Харизма; предметы для операции
    8819  | Гвардия Города-Убежища. Испытание первое. Курс молодого гвардейца  | Вкладка: Город-Убежище
    Кто выдает: Йохан Хартманн
    Участвующие NPC: Йохан Хартманн, Гвардеец
    Описание: Нужно победить гвардейца в рукопашном бою.
    Требования: Скиталец выше 91 ИЛИ количество убитых людей более 48 ИЛИ уровень выше 9; интеллект 4+
    Награда: +1 репутация ГУ; +250 опыта
    8822  | Гвардия Города-Убежища. Испытание второе. Самоделкин.  | Предыдущий квест должен быть пройден. Вкладка: Город-Убежище
    Кто выдает: Йохан Хартманн
    Участвующие NPC: Йохан Хартманн
    Описание: Нужно починить или модифицировать винтовки, которые выдал Йохан.
    Варианты: Починить винтовки; модифицировать винтовки.
    Награда: +400 опыта за каждый вариант
    8823  | Гвардия Города-Убежища. Испытание третье. Строевая подготовка.  | Предыдущий квест должен быть пройден. Вкладка: Город-Убежище
    Кто выдает: Йохан Хартманн
    Участвующие NPC: Йохан Хартманн
    Описание: Нужно пройти строевую подготовку. Становитесь в шеренгу с гвардейцами и выполняйте приказы Хартманна.
    Особенности: После выполнения можно быть принятым в гвардию.
    Требования: Пройти строевую подготовку; интеллект 4+
    Награда: +200 опыта
    8826  | Легкая прогулка  | Вкладка: Город-Убежище
    Кто выдает: Йохан Хартманн
    Участвующие NPC: Йохан Хартманн, Капрал Шрим
    Описание: Вы должны принять участие в патрулировании окрестностей Города-Убежища.
    Требования: Быть гвардейцем; принять участие в патрулировании; интеллект 4+
    Награда: +2 (или +1 при потерях) репутация ГУ; +1800 опыта
    8829  | Пойди туда - не знаю куда  | Вкладка: Город-Убежище
    Кто выдает: Йохан Хартманн
    Участвующие NPC: Йохан Хартманн
    Описание: Подтвердите или опровергните слухи о скоплении супермутантов в окрестностях Города-Убежища.
    Варианты: Гвардейское звание младшего сержанта; найти пещеру и остаться незамеченным либо обнаружить мутантов и искать другое место.
    Награда: +1 репутация ГУ; +1000 опыта за успешный вариант
    8832  | Опасная охота  | Предыдущий квест должен быть пройден. Вкладка: Город-Убежище
    Кто выдает: Йохан Хартманн
    Участвующие NPC: Йохан Хартманн
    Описание: С помощью нескольких гвардейцев уничтожьте логово супермутантов. Гвардейцы будут ждать у входа в логово.
    Варианты: Без потерь; потеря 1–3 человек; потеря более 3 человек.
    Награда: Во всех вариантах +3500 опыта; репутация ГУ +3 / +1 / без бонуса в зависимости от потерь; предметы и 3000 монет
    8834  | Дипкурьер  | Вкладка: Город-Убежище
    Кто выдает: Йохан Хартманн
    Участвующие NPC: Йохан Хартманн, Виктор Шейман
    Описание: Нужно добраться до генерала Шеймана в НКР и заручиться его поддержкой.
    Особенности: Если гражданства еще нет, его можно получить в награду.
    Требования: Гвардейское звание старшего сержанта; красноречие выше 99 / 109 для дополнительного варианта либо подождать день ответа
    Награда: +18000 опыта; +5 репутация ГУ; +1 репутация НКР во втором варианте; гражданство и предметы
    8836  | «Амнистия» для Джошуа  | Вкладка: Город-Убежище
    Кто выдает: Аманда
    Участвующие NPC: Аманда, Баркус
    Описание: Муж Аманды, Джошуа, за незначительное нарушение осужден на несколько лет исправительных работ. Помогите семье справиться с проблемой.
    Варианты: Если вы гражданин, можно освободить Джошуа как слугу; либо красноречие выше 79; либо пообещать переспать с Джошуа.
    Награда: +2100 опыта; +1 репутация ГУ; дополнительные варианты на странице
    8841  | Простой механизм демократии  | Вкладка: Город-Убежище
    Кто выдает: Линетт
    Участвующие NPC: Линетт, Приезжий
    Описание: Нужно угомонить новоприбывших жителей города.
    Особенности: Квест надо было назвать «Рай не резиновый!».
    Требования: Репутация ГУ выше 9; красноречие выше 79; скиталец выше 99; убитых людей более 59; интеллект выше 5
    Награда: +750 опыта; +250 опыта за каждого молчуна; 750 монет
    8843  | Эрнст Тельман  | Квест «Простой механизм демократии» должен быть пройден. Вкладка: Город-Убежище
    Кто выдает: Линетт
    Участвующие NPC: Линетт, none
    Описание: По заданию Первого Гражданина арестуйте одного из сторонников Мак Клюра. Повод — подозрение в государственной измене.
    Варианты: Красноречие выше 99 — без драки; либо силовой вариант.
    Награда: +1000 опыта; 1000 монет и предметы
    8845  | Подлог  | Квест «Эрнст Тельман» должен быть пройден. Вкладка: Город-Убежище
    Кто выдает: Линетт
    Участвующие NPC: Линетт, Гвардеец
    Описание: По заданию Первого Гражданина подбросьте МакКлюру компрометирующие документы.
    Особенности: Если гражданства еще нет, его можно получить в награду.
    Требования: Подкинуть компромат; интеллект 4+
    Награда: +2000 опыта; +3 репутация ГУ; 5000 монет и предметы
    8848  | Письмо Тодду Стюарту  | Квест «Письмо для Линетт» должен быть пройден. Вкладка: Город-Убежище
    Кто выдает: Проконсул Грегори
    Участвующие NPC: Проконсул Грегори, Тодд
    Описание: Передайте письмо Линетт Тодду Стюарту.
    Требования: Репутация ГУ выше 9; интеллект 4+
    Награда: +2000 опыта; 3800 монет
    """;
}
