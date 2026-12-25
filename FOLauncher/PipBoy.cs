using FOnlineInfo;
using FOnlineModder;
using Microsoft.Win32;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Diagnostics;
using System.Drawing.Imaging;
using System.Drawing;
using System.IO;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using System;

[assembly: System.Reflection.AssemblyVersion("1.6.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.6.0.0")]
[assembly: System.Reflection.AssemblyCompany("Exterra Project")]
[assembly: System.Reflection.AssemblyTitle("Лаунчер для FOnline AWTD")]
[assembly: System.Reflection.AssemblyDescription("Лаунчер для FOnline AWTD")]
[assembly: System.Reflection.AssemblyCopyright("Арчер")]

namespace FOnlineInfo
{
    public class DarkTabControl : TabControl
    {
        private Color _themeBackColor = SystemColors.Control;
        public Color ThemeBackColor
        {
            get { return _themeBackColor; }
            set { _themeBackColor = value; this.Invalidate(); }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x14)
            {
                if (_themeBackColor != Color.Transparent)
                {
                    using (Graphics g = Graphics.FromHdc(m.WParam))
                    {
                        using (SolidBrush brush = new SolidBrush(_themeBackColor))
                        {
                            g.FillRectangle(brush, this.ClientRectangle);
                        }
                    }
                }
                m.Result = (IntPtr)1;
                return;
            }
            base.WndProc(ref m);
        }
    }

    /// <summary>
    /// Помощник для оформления вертикального скроллбара RichTextBox в тёмной теме.
    /// Применяет тёмную тему Windows к скроллбару контейнера.
    /// </summary>
    public static class ScrollBarHelper
    {
        [DllImport("uxtheme.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hwnd, string pszSubAppName, string pszSubIdList);

        public static void AttachDarkVScroll(RichTextBox rtb, Control parent)
        {
            if (rtb == null) return;
            rtb.ScrollBars = RichTextBoxScrollBars.Vertical;
            try { SetWindowTheme(rtb.Handle, "DarkMode_Explorer", null); } catch { }
            if (parent != null)
            {
                try { SetWindowTheme(parent.Handle, "DarkMode_Explorer", null); } catch { }
            }
        }
    }

    public static class TextManager
    {
        private static System.Collections.Generic.Dictionary<string, string> strings = new System.Collections.Generic.Dictionary<string, string>();

        public static void Load(string filePath)
        {
            if (!System.IO.File.Exists(filePath)) filePath = System.IO.Path.Combine(System.Windows.Forms.Application.StartupPath, filePath);
            if (!System.IO.File.Exists(filePath)) return;
            System.Xml.XmlDocument doc = new System.Xml.XmlDocument();
            doc.Load(filePath);
            foreach (System.Xml.XmlNode node in doc.SelectNodes("//string"))
            {
                if (node.Attributes["id"] != null)
                {
                    strings[node.Attributes["id"].Value] = node.InnerText;
                }
            }
        }

        public static string Get(string key)
        {
            if (strings.ContainsKey(key)) return strings[key];
            return key;
        }

        public static bool IsHeaderLine(string line, out string parsedLine)
        {
            parsedLine = line;
            if (line.StartsWith("*"))
            {
                parsedLine = line.Substring(1).TrimStart();
                return true;
            }
            if (line.StartsWith("--->>>"))
            {
                parsedLine = line.Substring(6).TrimStart();
                return true;
            }
            bool hasLetter = false;
            bool allCaps = true;
            int letterCount = 0;
            for (int i = 0; i < line.Length; i++)
            {
                if (char.IsLetter(line[i]))
                {
                    hasLetter = true;
                    letterCount++;
                    if (char.IsLower(line[i]))
                    {
                        allCaps = false;
                        break;
                    }
                }
            }
            return hasLetter && allCaps && letterCount >= 4;
        }
    }

    public class FOnlineInfoModule : ClassicPipBoy.PipBoyModule
    {
        [DllImport("uxtheme.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
        public static extern int SetWindowTheme(IntPtr hwnd, string pszSubAppName, string pszSubIdList);

        private DarkTabControl tabControl;
        private Button btnSecret;
        private TextBox txtGlobalSearch;
        private Button btnClearSearch;
        private CheckBox chkCurrentTabOnly;
        private FlowLayoutPanel pnlSearchOverlay;
        private FlowLayoutPanel tabsPanel;
        private bool secretVisible = false;
        private Panel secretPanel;

        private RichTextBox rtbGeneral;
        private RichTextBox rtbNewbie;
        private RichTextBox rtbCrit;
        private RichTextBox rtbQuests;
        private Button btnSdkQuests;
        private int sdkQuestsButtonCharIndex = -1;
        private RichTextBox rtbPerks;
        private RichTextBox rtbBases;
        private RichTextBox rtbCaravans;
        private RichTextBox rtbNcrQuest;
        private RichTextBox rtbDrugs;
        private RichTextBox rtbSecret;
        private RichTextBox rtbMutations;

        private DataGridView gridRadio;
        private DataTable dtRadio;

        private DataGridView gridCigars;
        private DataTable dtCigars;
        private Label lblCigarsFooter;

        private Color colorBgDark = Color.FromArgb(45, 45, 48);
        private Color colorTextDark = Color.FromArgb(240, 240, 240);
        private Color colorHeaderDark = Color.LightSkyBlue;
        private Color colorPerkDark = Color.LightGreen;
        private Color colorWindowDark = Color.FromArgb(30, 30, 30);

        private Panel topPanel;

        public FOnlineInfoModule()
        {
            TextManager.Load("strings.xml");
            this.Font = new Font("Segoe UI", 11f, FontStyle.Regular);

            InitializeComponents();
            LoadData();
            ApplyTheme();
        }

        private void InitializeComponents()
        {
            topPanel = new Panel();
            topPanel.Height = 55;
            topPanel.Dock = DockStyle.Top;
            topPanel.Resize += new EventHandler(TopPanel_Resize);

            Label lblSearch = new Label();
            lblSearch.Text = TextManager.Get("str_1");
            lblSearch.AutoSize = true;
            lblSearch.Location = new Point(0, 18);

            txtGlobalSearch = new TextBox();
            txtGlobalSearch.Location = new Point(70, 15);
            txtGlobalSearch.Width = 350;
            txtGlobalSearch.TextChanged += new EventHandler(TxtGlobalSearch_TextChanged);

            btnClearSearch = new Button();
            btnClearSearch.Text = TextManager.Get("str_2");
            btnClearSearch.Location = new Point(430, 14);
            btnClearSearch.Width = 90;
            btnClearSearch.Height = 28;
            btnClearSearch.Click += new EventHandler(BtnClearSearch_Click);

            chkCurrentTabOnly = new CheckBox();
            chkCurrentTabOnly.Text = TextManager.Get("str_3");
            chkCurrentTabOnly.Location = new Point(530, 16);
            chkCurrentTabOnly.AutoSize = true;
            chkCurrentTabOnly.CheckedChanged += new EventHandler(ChkCurrentTabOnly_CheckedChanged);

            btnSecret = new Button();
            btnSecret.Text = "?";
            btnSecret.Width = 40;
            btnSecret.Height = 40;
            btnSecret.FlatStyle = FlatStyle.Flat;
            btnSecret.FlatAppearance.BorderSize = 1;
            btnSecret.BackColor = Color.Gray;
            btnSecret.ForeColor = Color.White;
            btnSecret.Font = new Font("Segoe UI", 14f, FontStyle.Bold);
            btnSecret.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnSecret.Click += new EventHandler(BtnSecret_Click);
            btnSecret.Cursor = Cursors.Hand;
            btnSecret.TabStop = false;
            btnSecret.BringToFront();

            topPanel.Controls.Add(lblSearch);
            topPanel.Controls.Add(txtGlobalSearch);
            topPanel.Controls.Add(btnClearSearch);
            topPanel.Controls.Add(chkCurrentTabOnly);
            topPanel.Controls.Add(btnSecret);
            this.Controls.Add(topPanel);

            pnlSearchOverlay = new FlowLayoutPanel();
            pnlSearchOverlay.Dock = DockStyle.Fill;
            pnlSearchOverlay.AutoScroll = true;
            pnlSearchOverlay.Visible = false;
            pnlSearchOverlay.Padding = new Padding(5);
            pnlSearchOverlay.Resize += new EventHandler(PnlSearchOverlay_Resize);
            this.Controls.Add(pnlSearchOverlay);

            tabControl = new DarkTabControl();
            tabControl.Dock = DockStyle.Fill;
            tabControl.Appearance = TabAppearance.FlatButtons;
            tabControl.ItemSize = new Size(0, 1);
            tabControl.SizeMode = TabSizeMode.Fixed;
            tabControl.TabStop = false;
            tabControl.SelectedIndexChanged += new EventHandler(TabControl_SelectedIndexChanged);
            this.Controls.Add(tabControl);

            TabPage tab1 = new TabPage(TextManager.Get("str_5"));
            rtbGeneral = CreateRichTextBox();
            tab1.Controls.Add(rtbGeneral);
            tabControl.TabPages.Add(tab1);

            TabPage tab2 = new TabPage(TextManager.Get("str_6"));
            rtbNewbie = CreateRichTextBox();
            tab2.Controls.Add(rtbNewbie);
            tabControl.TabPages.Add(tab2);

            TabPage tab3 = new TabPage(TextManager.Get("str_7"));
            rtbCrit = CreateRichTextBox();
            tab3.Controls.Add(rtbCrit);
            tabControl.TabPages.Add(tab3);

            TabPage tab4 = new TabPage(TextManager.Get("str_8"));
            InitializeRadioTab(tab4);
            tabControl.TabPages.Add(tab4);

            TabPage tab5 = new TabPage(TextManager.Get("str_9"));
            rtbQuests = CreateRichTextBox();
            btnSdkQuests = new Button();
            btnSdkQuests.Text = "Квесты FOnline SDK";
            btnSdkQuests.Size = new Size(240, 32);
            btnSdkQuests.FlatStyle = FlatStyle.Flat;
            btnSdkQuests.FlatAppearance.BorderSize = 1;
            btnSdkQuests.FlatAppearance.BorderColor = Color.FromArgb(90, 140, 90);
            btnSdkQuests.BackColor = Color.FromArgb(50, 52, 56);
            btnSdkQuests.ForeColor = Color.LightGreen;
            btnSdkQuests.Font = new Font(this.Font.FontFamily, 10.5f, FontStyle.Bold);
            btnSdkQuests.Cursor = Cursors.Hand;
            btnSdkQuests.TabStop = false;
            btnSdkQuests.Visible = false;
            btnSdkQuests.Tag = "IgnoreTheme";
            btnSdkQuests.Click += new EventHandler(BtnSdkQuests_Click);
            rtbQuests.Controls.Add(btnSdkQuests);
            rtbQuests.VScroll += new EventHandler(RtbQuests_LayoutChanged);
            rtbQuests.Resize += new EventHandler(RtbQuests_LayoutChanged);
            rtbQuests.ContentsResized += new ContentsResizedEventHandler(RtbQuests_ContentsResized);
            rtbQuests.HandleCreated += new EventHandler(RtbQuests_LayoutChanged);
            rtbQuests.VisibleChanged += new EventHandler(RtbQuests_LayoutChanged);
            tab5.Controls.Add(rtbQuests);
            tabControl.TabPages.Add(tab5);

            TabPage tab6 = new TabPage(TextManager.Get("str_10"));
            InitializeDrugsTab(tab6);
            tabControl.TabPages.Add(tab6);

            TabPage tab7 = new TabPage(TextManager.Get("str_11"));
            InitializeCigarsTab(tab7);
            tabControl.TabPages.Add(tab7);

            TabPage tab8 = new TabPage(TextManager.Get("str_12"));
            rtbPerks = CreateRichTextBox();
            tab8.Controls.Add(rtbPerks);
            tabControl.TabPages.Add(tab8);

            TabPage tab9 = new TabPage(TextManager.Get("str_13"));
            rtbBases = CreateRichTextBox();
            tab9.Controls.Add(rtbBases);
            tabControl.TabPages.Add(tab9);

            TabPage tab10 = new TabPage(TextManager.Get("str_14"));
            rtbCaravans = CreateRichTextBox();
            tab10.Controls.Add(rtbCaravans);
            tabControl.TabPages.Add(tab10);

            TabPage tab11 = new TabPage(TextManager.Get("str_15"));
            rtbNcrQuest = CreateRichTextBox();
            tab11.Controls.Add(rtbNcrQuest);
            tabControl.TabPages.Add(tab11);

            TabPage tab12 = new TabPage(TextManager.Get("str_998"));
            rtbMutations = CreateRichTextBox();
            tab12.Controls.Add(rtbMutations);
            tabControl.TabPages.Add(tab12);

            tabsPanel = new FlowLayoutPanel();
            tabsPanel.Dock = DockStyle.Top;
            tabsPanel.Height = 112;
            tabsPanel.Margin = new Padding(0);
            tabsPanel.Padding = new Padding(0);
            tabsPanel.BackColor = colorBgDark;

            for (int i = 0; i < tabControl.TabPages.Count; i++)
            {
                Button btn = new Button();
                btn.Tag = "IgnoreTheme";
                btn.Text = tabControl.TabPages[i].Text;
                btn.Width = 257;
                btn.Height = 28;
                btn.Margin = new Padding(0);
                btn.FlatStyle = FlatStyle.Flat;
                btn.FlatAppearance.BorderSize = 0;
                btn.BackColor = colorWindowDark;
                btn.ForeColor = colorTextDark;
                btn.Font = new Font("Segoe UI", 9F, FontStyle.Regular);
                int index = i;
                btn.Click += delegate(object s, EventArgs e) {
                    tabControl.SelectedIndex = index;
                    foreach(Control c in tabsPanel.Controls) {
                        c.BackColor = colorWindowDark;
                        c.ForeColor = colorTextDark;
                    }
                    btn.BackColor = Color.FromArgb(60, 60, 60);
                    btn.ForeColor = Color.LimeGreen;
                };
                tabsPanel.Controls.Add(btn);
            }
            if (tabsPanel.Controls.Count > 0) {
                tabsPanel.Controls[0].BackColor = Color.FromArgb(60, 60, 60);
                tabsPanel.Controls[0].ForeColor = Color.LimeGreen;
            }
            this.Controls.Add(tabsPanel);
            tabsPanel.BringToFront();

            secretPanel = new Panel();
            secretPanel.Dock = DockStyle.Fill;
            secretPanel.Visible = false;
            rtbSecret = CreateRichTextBox();
            secretPanel.Controls.Add(rtbSecret);
            this.Controls.Add(secretPanel);

            tabControl.BringToFront();
        }

        private void TopPanel_Resize(object sender, EventArgs e)
        {
            if (btnSecret != null && topPanel != null)
            {
                btnSecret.Location = new Point(topPanel.Width - 45, 7);
            }
        }

        private void TabControl_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (tabsPanel != null && tabControl.SelectedIndex >= 0 && tabControl.SelectedIndex < tabsPanel.Controls.Count)
            {
                foreach(Control c in tabsPanel.Controls) {
                    c.BackColor = colorWindowDark;
                    c.ForeColor = colorTextDark;
                }
                tabsPanel.Controls[tabControl.SelectedIndex].BackColor = Color.FromArgb(60, 60, 60);
                tabsPanel.Controls[tabControl.SelectedIndex].ForeColor = Color.LimeGreen;
            }

            if (secretVisible)
            {
                secretVisible = false;
                secretPanel.Visible = false;
                tabControl.Visible = true;
            }
            if (pnlSearchOverlay != null && pnlSearchOverlay.Visible)
            {
                pnlSearchOverlay.Visible = false;
                tabControl.Visible = true;
            }
            PositionSdkQuestsButton();
        }

        private void BtnSecret_Click(object sender, EventArgs e)
        {
            secretVisible = !secretVisible;
            if (secretVisible)
            {
                tabControl.Visible = false;
                pnlSearchOverlay.Visible = false;
                txtGlobalSearch.Text = "";
                secretPanel.Visible = true;
                secretPanel.BringToFront();
                FormatSecretText();
            }
            else
            {
                secretPanel.Visible = false;
                tabControl.Visible = true;
            }
        }

        private void BtnClearSearch_Click(object sender, EventArgs e)
        {
            txtGlobalSearch.Text = "";
        }

        private void InitializeRadioTab(TabPage tab)
        {
            gridRadio = new DataGridView();
            gridRadio.Dock = DockStyle.Fill;
            gridRadio.ReadOnly = true;
            gridRadio.AllowUserToAddRows = false;
            gridRadio.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            gridRadio.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            gridRadio.AllowUserToResizeRows = false;
            gridRadio.RowHeadersVisible = false;
            gridRadio.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            gridRadio.ColumnHeadersHeight = 40;
            tab.Controls.Add(gridRadio);
        }

        private void InitializeDrugsTab(TabPage tab)
        {
            rtbDrugs = CreateRichTextBox();
            tab.Controls.Add(rtbDrugs);
        }

        private void InitializeCigarsTab(TabPage tab)
        {
            TableLayoutPanel tlp = new TableLayoutPanel();
            tlp.Dock = DockStyle.Fill;
            tlp.RowCount = 2;
            tlp.ColumnCount = 1;
            tlp.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            tlp.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            tab.Controls.Add(tlp);

            gridCigars = new DataGridView();
            gridCigars.Dock = DockStyle.Fill;
            gridCigars.ReadOnly = true;
            gridCigars.AllowUserToAddRows = false;
            gridCigars.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            gridCigars.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            gridCigars.AllowUserToResizeRows = false;
            gridCigars.RowHeadersVisible = false;
            gridCigars.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            gridCigars.ColumnHeadersHeight = 40;
            tlp.Controls.Add(gridCigars, 0, 0);

            lblCigarsFooter = new Label();
            lblCigarsFooter.Text = TextManager.Get("str_16");
            lblCigarsFooter.Dock = DockStyle.Fill;
            lblCigarsFooter.AutoSize = true;
            lblCigarsFooter.Padding = new Padding(5);
            lblCigarsFooter.Tag = "IgnoreTheme";
            tlp.Controls.Add(lblCigarsFooter, 0, 1);
            lblCigarsFooter.BackColor = Color.Transparent;
        }

        private RichTextBox CreateRichTextBox()
        {
            RichTextBox rtb = new RichTextBox();
            rtb.Dock = DockStyle.Fill;
            rtb.ReadOnly = true;
            rtb.BorderStyle = BorderStyle.None;
            rtb.ScrollBars = RichTextBoxScrollBars.Vertical;
            return rtb;
        }

        private void PnlSearchOverlay_Resize(object sender, EventArgs e)
        {
            foreach (Control c in pnlSearchOverlay.Controls)
            {
                c.Width = pnlSearchOverlay.ClientSize.Width - 25;
            }
        }

        private void ApplyTheme()
        {
            this.BackColor = colorBgDark;
            this.ForeColor = colorTextDark;

            btnClearSearch.BackColor = colorWindowDark;
            btnClearSearch.ForeColor = colorTextDark;
            btnClearSearch.FlatStyle = FlatStyle.Flat;

            txtGlobalSearch.BackColor = colorWindowDark;
            txtGlobalSearch.ForeColor = colorTextDark;
            txtGlobalSearch.BorderStyle = BorderStyle.FixedSingle;

            pnlSearchOverlay.BackColor = colorBgDark;
            secretPanel.BackColor = colorBgDark;

            foreach (TabPage page in tabControl.TabPages)
            {
                page.BackColor = colorBgDark;
            }

            ApplyGridTheme(gridRadio);
            ApplyGridTheme(gridCigars);

            if (lblCigarsFooter != null)
            {
                lblCigarsFooter.ForeColor = colorTextDark;
                lblCigarsFooter.BackColor = colorBgDark;
            }

            tabControl.ThemeBackColor = colorBgDark;

            SetWindowTheme(this.Handle, "DarkMode_Explorer", null);
            SetWindowTheme(tabControl.Handle, "DarkMode_Explorer", null);
            SetWindowTheme(pnlSearchOverlay.Handle, "DarkMode_Explorer", null);
            SetWindowTheme(secretPanel.Handle, "DarkMode_Explorer", null);
            foreach (TabPage page in tabControl.TabPages)
            {
                SetWindowTheme(page.Handle, "DarkMode_Explorer", null);
                foreach (Control c in page.Controls)
                {
                    SetWindowTheme(c.Handle, "DarkMode_Explorer", null);
                }
            }
        }

        private void ApplyGridTheme(DataGridView grid)
        {
            grid.BackgroundColor = colorBgDark;
            grid.DefaultCellStyle.BackColor = colorWindowDark;
            grid.DefaultCellStyle.ForeColor = colorTextDark;
            grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(60, 60, 60);
            grid.DefaultCellStyle.SelectionForeColor = Color.White;

            grid.ColumnHeadersDefaultCellStyle.BackColor = colorWindowDark;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = colorTextDark;
            grid.EnableHeadersVisualStyles = false;
            grid.GridColor = Color.FromArgb(80, 80, 80);
        }

        private void TxtGlobalSearch_TextChanged(object sender, EventArgs e)
        {
            if (secretVisible) return;

            string query = txtGlobalSearch.Text.Trim();
            if (query.Length > 0)
            {
                pnlSearchOverlay.Visible = true;
                tabControl.Visible = false;
                pnlSearchOverlay.BringToFront();
                DoSearch(query);
            }
            else
            {
                pnlSearchOverlay.Visible = false;
                tabControl.Visible = true;
            }
        }

        private void ChkCurrentTabOnly_CheckedChanged(object sender, EventArgs e)
        {
            if (pnlSearchOverlay.Visible)
            {
                DoSearch(txtGlobalSearch.Text.Trim());
            }
        }

        private void DoSearch(string query)
        {
            pnlSearchOverlay.Controls.Clear();
            pnlSearchOverlay.SuspendLayout();

            string q = query.ToLower();
            int resultsFound = 0;

            foreach (TabPage tab in tabControl.TabPages)
            {
                if (chkCurrentTabOnly.Checked && tab != tabControl.SelectedTab) continue;

                foreach (Control c in tab.Controls)
                {
                    if (c is RichTextBox)
                    {
                        resultsFound += SearchInRichTextBox(tab, (RichTextBox)c, q);
                    }
                    else if (c is DataGridView)
                    {
                        resultsFound += SearchInDataGridView(tab, (DataGridView)c, q);
                    }
                }
            }

            if (resultsFound == 0)
            {
                Label lblNoRes = new Label();
                lblNoRes.Text = TextManager.Get("str_17");
                lblNoRes.AutoSize = true;
                lblNoRes.Font = new Font(this.Font, FontStyle.Bold);
                lblNoRes.ForeColor = colorTextDark;
                lblNoRes.Margin = new Padding(15);
                pnlSearchOverlay.Controls.Add(lblNoRes);
            }

            pnlSearchOverlay.ResumeLayout();
        }

        private int SearchInRichTextBox(TabPage tab, RichTextBox rtb, string query)
        {
            string text = rtb.Text.ToLower();
            int idx = text.IndexOf(query);
            int count = 0;
            while (idx != -1 && count < 50)
            {
                AddResultCard(tab, rtb, rtb.Text, idx, query.Length, null);
                idx = text.IndexOf(query, idx + query.Length);
                count++;
            }
            return count;
        }

        private int SearchInDataGridView(TabPage tab, DataGridView grid, string query)
        {
            if (grid.DataSource == null) return 0;
            DataTable dt = ((DataView)grid.DataSource).Table;
            int count = 0;

            foreach (DataRow row in dt.Rows)
            {
                string rowText = "";
                foreach (object item in row.ItemArray)
                {
                    rowText += item.ToString() + " | ";
                }

                if (rowText.ToLower().Contains(query))
                {
                    int matchIdx = rowText.ToLower().IndexOf(query);
                    AddResultCard(tab, grid, rowText, matchIdx, query.Length, row);
                    count++;
                }
            }
            return count;
        }

        private void AddResultCard(TabPage tab, Control targetControl, string fullText, int matchIndex, int matchLength, object extraData)
        {
            Panel card = new Panel();
            card.Height = 70;
            card.Width = pnlSearchOverlay.ClientSize.Width - 25;
            card.BackColor = colorWindowDark;
            card.BorderStyle = BorderStyle.FixedSingle;
            card.Margin = new Padding(10, 5, 10, 5);
            card.Cursor = Cursors.Hand;

            Label lblTab = new Label();
            lblTab.Text = TextManager.Get("str_18") + tab.Text;
            lblTab.Font = new Font(this.Font, FontStyle.Bold);
            lblTab.ForeColor = colorHeaderDark;
            lblTab.Location = new Point(5, 5);
            lblTab.AutoSize = true;
            lblTab.Cursor = Cursors.Hand;

            Label lblSnippet = new Label();
            int start = Math.Max(0, matchIndex - 30);
            int len = Math.Min(fullText.Length - start, 150);
            string snippet = fullText.Substring(start, len).Replace("\n", " ").Replace("\r", " ");
            if (start > 0) snippet = "..." + snippet;
            if (start + len < fullText.Length) snippet += "...";

            lblSnippet.Text = snippet;
            lblSnippet.Location = new Point(5, 28);
            lblSnippet.Size = new Size(card.Width - 10, 38);
            lblSnippet.ForeColor = colorTextDark;
            lblSnippet.AutoSize = false;
            lblSnippet.Cursor = Cursors.Hand;

            TabPage capTab = tab;
            Control capCtrl = targetControl;
            int capIdx = matchIndex;
            int capLen = matchLength;
            object capExtra = extraData;

            EventHandler clickHandler = delegate(object s, EventArgs ev)
            {
                ExecuteSearchAction(capTab, capCtrl, capIdx, capLen, capExtra);
            };

            card.Click += clickHandler;
            lblTab.Click += clickHandler;
            lblSnippet.Click += clickHandler;

            card.Controls.Add(lblTab);
            card.Controls.Add(lblSnippet);

            pnlSearchOverlay.Controls.Add(card);
        }

        private void ExecuteSearchAction(TabPage targetTab, Control targetControl, int textIndex, int textLength, object extraData)
        {
            txtGlobalSearch.Text = "";
            tabControl.SelectedTab = targetTab;

            if (targetControl is RichTextBox)
            {
                RichTextBox rtb = (RichTextBox)targetControl;
                rtb.Focus();
                rtb.Select(textIndex, textLength);
                rtb.ScrollToCaret();
            }
            else if (targetControl is DataGridView)
            {
                DataGridView grid = (DataGridView)targetControl;
                grid.ClearSelection();
                if (extraData is DataRow)
                {
                    DataRow dr = (DataRow)extraData;
                    foreach (DataGridViewRow row in grid.Rows)
                    {
                        if (((DataRowView)row.DataBoundItem).Row == dr)
                        {
                            row.Selected = true;
                            grid.FirstDisplayedScrollingRowIndex = row.Index;
                            break;
                        }
                    }
                }
            }
        }

        private void FormatAllRichTextBoxes()
        {
            FormatRichText(rtbGeneral, GetGeneralText());
            FormatRichText(rtbNewbie, GetNewbieText());
            FormatRichText(rtbCrit, GetCritText());
            FormatQuestsTab();
            FormatRichTextWithPerks(rtbPerks, GetPerksText());
            FormatRichText(rtbBases, GetBasesText());
            FormatRichText(rtbCaravans, GetCaravansText());
            FormatRichText(rtbNcrQuest, GetNcrQuestText());
            FormatRichText(rtbMutations, TextManager.Get("str_999"));
            PopulateDrugsAndTraits();
            FormatSecretText();
        }

        private void FormatRichText(RichTextBox rtb, string text)
        {
            if (rtb == null) return;
            rtb.Text = string.Empty;
            rtb.BackColor = colorWindowDark;
            rtb.ForeColor = colorTextDark;
            string[] lines = text.Split(new string[] { "\r\n", "\n" }, StringSplitOptions.None);
            Color headerColor = colorHeaderDark;
            Font normalFont = this.Font;
            Font headerFont = new Font(this.Font.FontFamily, 14f, FontStyle.Bold);
            foreach (string line in lines)
            {
                string parsedLine;
                if (TextManager.IsHeaderLine(line, out parsedLine))
                {
                    rtb.SelectionStart = rtb.TextLength;
                    rtb.SelectionLength = 0;
                    rtb.SelectionColor = headerColor;
                    rtb.SelectionFont = headerFont;
                    rtb.AppendText(parsedLine + "\n");
                }
                else
                {
                    rtb.SelectionStart = rtb.TextLength;
                    rtb.SelectionLength = 0;
                    rtb.SelectionColor = rtb.ForeColor;
                    rtb.SelectionFont = normalFont;
                    rtb.AppendText(line + "\n");
                }
            }
            rtb.Select(0, 0);
            rtb.ScrollToCaret();
        }

        private void FormatSecretText()
        {
            if (rtbSecret == null) return;
            rtbSecret.Text = string.Empty;
            rtbSecret.BackColor = colorWindowDark;
            rtbSecret.ForeColor = colorTextDark;
            string[] lines = GetSecretText().Split(new string[] { "\r\n", "\n" }, StringSplitOptions.None);
            Font normalFont = this.Font;
            Font headerFont = new Font(this.Font.FontFamily, 14f, FontStyle.Bold);
            foreach (string line in lines)
            {
                string parsedLine;
                if (line == "---")
                {
                    rtbSecret.SelectionStart = rtbSecret.TextLength;
                    rtbSecret.SelectionLength = 0;
                    rtbSecret.SelectionColor = Color.Gray;
                    rtbSecret.SelectionFont = normalFont;
                    rtbSecret.AppendText("---------------------------------------------------------------------------------------------------------------\n");
                }
                else if (TextManager.IsHeaderLine(line, out parsedLine))
                {
                    rtbSecret.SelectionStart = rtbSecret.TextLength;
                    rtbSecret.SelectionLength = 0;
                    rtbSecret.SelectionColor = colorHeaderDark;
                    rtbSecret.SelectionFont = headerFont;
                    rtbSecret.AppendText(parsedLine + "\n");
                }
                else
                {
                    rtbSecret.SelectionStart = rtbSecret.TextLength;
                    rtbSecret.SelectionLength = 0;
                    rtbSecret.SelectionColor = rtbSecret.ForeColor;
                    rtbSecret.SelectionFont = normalFont;
                    rtbSecret.AppendText(line + "\n");
                }
            }
            rtbSecret.Select(0, 0);
            rtbSecret.ScrollToCaret();
        }

        private void FormatRichTextWithPerks(RichTextBox rtb, string text)
        {
            if (rtb == null) return;
            rtb.Text = string.Empty;
            rtb.BackColor = colorWindowDark;
            rtb.ForeColor = colorTextDark;
            string[] lines = text.Split(new string[] { "\r\n", "\n" }, StringSplitOptions.None);
            Color headerColor = colorHeaderDark;
            Color perkColor = colorPerkDark;
            Font normalFont = this.Font;
            Font headerFont = new Font(this.Font.FontFamily, 14f, FontStyle.Bold);
            Font perkFont = new Font(this.Font.FontFamily, 12f, FontStyle.Bold);
            foreach (string line in lines)
            {
                string parsedLine;
                if (TextManager.IsHeaderLine(line, out parsedLine))
                {
                    rtb.SelectionStart = rtb.TextLength;
                    rtb.SelectionLength = 0;
                    rtb.SelectionColor = headerColor;
                    rtb.SelectionFont = headerFont;
                    rtb.AppendText(parsedLine + "\n");
                }
                else if (line.StartsWith("<info :"))
                {
                    int endIdx = line.IndexOf(">");
                    if (endIdx > 0)
                    {
                        rtb.SelectionStart = rtb.TextLength;
                        rtb.SelectionLength = 0;
                        rtb.SelectionColor = perkColor;
                        rtb.SelectionFont = perkFont;
                        rtb.AppendText(line.Substring(7, endIdx - 7).Trim() + "\n");
                    }
                }
                else
                {
                    rtb.SelectionStart = rtb.TextLength;
                    rtb.SelectionLength = 0;
                    rtb.SelectionColor = rtb.ForeColor;
                    rtb.SelectionFont = normalFont;
                    rtb.AppendText(line + "\n");
                }
            }
            rtb.Select(0, 0);
            rtb.ScrollToCaret();
        }

        private void PopulateDrugsAndTraits()
        {
            if (rtbDrugs == null) return;
            rtbDrugs.Text = string.Empty;
            rtbDrugs.BackColor = colorWindowDark;
            rtbDrugs.ForeColor = colorTextDark;

            string[] rawItems = GetDrugsAndTraitsText().Split(new string[] { "###\r\n", "###\n" }, StringSplitOptions.RemoveEmptyEntries);
            bool addedSeparator = false;

            Font normalFont = this.Font;
            Font headerFont = new Font(this.Font.FontFamily, 14f, FontStyle.Bold);

            foreach (string item in rawItems)
            {
                if (item.Trim().Length == 0) continue;
                string[] lines = item.Trim().Split(new string[] { "\r\n", "\n" }, StringSplitOptions.None);
                if (lines.Length == 0) continue;

                if (!addedSeparator && lines[0].Trim().StartsWith(TextManager.Get("str_19")))
                {
                    addedSeparator = true;
                    rtbDrugs.SelectionStart = rtbDrugs.TextLength;
                    rtbDrugs.SelectionLength = 0;
                    rtbDrugs.SelectionColor = Color.Gray;
                    rtbDrugs.SelectionFont = normalFont;
                    rtbDrugs.AppendText("---------------------------------------------------------------------------------------------------------------\n");

                    rtbDrugs.SelectionStart = rtbDrugs.TextLength;
                    rtbDrugs.SelectionLength = 0;
                    rtbDrugs.SelectionColor = Color.LightCoral;
                    rtbDrugs.SelectionFont = new Font(normalFont, FontStyle.Italic);
                    rtbDrugs.AppendText(TextManager.Get("str_20"));
                }

                bool isTrait = lines[0].Trim().StartsWith(TextManager.Get("str_21"));
                string titleStr = lines[0].Trim();
                if (isTrait)
                {
                    titleStr = titleStr.Substring(7).Trim();
                }

                rtbDrugs.SelectionStart = rtbDrugs.TextLength;
                rtbDrugs.SelectionLength = 0;
                rtbDrugs.SelectionColor = colorHeaderDark;
                rtbDrugs.SelectionFont = headerFont;
                rtbDrugs.AppendText(titleStr + "\n");

                for (int i = 1; i < lines.Length; i++)
                {
                    string l = lines[i];

                    if (isTrait)
                    {
                        string[] words = l.Split(' ');
                        foreach (string w in words)
                        {
                            rtbDrugs.SelectionStart = rtbDrugs.TextLength;
                            rtbDrugs.SelectionLength = 0;
                            rtbDrugs.SelectionFont = normalFont;

                            if (w.StartsWith("+"))
                                rtbDrugs.SelectionColor = Color.LightGreen;
                            else if (w.StartsWith("-"))
                                rtbDrugs.SelectionColor = Color.LightCoral;
                            else
                                rtbDrugs.SelectionColor = colorTextDark;

                            rtbDrugs.AppendText(w + " ");
                        }
                        rtbDrugs.AppendText("\n");
                    }
                    else
                    {
                        if (l.StartsWith(TextManager.Get("str_22")))
                        {
                            string durationStr = l.Replace(TextManager.Get("str_23"), "").Trim();
                            if (durationStr.EndsWith(TextManager.Get("str_24")))
                            {
                                durationStr = durationStr.Replace(TextManager.Get("str_25"), "").Trim();
                                l = string.Format(TextManager.Get("str_26"), durationStr);
                            }
                            else
                            {
                                l = string.Format(TextManager.Get("str_27"), durationStr);
                            }
                        }

                        rtbDrugs.SelectionStart = rtbDrugs.TextLength;
                        rtbDrugs.SelectionLength = 0;

                        if (l.StartsWith(TextManager.Get("str_28")) || l.StartsWith("+"))
                            rtbDrugs.SelectionColor = Color.LightGreen;
                        else if (l.StartsWith(TextManager.Get("str_29")) || l.StartsWith(TextManager.Get("str_30")) || (l.Length > 0 && char.IsDigit(l[0])) || l.Contains("-"))
                        {
                            if (l.Contains(TextManager.Get("str_31"))) rtbDrugs.SelectionColor = colorTextDark;
                            else rtbDrugs.SelectionColor = Color.LightCoral;
                        }
                        else
                            rtbDrugs.SelectionColor = colorTextDark;

                        if (l.StartsWith(TextManager.Get("str_32")) || l.StartsWith(TextManager.Get("str_33")) || l.StartsWith(TextManager.Get("str_34")) || l.StartsWith(TextManager.Get("str_35")) || l.StartsWith(TextManager.Get("str_36")))
                        {
                            rtbDrugs.SelectionFont = new Font(normalFont, FontStyle.Bold);
                            rtbDrugs.SelectionColor = colorHeaderDark;
                        }
                        else
                        {
                            rtbDrugs.SelectionFont = normalFont;
                        }

                        rtbDrugs.AppendText(l + "\n");
                    }
                }
                rtbDrugs.AppendText("\n");
            }
            rtbDrugs.Select(0, 0);
            rtbDrugs.ScrollToCaret();
        }

        private void LoadData()
        {
            FormatAllRichTextBoxes();

            dtRadio = new DataTable();
            dtRadio.Columns.Add(TextManager.Get("str_37"), typeof(string));
            dtRadio.Columns.Add(TextManager.Get("str_38"), typeof(int));
            dtRadio.Columns.Add(TextManager.Get("str_39"), typeof(string));
            dtRadio.Columns.Add(TextManager.Get("str_40"), typeof(int));

            string[] rawData = new string[] {
                TextManager.Get("str_41"),
                TextManager.Get("str_42"),
                TextManager.Get("str_43"),
                TextManager.Get("str_44"),
                TextManager.Get("str_45"),
                TextManager.Get("str_46"),
                TextManager.Get("str_47"),
                TextManager.Get("str_48"),
                TextManager.Get("str_49"),
                TextManager.Get("str_50"),
                TextManager.Get("str_51"),
                TextManager.Get("str_52"),
                TextManager.Get("str_53"),
                TextManager.Get("str_54"),
                TextManager.Get("str_55"),
                TextManager.Get("str_56"),
                TextManager.Get("str_57"),
                TextManager.Get("str_58"),
                TextManager.Get("str_59"),
                TextManager.Get("str_60"),
                TextManager.Get("str_61"),
                TextManager.Get("str_62"),
                TextManager.Get("str_63"),
                TextManager.Get("str_64"),
                TextManager.Get("str_65"),
                TextManager.Get("str_66"),
                TextManager.Get("str_67"),
                TextManager.Get("str_68"),
                TextManager.Get("str_69"),
                TextManager.Get("str_70"),
                TextManager.Get("str_71"),
                TextManager.Get("str_72"),
                TextManager.Get("str_73"),
                TextManager.Get("str_74"),
                TextManager.Get("str_75"),
                TextManager.Get("str_76"),
                TextManager.Get("str_77"),
                TextManager.Get("str_78"),
                TextManager.Get("str_79"),
                TextManager.Get("str_80"),
                TextManager.Get("str_81"),
                TextManager.Get("str_82"),
                TextManager.Get("str_83"),
                TextManager.Get("str_84"),
                TextManager.Get("str_85"),
                TextManager.Get("str_86"),
                TextManager.Get("str_87"),
                TextManager.Get("str_88"),
                TextManager.Get("str_89"),
                TextManager.Get("str_90"),
                TextManager.Get("str_91"),
                TextManager.Get("str_92"),
                TextManager.Get("str_93"),
                TextManager.Get("str_94"),
                TextManager.Get("str_95"),
                TextManager.Get("str_96"),
                TextManager.Get("str_97"),
                TextManager.Get("str_98"),
                TextManager.Get("str_99"),
                TextManager.Get("str_100"),
                TextManager.Get("str_101"),
                TextManager.Get("str_102"),
                TextManager.Get("str_103")
            };

            foreach (string r in rawData)
            {
                string[] parts = r.Split(',');
                if (parts.Length == 4)
                {
                    int reward = 0;
                    int.TryParse(parts[1], out reward);
                    int val = 0;
                    int.TryParse(parts[3], out val);
                    dtRadio.Rows.Add(parts[0], reward, parts[2], val);
                }
            }

            gridRadio.DataSource = new DataView(dtRadio);

            dtCigars = new DataTable();
            dtCigars.Columns.Add(TextManager.Get("str_104"), typeof(string));
            dtCigars.Columns.Add(TextManager.Get("str_105"), typeof(int));

            string[] cigarData = new string[] {
                TextManager.Get("str_106"),
                TextManager.Get("str_107"),
                TextManager.Get("str_108"),
                TextManager.Get("str_109"),
                TextManager.Get("str_110"),
                TextManager.Get("str_111"),
                TextManager.Get("str_112"),
                TextManager.Get("str_113"),
                TextManager.Get("str_114"),
                TextManager.Get("str_115"),
                TextManager.Get("str_116"),
                TextManager.Get("str_117"),
                TextManager.Get("str_118"),
                TextManager.Get("str_119"),
                TextManager.Get("str_120"),
                TextManager.Get("str_121"),
                TextManager.Get("str_122"),
                TextManager.Get("str_123"),
                TextManager.Get("str_124"),
                TextManager.Get("str_125"),
                TextManager.Get("str_126"),
                TextManager.Get("str_127"),
                TextManager.Get("str_128"),
                TextManager.Get("str_129"),
                TextManager.Get("str_130"),
                TextManager.Get("str_131"),
                TextManager.Get("str_132"),
                TextManager.Get("str_133"),
                TextManager.Get("str_134"),
                TextManager.Get("str_135"),
                TextManager.Get("str_136"),
                TextManager.Get("str_137"),
                TextManager.Get("str_138"),
                TextManager.Get("str_139")
            };

            foreach (string r in cigarData)
            {
                string[] parts = r.Split(',');
                if (parts.Length == 2)
                {
                    int cost = 0;
                    int.TryParse(parts[1], out cost);
                    dtCigars.Rows.Add(parts[0], cost);
                }
            }

            gridCigars.DataSource = new DataView(dtCigars);
        }

        private string GetGeneralText()
        {
            return TextManager.Get("str_140");
        }

        private string GetNewbieText()
        {
            return TextManager.Get("str_141");
        }

        private string GetCritText()
        {
            return TextManager.Get("str_142");
        }

        private string GetQuestsText()
        {
            return TextManager.Get("str_143");
        }

        private void FormatQuestsTab()
        {
            string fullText = GetQuestsText() ?? string.Empty;
            FormatRichText(rtbQuests, fullText);

            sdkQuestsButtonCharIndex = -1;
            string marker = "Квесты оригинального FOnline SDK вы можете посмотреть, нажав на эту кнопку:";
            string rtbText = rtbQuests.Text;
            int idx = rtbText.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
            if (idx >= 0)
            {
                int lineEnd = rtbText.IndexOf('\n', idx + marker.Length);
                if (lineEnd >= 0 && lineEnd + 1 < rtbText.Length)
                    sdkQuestsButtonCharIndex = lineEnd + 1;
            }
            PositionSdkQuestsButton();
        }

        private void RtbQuests_LayoutChanged(object sender, EventArgs e)
        {
            PositionSdkQuestsButton();
        }

        private void RtbQuests_ContentsResized(object sender, ContentsResizedEventArgs e)
        {
            PositionSdkQuestsButton();
        }

        private void PositionSdkQuestsButton()
        {
            if (rtbQuests == null || btnSdkQuests == null) return;
            if (sdkQuestsButtonCharIndex < 0 || sdkQuestsButtonCharIndex >= rtbQuests.TextLength || !rtbQuests.IsHandleCreated)
            {
                btnSdkQuests.Visible = false;
                return;
            }

            Point pos = rtbQuests.GetPositionFromCharIndex(sdkQuestsButtonCharIndex);
            int x = Math.Max(4, pos.X);
            int y = pos.Y + 4;
            bool visible = (y + btnSdkQuests.Height > 0) && (y < rtbQuests.ClientSize.Height);
            btnSdkQuests.Location = new Point(x, y);
            btnSdkQuests.Visible = visible;
        }

        private void BtnSdkQuests_Click(object sender, EventArgs e)
        {
            try
            {
                string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                string[] candidates = new string[]
                {
                    Path.Combine(baseDir, "LS", "FOnlineTLAQuestViewer.exe"),
                    Path.Combine(baseDir, "LS", "TLAQuests", "FOnlineTLAQuestViewer.exe"),
                    Path.Combine(baseDir, "LS", "FOnlineQuestViewer.exe"),
                    Path.Combine(baseDir, "FOnlineTLAQuestViewer.exe")
                };

                string foundPath = null;
                foreach (string path in candidates)
                {
                    if (File.Exists(path))
                    {
                        foundPath = path;
                        break;
                    }
                }

                if (foundPath == null)
                {
                    MessageBox.Show(
                        "Файл справочника квестов не найден.\nОжидаемый путь: LS\\FOnlineTLAQuestViewer.exe",
                        "Квесты FOnline SDK",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    return;
                }

                ProcessStartInfo pinfo = new ProcessStartInfo();
                pinfo.FileName = foundPath;
                pinfo.WorkingDirectory = Path.GetDirectoryName(foundPath);
                pinfo.UseShellExecute = true;
                Process.Start(pinfo);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Не удалось запустить справочник квестов:\n" + ex.Message,
                    "Квесты FOnline SDK",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        private string GetBasesText()
        {
            return TextManager.Get("str_144");
        }

        private string GetNcrQuestText()
        {
            return TextManager.Get("str_145");
        }

        private string GetCaravansText()
        {
            return TextManager.Get("str_146");
        }

        private string GetPerksText()
        {
            return TextManager.Get("str_147");
        }

        private string GetDrugsAndTraitsText()
        {
            return TextManager.Get("str_148");
        }

        private string GetSecretText()
        {
            return TextManager.Get("str_149");
        }
    }
}

namespace FOnlineModder
{
    public class ModInfo
    {
        public string Name;
        public string ModID;
    }

    public class ClientInfo
    {
        public string Path;
        public DateTime Time;
    }

    public class FOnlineModderModule : ClassicPipBoy.PipBoyModule
    {
        CheckBox chkBackup;
        Label lblLog;
        public string instdir = "";
        public string scriptdir = AppDomain.CurrentDomain.BaseDirectory;
        List<Button> actionButtons = new List<Button>();

        public FOnlineModderModule()
        {
            instdir = ClassicPipBoy.PipBoyForm.GlobalClientPath;
            InitializeComponent();
            if (!string.IsNullOrEmpty(instdir))
            {
                EnableButtons();
                Log(TextManager.Get("str_179") + instdir);
            }
            else
            {
                DisableButtons();
                Log(TextManager.Get("str_285"));
            }
            this.Load += new EventHandler(FOnlineModderModule_Load);
        }

        private void FOnlineModderModule_Load(object sender, EventArgs e)
        {
        }

        void InitializeComponent()
        {
            this.Font = new Font("Segoe UI", 12f);
            this.BackColor = Color.Transparent;
            this.ForeColor = Color.LightGreen;

            int col1X = 52;
            int col2X = 352;

            chkBackup = new CheckBox();
            chkBackup.Text = TextManager.Get("str_153");
            chkBackup.Location = new Point(127, 10);
            chkBackup.Size = new Size(430, 25);
            chkBackup.Checked = true;
            chkBackup.ForeColor = Color.LightGreen;
            chkBackup.BackColor = Color.Transparent;
            this.Controls.Add(chkBackup);

            Button btnMapInstall = new Button();
            btnMapInstall.Text = TextManager.Get("str_154");
            btnMapInstall.Location = new Point(col1X, 125);
            btnMapInstall.Size = new Size(290, 35);
            btnMapInstall.BackColor = Color.FromArgb(60, 60, 70);
            btnMapInstall.ForeColor = Color.LightGreen;
            btnMapInstall.FlatStyle = FlatStyle.Flat;
            btnMapInstall.Click += new EventHandler(btnMapInstall_Click);
            this.Controls.Add(btnMapInstall);
            actionButtons.Add(btnMapInstall);

            GroupBox grpPure = new GroupBox();
            grpPure.Text = TextManager.Get("str_155");
            grpPure.Location = new Point(col1X, 45);
            grpPure.Size = new Size(290, 70);
            grpPure.ForeColor = Color.LightGreen;
            grpPure.BackColor = Color.Transparent;
            this.Controls.Add(grpPure);

            Button btnPureGreen = new Button();
            btnPureGreen.Text = TextManager.Get("str_156");
            btnPureGreen.Location = new Point(10, 25);
            btnPureGreen.Size = new Size(130, 30);
            btnPureGreen.BackColor = Color.FromArgb(60, 60, 70);
            btnPureGreen.ForeColor = Color.LightGreen;
            btnPureGreen.FlatStyle = FlatStyle.Flat;
            btnPureGreen.Click += new EventHandler(btnPureGreen_Click);
            grpPure.Controls.Add(btnPureGreen);
            actionButtons.Add(btnPureGreen);

            Button btnPureTrans = new Button();
            btnPureTrans.Text = TextManager.Get("str_157");
            btnPureTrans.Location = new Point(150, 25);
            btnPureTrans.Size = new Size(130, 30);
            btnPureTrans.BackColor = Color.FromArgb(60, 60, 70);
            btnPureTrans.ForeColor = Color.LightGreen;
            btnPureTrans.FlatStyle = FlatStyle.Flat;
            btnPureTrans.Click += new EventHandler(btnPureTrans_Click);
            grpPure.Controls.Add(btnPureTrans);
            actionButtons.Add(btnPureTrans);

            Button btnWallInstall = new Button();
            btnWallInstall.Text = TextManager.Get("str_158");
            btnWallInstall.Location = new Point(col1X, 175);
            btnWallInstall.Size = new Size(290, 35);
            btnWallInstall.BackColor = Color.FromArgb(60, 60, 70);
            btnWallInstall.ForeColor = Color.LightGreen;
            btnWallInstall.FlatStyle = FlatStyle.Flat;
            btnWallInstall.Click += new EventHandler(btnWallInstall_Click);
            this.Controls.Add(btnWallInstall);
            actionButtons.Add(btnWallInstall);

            GroupBox grpRadar = new GroupBox();
            grpRadar.Text = TextManager.Get("str_159");
            grpRadar.Location = new Point(col2X, 45);
            grpRadar.Size = new Size(290, 155);
            grpRadar.ForeColor = Color.LightGreen;
            grpRadar.BackColor = Color.Transparent;
            this.Controls.Add(grpRadar);

            Button btnColorGray = CreateRadarColorButton(TextManager.Get("str_160"), 15, 30, Color.FromArgb(60,60,70), Color.LightGray, "DarkGray");
            grpRadar.Controls.Add(btnColorGray);
            Button btnColorGreen = CreateRadarColorButton(TextManager.Get("str_161"), 160, 30, Color.FromArgb(60,60,70), Color.LightGreen, "DarkGreen");
            grpRadar.Controls.Add(btnColorGreen);
            Button btnColorPurple = CreateRadarColorButton(TextManager.Get("str_162"), 15, 70, Color.FromArgb(60,60,70), Color.LightSteelBlue, "DarkPurple");
            grpRadar.Controls.Add(btnColorPurple);
            Button btnColorRed = CreateRadarColorButton(TextManager.Get("str_163"), 160, 70, Color.FromArgb(60,60,70), Color.LightCoral, "DarkRed");
            grpRadar.Controls.Add(btnColorRed);

            Button btnColorCustom = new Button();
            btnColorCustom.Text = TextManager.Get("str_164");
            btnColorCustom.Location = new Point(15, 110);
            btnColorCustom.Size = new Size(135, 30);
            btnColorCustom.BackColor = Color.FromArgb(60,60,70);
            btnColorCustom.ForeColor = Color.LightGreen;
            btnColorCustom.FlatStyle = FlatStyle.Flat;
            btnColorCustom.Click += new EventHandler(btnColorCustom_Click);
            grpRadar.Controls.Add(btnColorCustom);
            actionButtons.Add(btnColorCustom);

            Button btnSonar = new Button();
            btnSonar.Text = TextManager.Get("str_165");
            btnSonar.Location = new Point(160, 110);
            btnSonar.Size = new Size(135, 30);
            btnSonar.BackColor = Color.FromArgb(60,60,70);
            btnSonar.ForeColor = Color.LightGreen;
            btnSonar.FlatStyle = FlatStyle.Flat;
            btnSonar.Click += new EventHandler(btnSonar_Click);
            grpRadar.Controls.Add(btnSonar);
            actionButtons.Add(btnSonar);

            Button btnRemoveDrugs = new Button();
            btnRemoveDrugs.Text = TextManager.Get("str_166");
            btnRemoveDrugs.Location = new Point(col1X, 220);
            btnRemoveDrugs.Size = new Size(290, 35);
            btnRemoveDrugs.BackColor = Color.FromArgb(60,60,70);
            btnRemoveDrugs.ForeColor = Color.LightGreen;
            btnRemoveDrugs.FlatStyle = FlatStyle.Flat;
            btnRemoveDrugs.Click += new EventHandler(btnRemoveDrugs_Click);
            this.Controls.Add(btnRemoveDrugs);
            actionButtons.Add(btnRemoveDrugs);

            Button btnReplaceHex = new Button();
            btnReplaceHex.Text = TextManager.Get("str_167");
            btnReplaceHex.Location = new Point(col1X, 265);
            btnReplaceHex.Size = new Size(290, 35);
            btnReplaceHex.BackColor = Color.FromArgb(60,60,70);
            btnReplaceHex.ForeColor = Color.LightGreen;
            btnReplaceHex.FlatStyle = FlatStyle.Flat;
            btnReplaceHex.Click += new EventHandler(btnReplaceHex_Click);
            this.Controls.Add(btnReplaceHex);
            actionButtons.Add(btnReplaceHex);

            Button btnContours = new Button();
            btnContours.Text = TextManager.Get("str_181");
            btnContours.Location = new Point(col2X, 265);
            btnContours.Size = new Size(290, 35);
            btnContours.BackColor = Color.FromArgb(60,60,70);
            btnContours.ForeColor = Color.LightGreen;
            btnContours.FlatStyle = FlatStyle.Flat;
            btnContours.Click += new EventHandler(btnContours_Click);
            this.Controls.Add(btnContours);
            actionButtons.Add(btnContours);

            Button btnGreenToWhite = new Button();
            btnGreenToWhite.Text = TextManager.Get("str_284");
            btnGreenToWhite.Location = new Point(col1X, 310);
            btnGreenToWhite.Size = new Size(290, 35);
            btnGreenToWhite.BackColor = Color.FromArgb(60,60,70);
            btnGreenToWhite.ForeColor = Color.LightGreen;
            btnGreenToWhite.FlatStyle = FlatStyle.Flat;
            btnGreenToWhite.Click += new EventHandler(btnGreenToWhite_Click);
            this.Controls.Add(btnGreenToWhite);
            actionButtons.Add(btnGreenToWhite);

            Button btnFactionIcons = new Button();
            btnFactionIcons.Text = "Иконки фракции";
            btnFactionIcons.Location = new Point(col2X, 310);
            btnFactionIcons.Size = new Size(290, 35);
            btnFactionIcons.BackColor = Color.FromArgb(60,60,70);
            btnFactionIcons.ForeColor = Color.LightGreen;
            btnFactionIcons.FlatStyle = FlatStyle.Flat;
            btnFactionIcons.Click += new EventHandler(btnFactionIcons_Click);
            this.Controls.Add(btnFactionIcons);
            actionButtons.Add(btnFactionIcons);

            Button btnInstallLS = new Button();
            btnInstallLS.Text = TextManager.Get("str_168");
            btnInstallLS.Location = new Point(col2X, 220);
            btnInstallLS.Size = new Size(290, 35);
            btnInstallLS.BackColor = Color.FromArgb(60,60,70);
            btnInstallLS.ForeColor = Color.LightGreen;
            btnInstallLS.FlatStyle = FlatStyle.Flat;
            btnInstallLS.Click += new EventHandler(btnInstallLS_Click);
            this.Controls.Add(btnInstallLS);
            actionButtons.Add(btnInstallLS);

            Button btnSelectiveRestore = new Button();
            btnSelectiveRestore.Text = TextManager.Get("str_169");
            btnSelectiveRestore.Location = new Point(col1X, 530);
            btnSelectiveRestore.Size = new Size(210, 35);
            btnSelectiveRestore.BackColor = Color.FromArgb(60,60,70);
            btnSelectiveRestore.ForeColor = Color.LightGreen;
            btnSelectiveRestore.FlatStyle = FlatStyle.Flat;
            btnSelectiveRestore.Click += new EventHandler(btnSelectiveRestore_Click);
            this.Controls.Add(btnSelectiveRestore);
            actionButtons.Add(btnSelectiveRestore);

            Button btnGlobalRestore = new Button();
            btnGlobalRestore.Text = TextManager.Get("str_171");
            btnGlobalRestore.Location = new Point(col2X, 530);
            btnGlobalRestore.Size = new Size(210, 35);
            btnGlobalRestore.BackColor = Color.FromArgb(60,60,70);
            btnGlobalRestore.ForeColor = Color.LightGreen;
            btnGlobalRestore.FlatStyle = FlatStyle.Flat;
            btnGlobalRestore.Click += new EventHandler(btnGlobalRestore_Click);
            this.Controls.Add(btnGlobalRestore);
            actionButtons.Add(btnGlobalRestore);

            Button btnDescription = new Button();
            btnDescription.Text = TextManager.Get("str_170");
            btnDescription.Location = new Point(col2X + 210 + 10, 530);
            btnDescription.Size = new Size(170, 35);
            btnDescription.BackColor = Color.FromArgb(60,60,70);
            btnDescription.ForeColor = Color.LightGreen;
            btnDescription.FlatStyle = FlatStyle.Flat;
            btnDescription.Click += new EventHandler(btnDescription_Click);
            this.Controls.Add(btnDescription);

            Button btnNightTermo = new Button();
            btnNightTermo.Text = TextManager.Get("str_291");
            btnNightTermo.Location = new Point(col1X, 355);
            btnNightTermo.Size = new Size(290, 35);
            btnNightTermo.BackColor = Color.FromArgb(60,60,70);
            btnNightTermo.ForeColor = Color.LightGreen;
            btnNightTermo.FlatStyle = FlatStyle.Flat;
            btnNightTermo.Click += new EventHandler(btnNightTermo_Click);
            this.Controls.Add(btnNightTermo);
            actionButtons.Add(btnNightTermo);
            Button btnDummy2 = new Button();
            btnDummy2.Text = " ";
            btnDummy2.Location = new Point(col2X, 355);
            btnDummy2.Size = new Size(290, 35);
            btnDummy2.BackColor = Color.FromArgb(60,60,70);
            btnDummy2.ForeColor = Color.LightGreen;
            btnDummy2.FlatStyle = FlatStyle.Flat;
            this.Controls.Add(btnDummy2);
            Button btnDummy3 = new Button();
            btnDummy3.Text = " ";
            btnDummy3.Location = new Point(col1X, 400);
            btnDummy3.Size = new Size(290, 35);
            btnDummy3.BackColor = Color.FromArgb(60,60,70);
            btnDummy3.ForeColor = Color.LightGreen;
            btnDummy3.FlatStyle = FlatStyle.Flat;
            this.Controls.Add(btnDummy3);
            Button btnDummy4 = new Button();
            btnDummy4.Text = " ";
            btnDummy4.Location = new Point(col2X, 400);
            btnDummy4.Size = new Size(290, 35);
            btnDummy4.BackColor = Color.FromArgb(60,60,70);
            btnDummy4.ForeColor = Color.LightGreen;
            btnDummy4.FlatStyle = FlatStyle.Flat;
            this.Controls.Add(btnDummy4);

            lblLog = new Label();
            lblLog.AutoSize = false;
            lblLog.BackColor = Color.Transparent;
            lblLog.ForeColor = Color.LightGreen;
            lblLog.Location = new Point(39, 580);
            lblLog.Size = new Size(610, 25);
            lblLog.TextAlign = ContentAlignment.BottomLeft;
            this.Controls.Add(lblLog);

            this.Size = new Size(640, 630);
        }

        Button CreateRadarColorButton(string text, int x, int y, Color bg, Color fg, string folder)
        {
            Button b = new Button();
            b.Text = text;
            b.Location = new Point(x, y);
            b.Size = new Size(135, 30);
            b.BackColor = bg;
            b.ForeColor = fg;
            b.FlatStyle = FlatStyle.Flat;
            b.Tag = folder;
            b.Click += new EventHandler(btnColor_Click);
            actionButtons.Add(b);
            return b;
        }

        void DisableButtons() { foreach (Button b in actionButtons) b.Enabled = false; }
        void EnableButtons() { foreach (Button b in actionButtons) b.Enabled = true; }
        public void Log(string msg)
        {
            if (lblLog != null) lblLog.Text = msg;
        }

        List<ModInfo> GetConfig()
        {
            List<ModInfo> mods = new List<ModInfo>();
            string cfgPath = Path.Combine(instdir, @"Backups\config.json");
            if (File.Exists(cfgPath))
            {
                string content = File.ReadAllText(cfgPath, Encoding.UTF8);
                MatchCollection mc = Regex.Matches(content, "\\{\\s*\"Name\"\\s*:\\s*\"([^\"]+)\",\\s*\"ModID\"\\s*:\\s*\"([^\"]+)\"\\s*\\}");
                foreach (Match m in mc)
                {
                    ModInfo mi = new ModInfo();
                    mi.Name = m.Groups[1].Value;
                    mi.ModID = m.Groups[2].Value;
                    mods.Add(mi);
                }
            }
            return mods;
        }

        void SaveConfig(List<ModInfo> mods)
        {
            string bDir = Path.Combine(instdir, "Backups");
            if (!Directory.Exists(bDir)) Directory.CreateDirectory(bDir);
            string cfgPath = Path.Combine(bDir, "config.json");

            StringBuilder sb = new StringBuilder();
            sb.Append("{\r\n\"Mods\": [\r\n");
            for (int i = 0; i < mods.Count; i++)
            {
                sb.AppendFormat("  {{ \"Name\": \"{0}\", \"ModID\": \"{1}\" }}", mods[i].Name, mods[i].ModID);
                if (i < mods.Count - 1) sb.Append(",\r\n");
            }
            sb.Append("\r\n]\r\n}");
            File.WriteAllText(cfgPath, sb.ToString(), Encoding.UTF8);
        }

        public void AddToConfig(string name, string modID)
        {
            List<ModInfo> mods = GetConfig();
            mods.RemoveAll(delegate(ModInfo m) { return m.ModID == modID; });
            ModInfo mi = new ModInfo(); mi.Name = name; mi.ModID = modID;
            mods.Add(mi);
            SaveConfig(mods);
        }

        public void RemoveFromConfig(string modID)
        {
            List<ModInfo> mods = GetConfig();
            mods.RemoveAll(delegate(ModInfo m) { return m.ModID == modID; });
            SaveConfig(mods);
        }

        public void RestoreMod(string modID, string friendlyName)
        {
            string modDir = Path.Combine(instdir, @"Backups\" + modID);
            if (!Directory.Exists(modDir)) return;

            string filesDir = Path.Combine(modDir, "files");
            if (Directory.Exists(filesDir))
            {
                string[] bFiles = Directory.GetFiles(filesDir, "*", SearchOption.AllDirectories);
                foreach (string bf in bFiles)
                {
                    string rel = bf.Substring(filesDir.Length).TrimStart('\\');
                    string tFile = Path.Combine(instdir, rel);
                    string tDir = Path.GetDirectoryName(tFile);
                    if (!Directory.Exists(tDir)) Directory.CreateDirectory(tDir);
                    File.Copy(bf, tFile, true);
                }
            }

            string addedTxt = Path.Combine(modDir, "added.txt");
            if (File.Exists(addedTxt))
            {
                string[] lines = File.ReadAllLines(addedTxt);
                foreach (string line in lines)
                {
                    if (string.IsNullOrEmpty(line.Trim())) continue;
                    string tFile = Path.Combine(instdir, line);
                    if (File.Exists(tFile))
                    {
                        try { File.Delete(tFile); } catch { }
                    }
                }
            }
            try { Directory.Delete(modDir, true); } catch { }
            if (modID == "ImprovedContours")
                ClearGlslbCache(new string[] { "Contour_Default.glslb" });
            else if (modID == "GreenToWhiteFont")
                ClearGlslbCache(new string[] { "Font_Default.glslb" });
            else if (modID == "NightTermoVisor")
                ClearGlslbCache(new string[] { "NightVisor.glslb", "TermoVisor.glslb" });
            Log(TextManager.Get("str_172") + friendlyName);
        }

        public void BackupState(string modID, string friendlyName, List<string> filesToBackup, List<string> filesToDeleteOnRestore)
        {
            if (!chkBackup.Checked) return;
            string bDir = Path.Combine(instdir, @"Backups\" + modID);
            if (!Directory.Exists(bDir)) Directory.CreateDirectory(bDir);

            if (filesToBackup != null && filesToBackup.Count > 0)
            {
                string filesBackupDir = Path.Combine(bDir, "files");
                foreach (string f in filesToBackup)
                {
                    if (File.Exists(f))
                    {
                        string rel = f.Substring(instdir.Length).TrimStart('\\');
                        string dest = Path.Combine(filesBackupDir, rel);
                        string destDir = Path.GetDirectoryName(dest);
                        if (!Directory.Exists(destDir)) Directory.CreateDirectory(destDir);
                        if (!File.Exists(dest)) File.Copy(f, dest, true);
                    }
                }
            }

            if (filesToDeleteOnRestore != null && filesToDeleteOnRestore.Count > 0)
            {
                string addedTxt = Path.Combine(bDir, "added.txt");
                if (File.Exists(addedTxt)) File.Delete(addedTxt);
                List<string> relLines = new List<string>();
                foreach (string f in filesToDeleteOnRestore)
                {
                    relLines.Add(f.Substring(instdir.Length).TrimStart('\\'));
                }
                File.WriteAllLines(addedTxt, relLines.ToArray());
            }

            AddToConfig(friendlyName, modID);
        }

        public bool RadarBackupExists()
        {
            string backupDir = Path.Combine(instdir, @"Backups\RadarColor");
            return Directory.Exists(backupDir);
        }

        void btnMapInstall_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(instdir)) { Log(TextManager.Get("str_286")); return; }
            string targetDir = Path.Combine(instdir, @"data\art\intrface");
            string sourceDir = Path.Combine(scriptdir, "KK");

            if (Directory.Exists(sourceDir))
            {
                string[] filesToInstall = Directory.GetFiles(sourceDir, "WRLD*.FRM");
                if (filesToInstall.Length > 0)
                {
                    List<string> tBackup = new List<string>();
                    List<string> tAdded = new List<string>();
                    foreach (string f in filesToInstall)
                    {
                        string targetFile = Path.Combine(targetDir, Path.GetFileName(f));
                        if (File.Exists(targetFile)) tBackup.Add(targetFile); else tAdded.Add(targetFile);
                    }
                    BackupState("MapKK", TextManager.Get("str_182"), tBackup, tAdded);

                    if (!Directory.Exists(targetDir)) Directory.CreateDirectory(targetDir);
                    foreach (string f in filesToInstall)
                    {
                        File.Copy(f, Path.Combine(targetDir, Path.GetFileName(f)), true);
                    }
                    Log(TextManager.Get("str_183"));
                }
                else
                {
                    Log(TextManager.Get("str_184") + sourceDir);
                }
            }
            else
            {
                Log(TextManager.Get("str_185"));
            }
        }

        string newBlockText =
@"LMenuTalkPic         = talkpe1.png
LMenuTalkPicDn       = talkpe2.png
LMenuLookPic         = LOOKNPE.PNG
LMenuLookPicDn       = LOOKHPE.PNG
LMenuCancelPic       = cancelpe1.png
LMenuCancelPicDn     = cancelpe2.png
LMenuUsePic          = usepe1.png
LMenuUsePicDn        = usepe2.png
LMenuRotatePic       = roundpe1.png
LMenuRotatePicDn     = roundpe2.png
LMenuGMFollowPic     = lmenu_gmfollow_up.png
LMenuGMFollowPicDn   = lmenu_gmfollow_dn.png
LMenuDropPic         = droppe1.png
LMenuDropPicDn       = droppe2.png
LMenuUnloadPic       = unloadpe1.png
LMenuUnloadPicDn     = unloadpe2.png
LMenuSortUpPic       = lmenu_sortup_up.png
LMenuSortUpPicDn     = lmenu_sortup_dn.png
LMenuSortDownPic     = lmenu_sortdown_up.png
LMenuSortDownPicDn   = lmenu_sortdown_dn.png
LMenuPickItemPic     = lmenu_pickitem_up.png
LMenuPickItemPicDn   = lmenu_pickitem_dn.png
LMenuPushPic         = LMenuPushPic.png
LMenuPushPicDn       = LMenuPushPicDn.png
LMenuBagPic          = invenpe1.png
LMenuBagPicDn        = invenpe2.png
LMenuSkillPic        = skillpe1.png
LMenuSkillPicDn      = skillpe2.png
LMenuBarterOpenPic   = lmenu_barter_open_up.png
LMenuBarterOpenPicDn = lmenu_barter_open_dn.png
LMenuBarterHidePic   = lmenu_barter_hide_up.png
LMenuBarterHidePicDn = lmenu_barter_hide_dn.png
LMenuGmapKickPic     = lmenu_gmap_kick_up.png
LMenuGmapKickPicDn   = lmenu_gmap_kick_dn.png
LMenuGmapRulePic     = lmenu_gmap_rule_up.png
LMenuGmapRulePicDn   = lmenu_gmap_rule_dn.png
LMenuVoteUpPic       = lmenu_voteup_up.png
LMenuVoteUpPicDn     = lmenu_voteup_dn.png
LMenuVoteDownPic     = lmenu_votedown_up.png
LMenuVoteDownPicDn   = lmenu_votedown_dn.png
LMenuNodeHeight      = 40";

        void InstallPureEvil(string sourceFolder, string modName)
        {
            if (string.IsNullOrEmpty(instdir)) { Log(TextManager.Get("str_286")); return; }
            string artDir = Path.Combine(instdir, @"data\art\intrface");
            string sourceDir = Path.Combine(scriptdir, sourceFolder);
            string iniPath = Path.Combine(artDir, "default.ini");

            if (!File.Exists(iniPath))
            {
                Log(TextManager.Get("str_186"));
                return;
            }

            Encoding enc = Encoding.GetEncoding(1251);
            List<string> lines = new List<string>(File.ReadAllLines(iniPath, enc));

            bool isPureEvilActive = false;
            foreach (string line in lines)
            {
                if (Regex.IsMatch(line, @"^\s*#\s*TeslaPanelPic")) { isPureEvilActive = true; break; }
                else if (Regex.IsMatch(line, @"^\s*TeslaPanelPic")) { isPureEvilActive = false; break; }
            }

            if (!isPureEvilActive)
            {
                Log(TextManager.Get("str_187"));
                return;
            }

            int startIdx = -1; int endIdx = -1;
            for (int i = 0; i < lines.Count; i++)
            {
                if (lines[i].Contains(TextManager.Get("str_188"))) startIdx = i;
                if (lines[i].Contains(TextManager.Get("str_189"))) endIdx = i;
            }

            if (startIdx == -1 || endIdx == -1)
            {
                Log(TextManager.Get("str_190"));
                return;
            }

            List<string> tBackup = new List<string>();
            tBackup.Add(iniPath);
            List<string> tAdded = new List<string>();

            for (int i = startIdx + 1; i < endIdx; i++)
            {
                Match m = Regex.Match(lines[i], @"=\s*([^#\s]+)");
                if (m.Success)
                {
                    string originalFile = m.Groups[1].Value.Trim();
                    if (originalFile.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                    {
                        string targetFilePath = Path.Combine(artDir, originalFile);
                        if (File.Exists(targetFilePath))
                        {
                            if (!tBackup.Contains(targetFilePath)) tBackup.Add(targetFilePath);
                        }
                    }
                }
            }

            string[] newPngs = new string[0];
            if (Directory.Exists(sourceDir))
            {
                newPngs = Directory.GetFiles(sourceDir, "*.png");
                foreach (string png in newPngs)
                {
                    string tFile = Path.Combine(artDir, Path.GetFileName(png));
                    if (File.Exists(tFile))
                    {
                        if (!tBackup.Contains(tFile)) tBackup.Add(tFile);
                    }
                    else
                    {
                        if (!tAdded.Contains(tFile)) tAdded.Add(tFile);
                    }
                }
            }

            string friendlyName = modName.Contains("Trans") ? TextManager.Get("str_191") : TextManager.Get("str_192");
            BackupState("PureEvil", friendlyName, tBackup, tAdded);

            if (Directory.Exists(sourceDir))
            {
                foreach (string png in newPngs)
                {
                    File.Copy(png, Path.Combine(artDir, Path.GetFileName(png)), true);
                }
            }

            List<string> newIniContent = new List<string>();
            for (int i = 0; i <= startIdx + 1; i++) newIniContent.Add(lines[i]);
            newIniContent.Add(newBlockText);
            newIniContent.Add("");
            for (int i = endIdx - 1; i < lines.Count; i++) newIniContent.Add(lines[i]);

            File.WriteAllLines(iniPath, newIniContent.ToArray(), enc);
            Log(TextManager.Get("str_193") + friendlyName + TextManager.Get("str_194"));
        }

        void btnPureGreen_Click(object sender, EventArgs e) { InstallPureEvil("PE", "PureEvil_Green"); }
        void btnPureTrans_Click(object sender, EventArgs e) { InstallPureEvil(@"PE\Trans", "PureEvil_Trans"); }

        void btnWallInstall_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(instdir)) { Log(TextManager.Get("str_286")); return; }
            string targetDir = Path.Combine(instdir, @"data\art\walls");
            string sourceDir = Path.Combine(scriptdir, "WL");

            if (Directory.Exists(sourceDir))
            {
                string[] files = Directory.GetFiles(sourceDir, "*", SearchOption.AllDirectories);
                if (files.Length > 0)
                {
                    List<string> tBackup = new List<string>();
                    List<string> tAdded = new List<string>();
                    foreach (string f in files)
                    {
                        string rel = f.Substring(sourceDir.Length).TrimStart('\\');
                        string tFile = Path.Combine(targetDir, rel);
                        if (File.Exists(tFile)) tBackup.Add(tFile); else tAdded.Add(tFile);
                    }
                    BackupState("GrayWalls", TextManager.Get("str_195"), tBackup, tAdded);

                    if (!Directory.Exists(targetDir)) Directory.CreateDirectory(targetDir);
                    foreach (string f in files)
                    {
                        string rel = f.Substring(sourceDir.Length).TrimStart('\\');
                        string dest = Path.Combine(targetDir, rel);
                        string destDir = Path.GetDirectoryName(dest);
                        if (!Directory.Exists(destDir)) Directory.CreateDirectory(destDir);
                        File.Copy(f, dest, true);
                    }
                    Log(TextManager.Get("str_196"));
                }
            }
            else Log(TextManager.Get("str_197"));
        }

        void btnSonar_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(instdir)) { Log(TextManager.Get("str_286")); return; }
            string targetDir = Path.Combine(instdir, @"data\sound\sfx");
            string sourceFile = Path.Combine(scriptdir, @"RD\blip.wav");
            string targetFile = Path.Combine(targetDir, "blip.wav");

            if (File.Exists(sourceFile))
            {
                List<string> tBackup = new List<string>();
                List<string> tAdded = new List<string>();
                if (File.Exists(targetFile)) tBackup.Add(targetFile); else tAdded.Add(targetFile);
                BackupState("RadarSonar", TextManager.Get("str_198"), tBackup, tAdded);

                if (!Directory.Exists(targetDir)) Directory.CreateDirectory(targetDir);
                File.Copy(sourceFile, targetFile, true);
                Log(TextManager.Get("str_199"));
            }
            else Log(TextManager.Get("str_200"));
        }

        void SetRadarColor(string colorName, string folderName)
        {
            if (string.IsNullOrEmpty(instdir)) { Log(TextManager.Get("str_286")); return; }
            string targetDir = Path.Combine(instdir, @"data\art\intrface\radar");
            string sourceDir = Path.Combine(scriptdir, @"RD\" + folderName);

            if (!Directory.Exists(sourceDir))
            {
                Log(TextManager.Get("str_201") + folderName + TextManager.Get("str_202"));
                return;
            }

            string[] files = Directory.GetFiles(sourceDir, "*", SearchOption.AllDirectories);
            if (files.Length > 0)
            {
                if (!RadarBackupExists())
                {
                    List<string> tBackup = new List<string>();
                    List<string> tAdded = new List<string>();
                    foreach (string f in files)
                    {
                        string rel = f.Substring(sourceDir.Length).TrimStart('\\');
                        string tFile = Path.Combine(targetDir, rel);
                        if (File.Exists(tFile)) tBackup.Add(tFile); else tAdded.Add(tFile);
                    }
                    BackupState("RadarColor", colorName + TextManager.Get("str_203"), tBackup, tAdded);
                }

                if (!Directory.Exists(targetDir)) Directory.CreateDirectory(targetDir);
                foreach (string f in files)
                {
                    string rel = f.Substring(sourceDir.Length).TrimStart('\\');
                    string dest = Path.Combine(targetDir, rel);
                    string destDir = Path.GetDirectoryName(dest);
                    if (!Directory.Exists(destDir)) Directory.CreateDirectory(destDir);
                    File.Copy(f, dest, true);
                }
                Log(TextManager.Get("str_204") + colorName);
            }
        }

        void btnColor_Click(object sender, EventArgs e)
        {
            Button b = (Button)sender;
            string folder = (string)b.Tag;
            string colorName = b.Text;
            SetRadarColor(colorName, folder);
        }

        void btnColorCustom_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(instdir)) { Log(TextManager.Get("str_286")); return; }
            RadarColorizerForm rcf = new RadarColorizerForm(instdir, this);
            this.Controls.Add(rcf);
            rcf.BringToFront();
        }

        void btnRemoveDrugs_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(instdir)) { Log(TextManager.Get("str_286")); return; }
            string[] effects = new string[] {
                "2D_BlackWhite_ext.glsl", "2D_Contrast.glsl", "2D_Red.glsl",
                "2D_BlackWhite_ext.fx", "2D_Contrast.fx", "2D_Red.fx"
            };
            string effDir = Path.Combine(instdir, @"data\effects");
            if (Directory.Exists(effDir))
            {
                List<string> tBackup = new List<string>();
                foreach (string eff in effects)
                {
                    string effPath = Path.Combine(effDir, eff);
                    if (File.Exists(effPath)) tBackup.Add(effPath);
                }

                if (tBackup.Count < effects.Length)
                {
                    Log(TextManager.Get("str_206"));
                }
                else
                {
                    BackupState("RemoveDrugs", TextManager.Get("str_207"), tBackup, new List<string>());
                    foreach (string f in tBackup)
                    {
                        try { File.Delete(f); } catch { }
                    }
                    Log(TextManager.Get("str_208"));
                }
            }
            else Log(TextManager.Get("str_209"));
        }

        void btnInstallLS_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(instdir)) { Log(TextManager.Get("str_286")); return; }
            string targetDir = Path.Combine(instdir, @"data\art\intrface");
            string sourceDir = Path.Combine(scriptdir, "LS");
            string dwebpPath = Path.Combine(sourceDir, "dwebp.exe");

            if (Directory.Exists(sourceDir))
            {
                string[] files = Directory.GetFiles(sourceDir, "*", SearchOption.AllDirectories);
                List<string> validFiles = new List<string>();
                string tlaSubToken = Path.DirectorySeparatorChar + "TLAQuests" + Path.DirectorySeparatorChar;
                foreach (string f in files)
                {
                    if (f.EndsWith("dwebp.exe", StringComparison.OrdinalIgnoreCase)) continue;
                    if (f.EndsWith("FOnlineTLAQuestViewer.exe", StringComparison.OrdinalIgnoreCase)) continue;
                    if (f.EndsWith("FOnlineQuestViewer.exe", StringComparison.OrdinalIgnoreCase)) continue;
                    if (f.IndexOf(tlaSubToken, StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    validFiles.Add(f);
                }

                if (validFiles.Count > 0)
                {
                    List<string> tBackup = new List<string>();
                    List<string> tAdded = new List<string>();
                    foreach (string file in validFiles)
                    {
                        string relativePath = file.Substring(sourceDir.Length).TrimStart('\\');
                        string targetFile = Path.Combine(targetDir, relativePath);
                        if (file.EndsWith(".webp", StringComparison.OrdinalIgnoreCase))
                        {
                            targetFile = Path.ChangeExtension(targetFile, ".png");
                        }
                        if (File.Exists(targetFile)) tBackup.Add(targetFile); else tAdded.Add(targetFile);
                    }
                    BackupState("LoginScreenAWTD", TextManager.Get("str_210"), tBackup, tAdded);

                    if (!Directory.Exists(targetDir)) Directory.CreateDirectory(targetDir);

                    foreach (string file in validFiles)
                    {
                        string relativePath = file.Substring(sourceDir.Length).TrimStart('\\');
                        string targetFile = Path.Combine(targetDir, relativePath);
                        string targetParent = Path.GetDirectoryName(targetFile);
                        if (!Directory.Exists(targetParent)) Directory.CreateDirectory(targetParent);

                        if (file.EndsWith(".webp", StringComparison.OrdinalIgnoreCase))
                        {
                            string targetPng = Path.ChangeExtension(targetFile, ".png");
                            string processArgs = "-quiet \"" + file + "\" -o \"" + targetPng + "\"";

                            ProcessStartInfo pinfo = new ProcessStartInfo();
                            pinfo.FileName = dwebpPath;
                            pinfo.Arguments = processArgs;
                            pinfo.UseShellExecute = false;
                            pinfo.CreateNoWindow = true;
                            pinfo.WindowStyle = ProcessWindowStyle.Hidden;

                            Process p = Process.Start(pinfo);
                            p.WaitForExit();
                        }
                        else
                        {
                            File.Copy(file, targetFile, true);
                        }
                    }
                    Log(TextManager.Get("str_211"));
                }
            }
            else Log(TextManager.Get("str_212"));
        }

        void btnReplaceHex_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(instdir)) { Log(TextManager.Get("str_286")); return; }
            string targetDir = Path.Combine(instdir, @"data\art\misc\flame");
            string[] files = new string[] { "flame.fofrm", "flame1.png", "flame2.png", "flame3.png", "flame4.png" };

            bool anyExists = false;
            foreach (string f in files)
            {
                if (File.Exists(Path.Combine(scriptdir, @"RD\" + f))) anyExists = true;
            }
            if (!anyExists) { Log(TextManager.Get("str_215")); return; }

            List<string> tBackup = new List<string>();
            List<string> tAdded = new List<string>();

            if (!Directory.Exists(targetDir)) Directory.CreateDirectory(targetDir);

            foreach (string f in files)
            {
                string sourceFile = Path.Combine(scriptdir, @"RD\" + f);
                string targetFile = Path.Combine(targetDir, f);
                if (File.Exists(sourceFile))
                {
                    if (File.Exists(targetFile)) tBackup.Add(targetFile); else tAdded.Add(targetFile);
                }
            }

            BackupState("ReplaceHex", TextManager.Get("str_213"), tBackup, tAdded);

            foreach (string f in files)
            {
                string sourceFile = Path.Combine(scriptdir, @"RD\" + f);
                string targetFile = Path.Combine(targetDir, f);
                if (File.Exists(sourceFile))
                {
                    File.Copy(sourceFile, targetFile, true);
                }
            }
            Log(TextManager.Get("str_214"));
        }


        private void ClearGlslbCache(string[] fileNames)
        {
            try
            {
                string cacheDir = Path.Combine(instdir, @"data\cache");
                if (!Directory.Exists(cacheDir)) return;
                string specificDir = Path.Combine(cacheDir, "fonline.anotherwaytodie.ru.4002");
                if (Directory.Exists(specificDir))
                {
                    foreach (string fileName in fileNames)
                    {
                        string f = Path.Combine(specificDir, fileName);
                        if (File.Exists(f)) { try { File.Delete(f); } catch { } }
                    }
                }
                else
                {
                    string[] subdirs = Directory.GetDirectories(cacheDir);
                    foreach (string sub in subdirs)
                    {
                        foreach (string fileName in fileNames)
                        {
                            string f = Path.Combine(sub, fileName);
                            if (File.Exists(f)) { try { File.Delete(f); } catch { } }
                        }
                    }
                }
            }
            catch { }
        }

        void btnNightTermo_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(instdir)) { Log(TextManager.Get("str_286")); return; }
            string targetDir = Path.Combine(instdir, @"data\effects");
            string sourceFile1 = Path.Combine(scriptdir, @"RD\NightVisor.glsl");
            string sourceFile2 = Path.Combine(scriptdir, @"RD\TermoVisor.glsl");
            string targetFile1 = Path.Combine(targetDir, "NightVisor.glsl");
            string targetFile2 = Path.Combine(targetDir, "TermoVisor.glsl");

            if (File.Exists(sourceFile1) || File.Exists(sourceFile2))
            {
                List<string> tBackup = new List<string>();
                List<string> tAdded = new List<string>();

                if (File.Exists(targetFile1)) tBackup.Add(targetFile1); else tAdded.Add(targetFile1);
                if (File.Exists(targetFile2)) tBackup.Add(targetFile2); else tAdded.Add(targetFile2);

                BackupState("NightTermoVisor", TextManager.Get("str_291"), tBackup, tAdded);
                if (!Directory.Exists(targetDir)) Directory.CreateDirectory(targetDir);

                if (File.Exists(sourceFile1)) File.Copy(sourceFile1, targetFile1, true);
                if (File.Exists(sourceFile2)) File.Copy(sourceFile2, targetFile2, true);

                ClearGlslbCache(new string[] { "NightVisor.glslb", "TermoVisor.glslb" });
                Log(TextManager.Get("str_292"));
            }
            else Log(TextManager.Get("str_215"));
        }

        void btnContours_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(instdir)) { Log(TextManager.Get("str_286")); return; }
            string targetDir = Path.Combine(instdir, @"data\effects");
            string sourceFile = Path.Combine(scriptdir, @"RD\Contour_Default.glsl");
            string targetFile = Path.Combine(targetDir, "Contour_Default.glsl");

            if (File.Exists(sourceFile))
            {
                List<string> tBackup = new List<string>();
                List<string> tAdded = new List<string>();
                if (File.Exists(targetFile)) tBackup.Add(targetFile); else tAdded.Add(targetFile);
                BackupState("ImprovedContours", TextManager.Get("str_287"), tBackup, tAdded);

                if (!Directory.Exists(targetDir)) Directory.CreateDirectory(targetDir);
                File.Copy(sourceFile, targetFile, true);
                ClearGlslbCache(new string[] { "Contour_Default.glslb" });
                Log(TextManager.Get("str_288"));
            }
            else Log(TextManager.Get("str_215"));
        }

        void btnGreenToWhite_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(instdir)) { Log(TextManager.Get("str_286")); return; }
            string targetDir = Path.Combine(instdir, @"data\effects");
            string sourceFile = Path.Combine(scriptdir, @"RD\Font_Default.glsl");
            string targetFile = Path.Combine(targetDir, "Font_Default.glsl");

            if (File.Exists(sourceFile))
            {
                List<string> tBackup = new List<string>();
                List<string> tAdded = new List<string>();
                if (File.Exists(targetFile)) tBackup.Add(targetFile); else tAdded.Add(targetFile);
                BackupState("GreenToWhiteFont", TextManager.Get("str_289"), tBackup, tAdded);

                if (!Directory.Exists(targetDir)) Directory.CreateDirectory(targetDir);
                File.Copy(sourceFile, targetFile, true);
                ClearGlslbCache(new string[] { "Font_Default.glslb" });
                Log(TextManager.Get("str_290"));
            }
            else Log(TextManager.Get("str_215"));
        }

        void btnGlobalRestore_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(instdir)) { Log(TextManager.Get("str_286")); return; }
            string backupsRoot = Path.Combine(instdir, "Backups");
            if (!Directory.Exists(backupsRoot))
            {
                Log(TextManager.Get("str_216"));
                return;
            }

            List<ModInfo> cfgMods = GetConfig();
            if (cfgMods.Count == 0)
            {
                Log(TextManager.Get("str_217"));
                return;
            }

            foreach (ModInfo modObj in cfgMods)
            {
                RestoreMod(modObj.ModID, modObj.Name);
            }

            SaveConfig(new List<ModInfo>());
            Log(TextManager.Get("str_218"));
        }


        private Panel factionIconsPanel;
        private PictureBox selectedIconBox = null;
        private string selectedIconPath = null;
        private TextBox factionNameTextBox;
        private Button applyFactionIconButton;

        void btnFactionIcons_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(instdir)) { Log(TextManager.Get("str_286")); return; }

            if (factionIconsPanel != null)
            {
                this.Controls.Remove(factionIconsPanel);
                factionIconsPanel.Dispose();
            }

            factionIconsPanel = new Panel();
            factionIconsPanel.Size = new Size(776, 630);
            factionIconsPanel.Location = new Point((806 - 780) / 2 - 12, (656 - 630) / 2 - 10);
            factionIconsPanel.BackColor = Color.FromArgb(20, 20, 20);
            factionIconsPanel.BorderStyle = BorderStyle.FixedSingle;

            Button btnCloseFI = new Button();
            btnCloseFI.Text = "X";
            btnCloseFI.Size = new Size(30, 30);
            btnCloseFI.Location = new Point(739, 5);
            btnCloseFI.FlatStyle = FlatStyle.Flat;
            btnCloseFI.ForeColor = Color.Red;
            btnCloseFI.Click += delegate(object s2, EventArgs ev2) { factionIconsPanel.Visible = false; };
            factionIconsPanel.Controls.Add(btnCloseFI);

            Label lblTitle = new Label();
            lblTitle.Text = TextManager.Get("str_293");
            lblTitle.Location = new Point(10, 10);
            lblTitle.AutoSize = true;
            lblTitle.ForeColor = Color.LightCoral;
            lblTitle.Font = new Font("Segoe UI", 10, FontStyle.Bold);
            factionIconsPanel.Controls.Add(lblTitle);

            FlowLayoutPanel gridPanel = new FlowLayoutPanel();
            gridPanel.Location = new Point(10, 40);
            gridPanel.Size = new Size(744, 480);
            gridPanel.AutoScroll = false;
            gridPanel.BackColor = Color.FromArgb(30, 30, 30);
            factionIconsPanel.Controls.Add(gridPanel);

            string fiDir = Path.Combine(scriptdir, "FI");
            if (Directory.Exists(fiDir))
            {
                string[] files = Directory.GetFiles(fiDir, "*.png");
                foreach (string file in files)
                {
                    PictureBox pb = new PictureBox();
                    pb.Size = new Size(32, 32);
                    pb.SizeMode = PictureBoxSizeMode.Zoom;
                    pb.Margin = new Padding(2);
                    pb.BackColor = Color.Transparent;
                    pb.Tag = file;
                    try
                    {
                        using (Stream stream = new FileStream(file, FileMode.Open, FileAccess.Read))
                        {
                            pb.Image = Image.FromStream(stream);
                        }
                    }
                    catch { continue; }

                    pb.Click += delegate(object psender, EventArgs pe)
                    {
                        if (selectedIconBox != null)
                        {
                            selectedIconBox.BackColor = Color.Transparent;
                            selectedIconBox.BorderStyle = BorderStyle.None;
                        }
                        selectedIconBox = (PictureBox)psender;
                        selectedIconBox.BackColor = Color.FromArgb(60, 60, 70);
                        selectedIconBox.BorderStyle = BorderStyle.FixedSingle;
                        selectedIconPath = (string)selectedIconBox.Tag;
                        ValidateFactionIconApply();
                    };
                    gridPanel.Controls.Add(pb);
                }
            }
            else
            {
                Label lblNoDir = new Label();
                lblNoDir.Text = "Папка FI не найдена!";
                lblNoDir.ForeColor = Color.LightGreen;
                lblNoDir.AutoSize = true;
                gridPanel.Controls.Add(lblNoDir);
            }

            Label lblName = new Label();
            lblName.Text = "Название:";
            lblName.Location = new Point(10, 545);
            lblName.AutoSize = true;
            lblName.ForeColor = Color.LightGreen;
            factionIconsPanel.Controls.Add(lblName);

            factionNameTextBox = new TextBox();
            factionNameTextBox.Location = new Point(100, 542);
            factionNameTextBox.Size = new Size(200, 25);
            factionNameTextBox.BackColor = Color.FromArgb(40, 40, 40);
            factionNameTextBox.ForeColor = Color.White;
            factionNameTextBox.TextChanged += delegate(object ts, EventArgs te) { ValidateFactionIconApply(); };
            factionIconsPanel.Controls.Add(factionNameTextBox);

            applyFactionIconButton = new Button();
            applyFactionIconButton.Text = "Применить";
            applyFactionIconButton.Location = new Point(320, 538);
            applyFactionIconButton.Size = new Size(120, 30);
            applyFactionIconButton.BackColor = Color.FromArgb(60, 60, 70);
            applyFactionIconButton.ForeColor = Color.LightGreen;
            applyFactionIconButton.FlatStyle = FlatStyle.Flat;
            applyFactionIconButton.Enabled = false;
            applyFactionIconButton.Click += delegate(object asender, EventArgs ae)
            {
                if (!string.IsNullOrEmpty(selectedIconPath) && !string.IsNullOrEmpty(factionNameTextBox.Text))
                {
                    string targetDir = Path.Combine(instdir, @"data\art\intrface");
                    if (!Directory.Exists(targetDir)) Directory.CreateDirectory(targetDir);
                    string targetFile = Path.Combine(targetDir, factionNameTextBox.Text + "_emblem.png");
                    try
                    {
                        File.Copy(selectedIconPath, targetFile, true);
                        MessageBox.Show("Иконка успешно установлена как " + factionNameTextBox.Text + "_emblem.png", "Успех", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        factionIconsPanel.Visible = false;
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("Ошибка при копировании: " + ex.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
            };
            factionIconsPanel.Controls.Add(applyFactionIconButton);

            this.Controls.Add(factionIconsPanel);
            factionIconsPanel.BringToFront();
        }

        private void ValidateFactionIconApply()
        {
            if (applyFactionIconButton == null || factionNameTextBox == null) return;
            string txt = factionNameTextBox.Text;
            bool isValidText = txt.Length > 0 && !txt.Contains(" ");
            applyFactionIconButton.Enabled = (selectedIconPath != null && isValidText);
        }

        void btnSelectiveRestore_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(instdir)) { Log(TextManager.Get("str_286")); return; }
            List<ModInfo> cfgMods = GetConfig();
            if (cfgMods.Count == 0)
            {
                MessageBox.Show(TextManager.Get("str_219"), TextManager.Get("str_220"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            Panel selForm = new Panel();
            selForm.Size = new Size(350, 400);
            selForm.Location = new Point((806 - 350) / 2, (656 - 400) / 2);
            selForm.BackColor = Color.FromArgb(20, 20, 20);
            selForm.BorderStyle = BorderStyle.FixedSingle;
            selForm.AutoScroll = true;

            Button btnCloseSel = new Button();
            btnCloseSel.Text = "X";
            btnCloseSel.Size = new Size(30, 30);
            btnCloseSel.Location = new Point(300, 5);
            btnCloseSel.FlatStyle = FlatStyle.Flat;
            btnCloseSel.ForeColor = Color.Red;
            btnCloseSel.Click += delegate(object s2, EventArgs ev2) { selForm.Visible = false; };
            selForm.Controls.Add(btnCloseSel);

            Label lblTitle = new Label();
            lblTitle.Text = TextManager.Get("str_221");
            lblTitle.Location = new Point(10, 10);
            lblTitle.AutoSize = true;
            lblTitle.ForeColor = Color.LightGreen;
            selForm.Controls.Add(lblTitle);

            int y = 45;
            foreach (ModInfo mod in cfgMods)
            {
                Button btn = new Button();
                btn.Text = TextManager.Get("str_222") + mod.Name;
                btn.Location = new Point(10, y);
                btn.Size = new Size(310, 30);
                btn.Tag = mod;
                btn.Click += delegate(object s, EventArgs ev)
                {
                    Button btnClick = (Button)s;
                    ModInfo tag = (ModInfo)btnClick.Tag;
                    RestoreMod(tag.ModID, tag.Name);
                    RemoveFromConfig(tag.ModID);
                    btnClick.Enabled = false;
                    btnClick.Text = TextManager.Get("str_223");
                };
                selForm.Controls.Add(btn);
                y += 35;
            }

            this.Controls.Add(selForm);
            selForm.BringToFront();
        }

        void btnDescription_Click(object sender, EventArgs e)
        {
            Panel descPanel = new Panel();
            descPanel.Size = new Size(776, 630);
            descPanel.Location = new Point((806 - 780) / 2 - 12, (656 - 630) / 2 - 10);
            descPanel.BackColor = Color.FromArgb(20, 20, 20);
            descPanel.BorderStyle = BorderStyle.FixedSingle;

            Button btnCloseDesc = new Button();
            btnCloseDesc.Text = "X";
            btnCloseDesc.Size = new Size(30, 30);
            btnCloseDesc.Location = new Point(739, 5);
            btnCloseDesc.FlatStyle = FlatStyle.Flat;
            btnCloseDesc.ForeColor = Color.Red;
            btnCloseDesc.Click += delegate(object s2, EventArgs ev2) { descPanel.Visible = false; };
            descPanel.Controls.Add(btnCloseDesc);

            Label lblTitle = new Label();
            lblTitle.Text = TextManager.Get("str_224");
            lblTitle.Location = new Point(10, 10);
            lblTitle.AutoSize = true;
            lblTitle.ForeColor = Color.LightGreen;
            descPanel.Controls.Add(lblTitle);

            RichTextBox rtb = new RichTextBox();
            rtb.Location = new Point(10, 40);
            rtb.Size = new Size(750, 570);
            rtb.ReadOnly = true;
            rtb.BackColor = Color.FromArgb(20, 20, 20);
            rtb.ForeColor = Color.White;
            rtb.BorderStyle = BorderStyle.None;
            descPanel.Controls.Add(rtb);

            this.Controls.Add(descPanel);
            descPanel.BringToFront();

            FOnlineInfo.ScrollBarHelper.AttachDarkVScroll(rtb, descPanel);

            string text = TextManager.Get("str_226");
            string[] lines = text.Split(new string[] { "\r\n", "\n" }, StringSplitOptions.None);
            Font headerFont = new Font("Segoe UI", 14f, FontStyle.Bold);
            Font normalFont = new Font("Segoe UI", 11f, FontStyle.Regular);
            foreach (string line in lines)
            {
                string parsedLine;
                if (TextManager.IsHeaderLine(line, out parsedLine))
                {
                    rtb.SelectionStart = rtb.TextLength;
                    rtb.SelectionLength = 0;
                    rtb.SelectionColor = Color.LightSkyBlue;
                    rtb.SelectionFont = headerFont;
                    rtb.AppendText(parsedLine + "\n");
                }
                else
                {
                    rtb.SelectionStart = rtb.TextLength;
                    rtb.SelectionLength = 0;
                    rtb.SelectionColor = Color.White;
                    rtb.SelectionFont = normalFont;
                    rtb.AppendText(line + "\n");
                }
            }
            rtb.Select(0, 0);
            rtb.ScrollToCaret();
        }
    }

    public class RadarColorizerForm : Panel
    {
        private string instdir;
        private string baseDir;
        private string backupDir;
        private FOnlineModderModule mainForm;
        private Image originalPreviewImage = null;

        private Panel colorPalettePanel;
        private PictureBox previewBox;
        private TrackBar saturationTrackBar;
        private Label saturationLabel;
        private TrackBar brightnessTrackBar;
        private Label brightnessLabel;
        private Button applyButton;
        private Button restoreButton;
        private Label backupStatusLabel;
        private Label previewTitleLabel;
        private Panel leftPanel;
        private Panel rightPanel;
        private Panel bottomPanel;

        private Color selectedColor = Color.Red;
        private Bitmap paletteBitmap;

        public RadarColorizerForm(string instdir, FOnlineModderModule mainForm)
        {
            this.instdir = instdir;
            this.mainForm = mainForm;
            baseDir = Path.Combine(instdir, @"data\art\intrface\radar");
            backupDir = Path.Combine(instdir, @"Backups\RadarColor\files\data\art\intrface\radar");

            InitializeComponent();
            LoadOriginalPreview();
            UpdatePreview();
        }

        private void InitializeComponent()
        {
            this.Text = TextManager.Get("str_227");
            this.Size = new Size(720, 520);
            this.Location = new Point((806 - 720) / 2, (656 - 520) / 2);
            this.BackColor = Color.FromArgb(20, 20, 20);
            this.BorderStyle = BorderStyle.FixedSingle;
            this.ForeColor = Color.LightGreen;

            Button btnCloseRcf = new Button();
            btnCloseRcf.Text = "X";
            btnCloseRcf.Size = new Size(30, 30);
            btnCloseRcf.Location = new Point(680, 5);
            btnCloseRcf.FlatStyle = FlatStyle.Flat;
            btnCloseRcf.ForeColor = Color.Red;
            btnCloseRcf.Click += delegate(object s2, EventArgs ev2) { this.Visible = false; };
            this.Controls.Add(btnCloseRcf);

            Label lblRcfTitle = new Label();
            lblRcfTitle.Text = TextManager.Get("str_227");
            lblRcfTitle.Location = new Point(10, 10);
            lblRcfTitle.AutoSize = true;
            lblRcfTitle.ForeColor = Color.LightGreen;
            this.Controls.Add(lblRcfTitle);

            backupStatusLabel = new Label();
            backupStatusLabel.Text = TextManager.Get("str_228");
            backupStatusLabel.Dock = DockStyle.Top;
            backupStatusLabel.Height = 30;
            backupStatusLabel.TextAlign = ContentAlignment.MiddleCenter;
            backupStatusLabel.Font = new Font("Tahoma", 9F, FontStyle.Italic);
            backupStatusLabel.ForeColor = Color.LightGreen;
            backupStatusLabel.BackColor = this.BackColor;
            this.Controls.Add(backupStatusLabel);

            leftPanel = new Panel();
            leftPanel.Bounds = new Rectangle(15, 40, 320, 370);
            leftPanel.BackColor = this.BackColor;
            this.Controls.Add(leftPanel);

            Label paletteLabel = new Label();
            paletteLabel.Text = TextManager.Get("str_229");
            paletteLabel.Bounds = new Rectangle(0, 0, 320, 20);
            paletteLabel.Font = new Font("Tahoma", 9F, FontStyle.Bold);
            paletteLabel.ForeColor = Color.LightGreen;
            leftPanel.Controls.Add(paletteLabel);

            colorPalettePanel = new Panel();
            colorPalettePanel.Bounds = new Rectangle(0, 25, 320, 180);
            colorPalettePanel.BorderStyle = BorderStyle.Fixed3D;
            colorPalettePanel.BackColor = Color.Black;
            colorPalettePanel.Paint += new PaintEventHandler(ColorPalettePanel_Paint);
            colorPalettePanel.MouseDown += new MouseEventHandler(ColorPalettePanel_MouseDown);
            colorPalettePanel.MouseMove += new MouseEventHandler(ColorPalettePanel_MouseMove);
            colorPalettePanel.Cursor = Cursors.Hand;
            leftPanel.Controls.Add(colorPalettePanel);

            GeneratePaletteBitmap(320, 180);

            saturationLabel = new Label();
            saturationLabel.Text = TextManager.Get("str_230");
            saturationLabel.Bounds = new Rectangle(0, 215, 320, 20);
            saturationLabel.Font = new Font("Tahoma", 8.5F);
            saturationLabel.ForeColor = Color.LightGreen;
            leftPanel.Controls.Add(saturationLabel);

            saturationTrackBar = new TrackBar();
            saturationTrackBar.Bounds = new Rectangle(0, 235, 320, 45);
            saturationTrackBar.Minimum = 0;
            saturationTrackBar.Maximum = 100;
            saturationTrackBar.Value = 80;
            saturationTrackBar.TickFrequency = 10;
            saturationTrackBar.BackColor = this.BackColor;
            saturationTrackBar.ForeColor = Color.LightGreen;
            saturationTrackBar.ValueChanged += new EventHandler(Slider_ValueChanged);
            leftPanel.Controls.Add(saturationTrackBar);

            brightnessLabel = new Label();
            brightnessLabel.Text = TextManager.Get("str_231");
            brightnessLabel.Bounds = new Rectangle(0, 285, 320, 20);
            brightnessLabel.Font = new Font("Tahoma", 8.5F);
            brightnessLabel.ForeColor = Color.LightGreen;
            leftPanel.Controls.Add(brightnessLabel);

            brightnessTrackBar = new TrackBar();
            brightnessTrackBar.Bounds = new Rectangle(0, 305, 320, 45);
            brightnessTrackBar.Minimum = -100;
            brightnessTrackBar.Maximum = 100;
            brightnessTrackBar.Value = 0;
            brightnessTrackBar.TickFrequency = 20;
            brightnessTrackBar.BackColor = this.BackColor;
            brightnessTrackBar.ForeColor = Color.LightGreen;
            brightnessTrackBar.ValueChanged += new EventHandler(Slider_ValueChanged);
            leftPanel.Controls.Add(brightnessTrackBar);

            rightPanel = new Panel();
            rightPanel.Bounds = new Rectangle(350, 40, 340, 370);
            rightPanel.BackColor = this.BackColor;
            this.Controls.Add(rightPanel);

            previewTitleLabel = new Label();
            previewTitleLabel.Text = TextManager.Get("str_232");
            previewTitleLabel.Bounds = new Rectangle(0, 0, 340, 20);
            previewTitleLabel.Font = new Font("Tahoma", 9F, FontStyle.Bold);
            previewTitleLabel.ForeColor = Color.LightGreen;
            rightPanel.Controls.Add(previewTitleLabel);

            previewBox = new PictureBox();
            previewBox.Bounds = new Rectangle(0, 25, 340, 340);
            previewBox.BorderStyle = BorderStyle.FixedSingle;
            previewBox.SizeMode = PictureBoxSizeMode.Zoom;
            previewBox.BackColor = Color.FromArgb(40, 40, 40);
            rightPanel.Controls.Add(previewBox);

            bottomPanel = new Panel();
            bottomPanel.Bounds = new Rectangle(15, 420, 675, 50);
            bottomPanel.BackColor = this.BackColor;
            this.Controls.Add(bottomPanel);

            restoreButton = new Button();
            restoreButton.Text = TextManager.Get("str_233");
            restoreButton.Bounds = new Rectangle(0, 5, 200, 40);
            restoreButton.Font = new Font("Tahoma", 9F);
            restoreButton.BackColor = Color.FromArgb(60,60,70);
            restoreButton.ForeColor = Color.LightGreen;
            restoreButton.FlatStyle = FlatStyle.Flat;
            restoreButton.Click += new EventHandler(RestoreButton_Click);
            bottomPanel.Controls.Add(restoreButton);

            applyButton = new Button();
            applyButton.Text = TextManager.Get("str_234");
            applyButton.Bounds = new Rectangle(435, 5, 240, 40);
            applyButton.Font = new Font("Tahoma", 10F, FontStyle.Bold);
            applyButton.BackColor = Color.FromArgb(60,60,70);
            applyButton.ForeColor = Color.LightGreen;
            applyButton.FlatStyle = FlatStyle.Flat;
            applyButton.Click += new EventHandler(ApplyButton_Click);
            bottomPanel.Controls.Add(applyButton);
        }

        private void GeneratePaletteBitmap(int width, int height)
        {
            paletteBitmap = new Bitmap(width, height);
            using (Graphics g = Graphics.FromImage(paletteBitmap))
            {
                for (int x = 0; x < width; x++)
                {
                    float hue = (float)x / width * 360f;
                    for (int y = 0; y < height; y++)
                    {
                        float val = 1.0f - ((float)y / height);
                        Color col = ColorFromHSV(hue, 1.0f, val);
                        paletteBitmap.SetPixel(x, y, col);
                    }
                }
            }
        }

        private Color ColorFromHSV(float hue, float saturation, float value)
        {
            int hi = Convert.ToInt32(Math.Floor(hue / 60)) % 6;
            float f = hue / 60 - (float)Math.Floor(hue / 60);
            value = value * 255;
            int v = Convert.ToInt32(value);
            int p = Convert.ToInt32(value * (1 - saturation));
            int q = Convert.ToInt32(value * (1 - f * saturation));
            int t = Convert.ToInt32(value * (1 - (1 - f) * saturation));

            if (hi == 0) return Color.FromArgb(255, v, t, p);
            else if (hi == 1) return Color.FromArgb(255, q, v, p);
            else if (hi == 2) return Color.FromArgb(255, p, v, t);
            else if (hi == 3) return Color.FromArgb(255, p, q, v);
            else if (hi == 4) return Color.FromArgb(255, t, p, v);
            else return Color.FromArgb(255, v, p, q);
        }

        private void ColorPalettePanel_Paint(object sender, PaintEventArgs e)
        {
            if (paletteBitmap != null)
            {
                e.Graphics.DrawImage(paletteBitmap, 0, 0);
            }
        }

        private void PickColorFromMouse(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                int x = Math.Max(0, Math.Min(e.X, paletteBitmap.Width - 1));
                int y = Math.Max(0, Math.Min(e.Y, paletteBitmap.Height - 1));
                selectedColor = paletteBitmap.GetPixel(x, y);
                UpdatePreview();
            }
        }

        private void ColorPalettePanel_MouseDown(object sender, MouseEventArgs e)
        {
            PickColorFromMouse(e);
        }

        private void ColorPalettePanel_MouseMove(object sender, MouseEventArgs e)
        {
            PickColorFromMouse(e);
        }

        private void Slider_ValueChanged(object sender, EventArgs e)
        {
            saturationLabel.Text = TextManager.Get("str_235") + saturationTrackBar.Value + "%";
            brightnessLabel.Text = TextManager.Get("str_236") + brightnessTrackBar.Value + "%";
            UpdatePreview();
        }

        private void LoadOriginalPreview()
        {
            string previewPath = Path.Combine(backupDir, "radar00.png");
            if (!File.Exists(previewPath))
            {
                previewPath = Path.Combine(baseDir, "radar00.png");
            }
            if (!File.Exists(previewPath))
            {
                previewPath = Path.Combine(mainForm.scriptdir, @"RD\DarkGray\radar00.png");
            }

            if (File.Exists(previewPath))
            {
                using (Stream stream = new FileStream(previewPath, FileMode.Open, FileAccess.Read))
                {
                    originalPreviewImage = Image.FromStream(stream);
                }
            }
            else
            {
                Bitmap bmp = new Bitmap(256, 256);
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.Transparent);
                    g.DrawEllipse(new Pen(Color.White, 3), 10, 10, 236, 236);
                    g.DrawLine(new Pen(Color.White, 2), 128, 10, 128, 246);
                    g.DrawLine(new Pen(Color.White, 2), 10, 128, 246, 128);
                }
                originalPreviewImage = bmp;
            }
        }

        private Image ApplyColorization(Image srcImage, Color targetColor, float saturation, float brightness)
        {
            Bitmap destBitmap = new Bitmap(srcImage.Width, srcImage.Height, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(destBitmap))
            {
                float r = targetColor.R / 255f;
                float g_col = targetColor.G / 255f;
                float b = targetColor.B / 255f;

                float s = saturation;
                float br = brightness;

                float rw = 0.33f;
                float gw = 0.59f;
                float bw = 0.11f;

                ColorMatrix colorMatrix = new ColorMatrix(new float[][] {
                    new float[] { rw * (1f - s) + rw * r * s, rw * (1f - s) + rw * g_col * s, rw * (1f - s) + rw * b * s, 0, 0 },
                    new float[] { gw * (1f - s) + gw * r * s, gw * (1f - s) + gw * g_col * s, gw * (1f - s) + gw * b * s, 0, 0 },
                    new float[] { bw * (1f - s) + bw * r * s, bw * (1f - s) + bw * g_col * s, bw * (1f - s) + bw * b * s, 0, 0 },
                    new float[] { 0, 0, 0, 1, 0 },
                    new float[] { br, br, br, 0, 1 }
                });

                ImageAttributes attributes = new ImageAttributes();
                attributes.SetColorMatrix(colorMatrix, ColorMatrixFlag.Default, ColorAdjustType.Bitmap);

                g.DrawImage(srcImage, new Rectangle(0, 0, destBitmap.Width, destBitmap.Height),
                            0, 0, srcImage.Width, srcImage.Height, GraphicsUnit.Pixel, attributes);
            }
            return destBitmap;
        }

        private void UpdatePreview()
        {
            if (originalPreviewImage == null) return;

            float sat = saturationTrackBar.Value / 100f;
            float br = brightnessTrackBar.Value / 100f;

            Image oldImg = previewBox.Image;
            previewBox.Image = ApplyColorization(originalPreviewImage, selectedColor, sat, br);
            if (oldImg != null) oldImg.Dispose();
        }

        private void ApplyButton_Click(object sender, EventArgs e)
        {
            float sat = saturationTrackBar.Value / 100f;
            float br = brightnessTrackBar.Value / 100f;

            if (!mainForm.RadarBackupExists())
            {
                string targetDir = Path.Combine(instdir, @"data\art\intrface\radar");
                List<string> tBackup = new List<string>();
                List<string> tAdded = new List<string>();
                for (int i = 0; i <= 34; i++)
                {
                    string fileName = "radar" + i.ToString("00") + ".png";
                    string tFile = Path.Combine(targetDir, fileName);
                    if (File.Exists(tFile)) tBackup.Add(tFile);
                    else tAdded.Add(tFile);
                }
                mainForm.BackupState("RadarColor", TextManager.Get("str_205"), tBackup, tAdded);
            }

            int count = 0;
            if (!Directory.Exists(baseDir)) Directory.CreateDirectory(baseDir);

            for (int i = 0; i <= 34; i++)
            {
                string fileName = "radar" + i.ToString("00") + ".png";
                string backupFile = Path.Combine(backupDir, fileName);
                string destFile = Path.Combine(baseDir, fileName);

                string sourceFile = File.Exists(backupFile) ? backupFile : Path.Combine(mainForm.scriptdir, @"RD\DarkGray\" + fileName);

                if (File.Exists(sourceFile))
                {
                    using (Stream stream = new FileStream(sourceFile, FileMode.Open, FileAccess.Read))
                    using (Image img = Image.FromStream(stream))
                    using (Image colorized = ApplyColorization(img, selectedColor, sat, br))
                    {
                        colorized.Save(destFile, ImageFormat.Png);
                    }
                    count++;
                }
            }

            MessageBox.Show(TextManager.Get("str_237") + count, TextManager.Get("str_238"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            this.Visible = false;
        }

        private void RestoreButton_Click(object sender, EventArgs e)
        {
            if (MessageBox.Show(TextManager.Get("str_239"), TextManager.Get("str_240"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                mainForm.RestoreMod("RadarColor", TextManager.Get("str_241"));
                mainForm.RemoveFromConfig("RadarColor");
                UpdatePreview();
                MessageBox.Show(TextManager.Get("str_242"), TextManager.Get("str_243"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }
    }
}

namespace ClassicPipBoy
{
    public class PipBoyModule : UserControl
    {
        public PipBoyModule()
        {
            this.BackColor = Color.FromArgb(10, 20, 10);
            this.ForeColor = Color.FromArgb(0, 255, 0);
            this.Dock = DockStyle.Fill;
            this.Font = new Font("Courier New", 12F, FontStyle.Regular);
        }
    }

    public class FOnline2FixModule : PipBoyModule
    {
        private PipBoyForm _parent;
        public FOnline2FixModule(PipBoyForm parent)
        {
            _parent = parent;
            Label lbl = new Label();
            lbl.Text = TextManager.Get("str_244");
            lbl.ForeColor = Color.Lime;
            lbl.Font = new Font("Courier New", 14F, FontStyle.Bold);
            lbl.Dock = DockStyle.Top;
            lbl.Height = 150;
            lbl.TextAlign = ContentAlignment.MiddleCenter;
            this.Controls.Add(lbl);
            Button btnYes = new Button();
            btnYes.Text = TextManager.Get("str_245");
            btnYes.FlatStyle = FlatStyle.Flat;
            btnYes.ForeColor = Color.Lime;
            btnYes.BackColor = Color.FromArgb(20, 40, 20);
            btnYes.Location = new Point(290, 200);
            btnYes.Size = new Size(100, 40);
            btnYes.Font = new Font("Courier New", 12F, FontStyle.Bold);
            btnYes.Click += new EventHandler(BtnYes_Click);
            this.Controls.Add(btnYes);
            Button btnNo = new Button();
            btnNo.Text = TextManager.Get("str_246");
            btnNo.FlatStyle = FlatStyle.Flat;
            btnNo.ForeColor = Color.Lime;
            btnNo.BackColor = Color.FromArgb(40, 20, 20);
            btnNo.Location = new Point(410, 200);
            btnNo.Size = new Size(100, 40);
            btnNo.Font = new Font("Courier New", 12F, FontStyle.Bold);
            btnNo.Click += new EventHandler(BtnNo_Click);
            this.Controls.Add(btnNo);
        }
        private void BtnYes_Click(object sender, EventArgs e)
        {
            try
            {
                string sourcePath = string.IsNullOrEmpty(_parent.ClientPath) ? "FOnline.exe" : Path.Combine(_parent.ClientPath, "FOnline.exe");
                string destPath = string.IsNullOrEmpty(_parent.ClientPath) ? "FOnline 2.exe" : Path.Combine(_parent.ClientPath, "FOnline 2.exe");
                if (File.Exists(sourcePath))
                {
                    File.Copy(sourcePath, destPath, true);
                    _parent.ShowMessageInRightPanel(TextManager.Get("str_247"));
                }
                else
                {
                    _parent.ShowMessageInRightPanel(TextManager.Get("str_248") + sourcePath);
                }
            }
            catch (Exception ex)
            {
                _parent.ShowMessageInRightPanel(TextManager.Get("str_249") + ex.Message);
            }
        }
        private void BtnNo_Click(object sender, EventArgs e)
        {
            _parent.ShowMessageInRightPanel(TextManager.Get("str_250"));
        }
    }

    public class ClearCacheConfirmModule : PipBoyModule
    {
        private PipBoyForm _parent;
        public ClearCacheConfirmModule(PipBoyForm parent)
        {
            _parent = parent;
            TableLayoutPanel tlp = new TableLayoutPanel();
            tlp.Dock = DockStyle.Fill;
            tlp.RowCount = 3;
            tlp.ColumnCount = 1;
            tlp.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
            tlp.RowStyles.Add(new RowStyle(SizeType.Absolute, 80f));
            tlp.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
            this.Controls.Add(tlp);

            Label lbl = new Label();
            lbl.Text = TextManager.Get("str_251");
            lbl.ForeColor = Color.FromArgb(200, 200, 150);
            lbl.Font = new Font("Courier New", 14F, FontStyle.Bold);
            lbl.Dock = DockStyle.Fill;
            lbl.TextAlign = ContentAlignment.MiddleCenter;
            tlp.Controls.Add(lbl, 0, 1);

            Panel btnPanel = new Panel();
            btnPanel.Dock = DockStyle.Fill;
            btnPanel.BackColor = this.BackColor;
            tlp.Controls.Add(btnPanel, 0, 2);

            Button btnYes = new Button();
            btnYes.Text = TextManager.Get("str_252");
            btnYes.FlatStyle = FlatStyle.Flat;
            btnYes.ForeColor = Color.FromArgb(200, 200, 150);
            btnYes.BackColor = Color.FromArgb(40, 40, 40);
            btnYes.Size = new Size(120, 40);
            btnYes.Font = new Font("Courier New", 12F, FontStyle.Bold);
            btnYes.Click += new EventHandler(BtnYes_Click);
            btnYes.Anchor = AnchorStyles.None;
            btnYes.Location = new Point((btnPanel.Width - btnYes.Width) / 2 - 70, 10);
            btnPanel.Controls.Add(btnYes);

            Button btnNo = new Button();
            btnNo.Text = TextManager.Get("str_253");
            btnNo.FlatStyle = FlatStyle.Flat;
            btnNo.ForeColor = Color.FromArgb(200, 200, 150);
            btnNo.BackColor = Color.FromArgb(40, 20, 20);
            btnNo.Size = new Size(120, 40);
            btnNo.Font = new Font("Courier New", 12F, FontStyle.Bold);
            btnNo.Click += new EventHandler(BtnNo_Click);
            btnNo.Anchor = AnchorStyles.None;
            btnNo.Location = new Point((btnPanel.Width - btnNo.Width) / 2 + 70, 10);
            btnPanel.Controls.Add(btnNo);

            btnPanel.Resize += delegate(object s, EventArgs ev)
            {
                btnYes.Location = new Point((btnPanel.Width - btnYes.Width) / 2 - 70, 10);
                btnNo.Location = new Point((btnPanel.Width - btnNo.Width) / 2 + 70, 10);
            };
        }
        private void BtnYes_Click(object sender, EventArgs e)
        {
            _parent.ClearCache();
        }
        private void BtnNo_Click(object sender, EventArgs e)
        {
            _parent.ShowMessageInRightPanel(TextManager.Get("str_254"));
        }
    }

    public class ClientSelectionModule : PipBoyModule
    {
        private PipBoyForm _parent;
        private Panel listPanel;
        private Button btnRescan;
        private Button btnDeleteReg;
        private Label lblSearching;
        private Label lblTitle;
        private Panel pnlMain;
        private Panel pnlFolderBrowser;
        private ListBox lstFolders;
        private TextBox txtSelectedPath;
        private Button btnUp;
        private Button btnCreateClient;
        private string currentBrowsePath = "";
        private bool isManualCall = false;

        public ClientSelectionModule(PipBoyForm parent, bool manual)
        {
            _parent = parent;
            isManualCall = manual;
            InitializeComponent();
            this.Load += ClientSelectionModule_Load;
        }

        private void InitializeComponent()
        {
            this.BackColor = Color.Transparent;
            this.ForeColor = Color.LightGreen;

            pnlMain = new Panel();
            pnlMain.Dock = DockStyle.Fill;
            pnlMain.BackColor = this.BackColor;
            this.Controls.Add(pnlMain);

            // Fill добавляем ПЕРВЫМ
            listPanel = new Panel();
            listPanel.Dock = DockStyle.Fill;
            listPanel.AutoScroll = true;
            listPanel.BackColor = this.BackColor;
            pnlMain.Controls.Add(listPanel);

            // Bottom добавляем ПОСЛЕ
            Panel bottomButtonsPanel = new Panel();
            bottomButtonsPanel.Dock = DockStyle.Bottom;
            bottomButtonsPanel.Height = 135;
            bottomButtonsPanel.BackColor = this.BackColor;
            bottomButtonsPanel.Name = "bottomButtonsPanel";
            pnlMain.Controls.Add(bottomButtonsPanel);

            lblSearching = new Label();
            lblSearching.Text = "";
            lblSearching.ForeColor = Color.LightGreen;
            lblSearching.Font = new Font("Courier New", 12f, FontStyle.Bold);
            lblSearching.TextAlign = ContentAlignment.MiddleCenter;
            lblSearching.Dock = DockStyle.Top;
            lblSearching.Height = 28;
            pnlMain.Controls.Add(lblSearching);

            // добавляем ПОСЛЕДНИМ
            lblTitle = new Label();
            lblTitle.Text = "МЕНЕДЖЕР КЛИЕНТОВ FONLINE";
            lblTitle.ForeColor = Color.LightGreen;
            lblTitle.Font = new Font("Courier New", 18f, FontStyle.Bold);
            lblTitle.TextAlign = ContentAlignment.MiddleCenter;
            lblTitle.Dock = DockStyle.Top;
            lblTitle.Height = 40;
            pnlMain.Controls.Add(lblTitle);

            btnDeleteReg = new Button();
            btnDeleteReg.Text = "Удалить данные о клиентах из реестра";
            btnDeleteReg.FlatStyle = FlatStyle.Flat;
            btnDeleteReg.FlatAppearance.BorderSize = 0;
            btnDeleteReg.ForeColor = Color.Lime;
            btnDeleteReg.BackColor = Color.FromArgb(20, 20, 20);
            btnDeleteReg.Font = new Font("Courier New", 12f, FontStyle.Bold);
            btnDeleteReg.Dock = DockStyle.Bottom;
            btnDeleteReg.Height = 45;
            btnDeleteReg.Click += delegate(object s, EventArgs e) {
                try {
                    using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\FOnlineModder", true)) {
                        if (key != null) {
                            foreach (string name in key.GetValueNames()) {
                                if (name.StartsWith("ClientPath_") || name == "DefaultClient") key.DeleteValue(name);
                            }
                        }
                    }
                    lblSearching.Text = "Реестр очищен";
                    listPanel.Controls.Clear();
                } catch { }
            };
            bottomButtonsPanel.Controls.Add(btnDeleteReg);

            btnRescan = new Button();
            btnRescan.Text = TextManager.Get("str_151");
            btnRescan.FlatStyle = FlatStyle.Flat;
            btnRescan.FlatAppearance.BorderSize = 0;
            btnRescan.ForeColor = Color.Lime;
            btnRescan.BackColor = Color.FromArgb(20, 20, 20);
            btnRescan.Font = new Font("Courier New", 12f, FontStyle.Bold);
            btnRescan.Dock = DockStyle.Bottom;
            btnRescan.Height = 45;
            btnRescan.Click += new EventHandler(BtnRescan_Click);
            bottomButtonsPanel.Controls.Add(btnRescan);

            Button btnCreateNewClientMain = new Button();
            btnCreateNewClientMain.Text = "Создать новый клиент AWTD";
            btnCreateNewClientMain.FlatStyle = FlatStyle.Flat;
            btnCreateNewClientMain.FlatAppearance.BorderSize = 0;
            btnCreateNewClientMain.ForeColor = Color.LightSkyBlue;
            btnCreateNewClientMain.BackColor = Color.FromArgb(20, 20, 20);
            btnCreateNewClientMain.Font = new Font("Courier New", 12f, FontStyle.Bold);
            btnCreateNewClientMain.Dock = DockStyle.Bottom;
            btnCreateNewClientMain.Height = 45;
            btnCreateNewClientMain.Click += delegate(object s, EventArgs e) {
                pnlMain.Visible = false;
                pnlFolderBrowser.Visible = true;
                pnlFolderBrowser.BringToFront();
                currentBrowsePath = "";
                LoadFolders();
            };
            bottomButtonsPanel.Controls.Add(btnCreateNewClientMain);

            InitFolderBrowser();

            btnRescan.BringToFront();
            btnDeleteReg.BringToFront();
            btnCreateNewClientMain.BringToFront();
        }

private void InitFolderBrowser() {
    pnlFolderBrowser = new Panel { Dock = DockStyle.Fill, Visible = false, BackColor = Color.FromArgb(25, 25, 25) };

    // Fill — ДОБАВЛЯЕМ ПЕРВЫМ
    lstFolders = new ListBox { Dock = DockStyle.Fill, BackColor = Color.FromArgb(30, 30, 30), ForeColor = Color.LightGreen, Font = new Font("Courier New", 12f) };
    lstFolders.DoubleClick += (s, e) => {
        if (lstFolders.SelectedItem != null) {
            string sel = lstFolders.SelectedItem.ToString();
            if (string.IsNullOrEmpty(currentBrowsePath)) currentBrowsePath = sel;
            else currentBrowsePath = Path.Combine(currentBrowsePath, sel);
            LoadFolders();
        }
    };
    pnlFolderBrowser.Controls.Add(lstFolders);

    // Bottom — вторым
    btnCreateClient = new Button { Text = "СОЗДАТЬ КЛИЕНТ", Dock = DockStyle.Bottom, FlatStyle = FlatStyle.Flat, ForeColor = Color.LightSkyBlue, BackColor = Color.FromArgb(60, 60, 70), Height = 50, Font = new Font("Courier New", 14f, FontStyle.Bold) };
    btnCreateClient.Click += BtnCreateClient_Click;
    pnlFolderBrowser.Controls.Add(btnCreateClient);

    // Top — снизу вверх по расположению, добавляем в обратном порядке
    btnUp = new Button { Text = "[ ВВЕРХ ]", Dock = DockStyle.Top, FlatStyle = FlatStyle.Flat, ForeColor = Color.LightGreen, BackColor = Color.FromArgb(60, 60, 70), Height = 30 };
    btnUp.Click += (s, e) => {
        try {
            if (string.IsNullOrEmpty(currentBrowsePath)) return;
            DirectoryInfo di = new DirectoryInfo(currentBrowsePath);
            if (di.Parent != null) { currentBrowsePath = di.Parent.FullName; LoadFolders(); }
            else { currentBrowsePath = ""; LoadFolders(); }
        } catch { }
    };
    pnlFolderBrowser.Controls.Add(btnUp);

    txtSelectedPath = new TextBox { Dock = DockStyle.Top, BackColor = Color.FromArgb(40, 40, 40), ForeColor = Color.Lime, Font = new Font("Courier New", 12f), ReadOnly = true };
    pnlFolderBrowser.Controls.Add(txtSelectedPath);

    Label lblTitle = new Label { Text = "Выберите папку для установки", ForeColor = Color.LightSkyBlue, Dock = DockStyle.Top, Height = 30, TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Courier New", 14f, FontStyle.Bold) };
    pnlFolderBrowser.Controls.Add(lblTitle);

    this.Controls.Add(pnlFolderBrowser);
}

private void LoadFolders() {
    lstFolders.Items.Clear();
    try {
        if (string.IsNullOrEmpty(currentBrowsePath)) {
            txtSelectedPath.Text = "Выберите диск (клиент будет установлен в папку FOnline AWTD)";
            foreach (DriveInfo d in DriveInfo.GetDrives()) {
                lstFolders.Items.Add(d.Name);
            }
        } else {
            txtSelectedPath.Text = "Установка в: " + Path.Combine(currentBrowsePath, "FOnline AWTD");
            foreach (string d in Directory.GetDirectories(currentBrowsePath)) {
                lstFolders.Items.Add(Path.GetFileName(d));
            }
        }
    } catch (Exception ex) {
        MessageBox.Show("LoadFolders error: " + ex.Message);
    }
}

        private void BtnCreateClient_Click(object s, EventArgs e) {
            string baseDir = currentBrowsePath;
            if (string.IsNullOrEmpty(baseDir) || !Directory.Exists(baseDir)) return;
            string targetDir = Path.Combine(baseDir, "FOnline AWTD");
            try {
                if (!Directory.Exists(targetDir)) Directory.CreateDirectory(targetDir);
                string cfgPath = Path.Combine(targetDir, "FOnline.cfg");
                if (!File.Exists(cfgPath)) {
                    File.WriteAllText(cfgPath, @"[Game Options]
Language=russ
WinNotify=True
SoundNotify=True
InvertMessBox=False
Logging=True
LoggingTime=False
FixedFPS=0
ScrollDelay=8
ScrollStep=10
TextDelay=3000
LangChange=0
AlwaysRun=True
RemoteHost=fonline.anotherwaytodie.ru
RemotePort=4002
ProxyType=0
ProxyHost=
ProxyPort=8080
ProxyUser=
ProxyPass=
ScreenWidth=1366
ScreenHeight=768
Light=90
FlushValue=100
BaseTexture=256
FullScreen=True
AlwaysOnTop=False
Animation3dSmoothTime=250
Animation3dFPS=100
MusicVolume=13
SoundVolume=71
DefaultCombatMode=0
IndicatorType=2
CombatMessagesType=0
DamageHitDelay=1500
Multisampling=4
FontTextureAntialiasing=1
OpenGLDebug=1
DoubleClickTime=1
VSync=False
RemoteHost_0=79.111.0.210
RemoteHost_1=95.165.175.84
RemoteHost_2=95.165.76.82
RemoteHost_3=45.151.144.72
RemoteHost_4=79.111.0.210
RemoteHost_5=95.165.175.84
RemoteHost_6=95.165.76.82
RemoteHost_7=45.151.144.72");
                }

                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(@"Software\FOnlineModder")) {
                    key.SetValue("ClientPath_" + Guid.NewGuid().ToString("N"), targetDir);
                    key.SetValue("DefaultClient", targetDir);
                }
                ClassicPipBoy.PipBoyForm.GlobalClientPath = targetDir;

                pnlFolderBrowser.Visible = false;
                pnlMain.Visible = true;
                lblSearching.Text = "Клиент создан. Запуск обновления...";

                System.Threading.Tasks.Task.Factory.StartNew(() => {
                    System.Threading.Thread.Sleep(500);
                    this.Invoke(new Action(() => {
                        _parent.LoadModule(new FOUpdater.UpdaterModule());
                        System.Threading.Tasks.Task.Factory.StartNew(() => {
                            System.Threading.Thread.Sleep(500);
                            _parent.Invoke(new Action(() => {
                                Action<Control> searchControls = null;
                                searchControls = new Action<Control>(delegate(Control ctrl) {
                                    FOUpdater.UpdaterModule um = ctrl as FOUpdater.UpdaterModule;
                                    if (um != null) {
                                        foreach (Control uc in um.Controls) {
                                            Button b = uc as Button;
                                            if (b != null && b.Text == "Обновить") {
                                                b.PerformClick();
                                                return;
                                            }
                                        }
                                    }
                                    foreach (Control child in ctrl.Controls) {
                                        searchControls(child);
                                    }
                                });
                                searchControls(_parent);
                            }));
                        });
                    }));
                });
            } catch (Exception ex) {
                MessageBox.Show("Ошибка: " + ex.Message);
            }
        }

        private void ClientSelectionModule_Load(object sender, EventArgs e)
        {
            if (isManualCall)
            {
                ShowClientsFromRegistry();
                return;
            }

            List<ClientInfo> clients = LoadClientsFromRegistry();
            if (clients.Count == 0)
            {
                PerformSearchAndShow();
            }
            else
            {
                ShowClientList(clients);
            }
        }

        private void ShowClientsFromRegistry()
        {
            List<ClientInfo> clients = LoadClientsFromRegistry();
            if (clients.Count == 0)
            {
                lblSearching.Text = TextManager.Get("str_259");
                listPanel.Controls.Clear();
                Label lbl = new Label();
                lbl.Text = TextManager.Get("str_259");
                lbl.ForeColor = Color.LightGreen;
                lbl.Font = new Font("Courier New", 12f);
                lbl.Dock = DockStyle.Fill;
                lbl.TextAlign = ContentAlignment.MiddleCenter;
                listPanel.Controls.Add(lbl);
            }
            else
            {
                ShowClientList(clients);
            }
        }

        private List<ClientInfo> LoadClientsFromRegistry()
        {
            List<ClientInfo> clients = new List<ClientInfo>();
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\FOnlineModder"))
                {
                    if (key != null)
                    {
                        int i = 0;
                        while (true)
                        {
                            string path = key.GetValue("ClientPath_" + i) as string;
                            if (string.IsNullOrEmpty(path)) break;
                            if (File.Exists(Path.Combine(path, "FOnline.exe")))
                            {
                                string logPath = Path.Combine(path, "FOnline.log");
                                string cfgPath = Path.Combine(path, "FOnline.cfg");
                                DateTime time = DateTime.MinValue;
                                if (File.Exists(logPath)) time = File.GetLastWriteTime(logPath);
                                else if (File.Exists(cfgPath)) time = File.GetLastWriteTime(cfgPath);
                                ClientInfo ci = new ClientInfo();
                                ci.Path = path; ci.Time = time;
                                clients.Add(ci);
                            }
                            i++;
                        }
                    }
                }
            }
            catch { }
            return clients;
        }

        private void ShowClientList(List<ClientInfo> clients)
        {
            clients.Sort(delegate(ClientInfo c1, ClientInfo c2) { return c2.Time.CompareTo(c1.Time); });

            listPanel.Controls.Clear();
            listPanel.SuspendLayout();

            int y = 60;
            foreach (ClientInfo ci in clients)
            {
                Button btn = new Button();
                bool recommended = (ci == clients[0]);
                btn.Text = (recommended ? TextManager.Get("str_263") : "") + ci.Path;
                btn.FlatStyle = FlatStyle.Flat;
                btn.ForeColor = recommended ? Color.Chartreuse : Color.Lime;
                btn.BackColor = Color.FromArgb(40, 40, 40);
                btn.Font = new Font("Courier New", 10F, FontStyle.Bold);
                btn.Size = new Size(400, 40);
                btn.Location = new Point((listPanel.Width - btn.Width) / 2, y);
                btn.Anchor = AnchorStyles.Top;
                btn.Tag = ci.Path;
                btn.Click += new EventHandler(ClientButton_Click);
                listPanel.Controls.Add(btn);
                y += 50;
            }

            listPanel.AutoScrollMinSize = new Size(0, y + 20);
            listPanel.ResumeLayout();

            lblSearching.Visible = true;
            listPanel.Visible = true;
            btnRescan.Visible = true;
            lblSearching.Text = "";
        }

        private void ClientButton_Click(object sender, EventArgs e)
        {
            Button btn = (Button)sender;
            string path = (string)btn.Tag;
            SelectClient(path);
        }

        private void SelectClient(string path)
        {
            _parent.ClientPath = path;
            PipBoyForm.GlobalClientPath = path;
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(@"Software\FOnlineModder"))
                {
                    if (key != null)
                    {
                        key.SetValue("DefaultClient", path);
                        List<string> old = new List<string>();
                        old.Add(path);
                        int j = 0;
                        while (true)
                        {
                            string p = key.GetValue("ClientPath_" + j) as string;
                            if (string.IsNullOrEmpty(p)) break;
                            if (p != path) old.Add(p);
                            j++;
                        }
                        for (int k = 0; k < old.Count; k++)
                        {
                            key.SetValue("ClientPath_" + k, old[k]);
                        }
                    }
                }
            }
            catch { }

            _parent.UpdateButtonsState(true);
            _parent.ShowMessageInRightPanel(TextManager.Get("str_264") + path);
            _parent.LoadModule(null);
        }

        private void PerformSearchAndShow()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\FOnlineModder", true))
                {
                    if (key != null)
                    {
                        string[] names = key.GetValueNames();
                        foreach (string name in names)
                        {
                            if (name.StartsWith("ClientPath_"))
                            {
                                key.DeleteValue(name);
                            }
                        }
                        if (key.GetValue("DefaultClient") != null)
                        {
                            key.DeleteValue("DefaultClient");
                        }
                    }
                }
            }
            catch { }

            lblSearching.Visible = true;
            lblSearching.BringToFront();
            listPanel.Visible = false;
            btnRescan.Visible = false;
            lblSearching.Text = TextManager.Get("str_256");
            Control[] found = pnlMain.Controls.Find("bottomButtonsPanel", false);
            if (found.Length > 0) found[0].Visible = false;

            List<ClientInfo> foundClients = new List<ClientInfo>();
            try
            {
                DriveInfo[] allDrives = DriveInfo.GetDrives();
                List<DriveInfo> fixedDrives = new List<DriveInfo>();
                foreach (DriveInfo d in allDrives) if (d.DriveType == DriveType.Fixed) fixedDrives.Add(d);
                fixedDrives.Sort(delegate(DriveInfo d1, DriveInfo d2) {
                    char c1 = d1.Name[0]; char c2 = d2.Name[0];
                    int v1 = (c1 >= 'D' && c1 <= 'Z') ? (int)c1 : (c1 == 'C' ? 1000 : 1001);
                    int v2 = (c2 >= 'D' && c2 <= 'Z') ? (int)c2 : (c2 == 'C' ? 1000 : 1001);
                    return v1.CompareTo(v2);
                });

                foreach (DriveInfo d in fixedDrives)
                {
                    lblSearching.Text = TextManager.Get("str_262") + d.Name + "...";
                    Application.DoEvents();
                    string root = d.Name.TrimEnd('\\');

                    ProcessStartInfo pinfo = new ProcessStartInfo();
                    pinfo.FileName = "cmd.exe";
                    pinfo.Arguments = "/c dir \"" + root + "\\FOnline.exe\" /s /b 2>nul";
                    pinfo.UseShellExecute = false;
                    pinfo.CreateNoWindow = true;
                    pinfo.RedirectStandardOutput = true;
                    pinfo.WindowStyle = ProcessWindowStyle.Hidden;

                    Process p = Process.Start(pinfo);
                    string resString = p.StandardOutput.ReadToEnd();
                    p.WaitForExit();

                    if (!string.IsNullOrEmpty(resString))
                    {
                        string[] lines = resString.Split(new string[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
                        foreach (string line in lines)
                        {
                            if (string.IsNullOrEmpty(line)) continue;
                            string folder = Path.GetDirectoryName(line);
                            if (File.Exists(Path.Combine(folder, "FOnlineD3D.exe")))
                            {
                                string logPath = Path.Combine(folder, "FOnline.log");
                                string cfgPath = Path.Combine(folder, "FOnline.cfg");
                                DateTime time = DateTime.MinValue;
                                if (File.Exists(logPath)) time = File.GetLastWriteTime(logPath);
                                else if (File.Exists(cfgPath)) time = File.GetLastWriteTime(cfgPath);

                                ClientInfo ci = new ClientInfo();
                                ci.Path = folder; ci.Time = time;
                                foundClients.Add(ci);
                            }
                        }
                    }
                }
            }
            catch { }

            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(@"Software\FOnlineModder"))
                {
                    if (key != null)
                    {
                        for (int i = 0; i < foundClients.Count; i++)
                        {
                            key.SetValue("ClientPath_" + i, foundClients[i].Path);
                        }
                        if (foundClients.Count > 0)
                        {
                            key.SetValue("DefaultClient", foundClients[0].Path);
                        }
                    }
                }
            }
            catch { }

            if (foundClients.Count > 0)
            {
                ShowClientList(foundClients);
                lblSearching.Text = TextManager.Get("str_258");
                Control[] found2 = pnlMain.Controls.Find("bottomButtonsPanel", false);
                if (found2.Length > 0) found2[0].Visible = true;
            }
            else
            {
                lblSearching.Visible = false;
                listPanel.Visible = true;
                btnRescan.Visible = true;
                lblSearching.Text = TextManager.Get("str_259");
                listPanel.Controls.Clear();
                Label lbl = new Label();
                lbl.Text = TextManager.Get("str_259");
                lbl.ForeColor = Color.LightGreen;
                lbl.Font = new Font("Courier New", 12f);
                lbl.Dock = DockStyle.Fill;
                lbl.TextAlign = ContentAlignment.MiddleCenter;
                listPanel.Controls.Add(lbl);
                Control[] found2 = pnlMain.Controls.Find("bottomButtonsPanel", false);
                if (found2.Length > 0) found2[0].Visible = true;
            }
        }

        private void BtnRescan_Click(object sender, EventArgs e)
        {
            PerformSearchAndShow();
        }
    }

    public class PipBoyForm : Form
    {
        [DllImport("user32.dll")]
        public static extern int SendMessage(IntPtr hWnd, int Msg, int wParam, int lParam);
        [DllImport("user32.dll")]
        public static extern bool ReleaseCapture();

        public const int WM_NCLBUTTONDOWN = 0xA1;
        public const int HT_CAPTION = 0x2;

        private Panel _leftPanel;
        private Panel _rightPanel;
        private Label _dayLabel;
        private Label _monthLabel;
        private Label _yearLabel;
        private Label _timeLabel;
        private System.Windows.Forms.Timer _timer;
        private Label _onlineLabel;
        private System.Windows.Forms.Timer _onlineTimer;
        private Label _uptimeLabel;
        private PipBoyModule _currentModule;
        public string ClientPath = "";
        public static string GlobalClientPath = "";
        private List<Button> menuButtons = new List<Button>();

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.Style |= 0x20000;
                return cp;
            }
        }
        public PipBoyForm()
        {
            InitializeComponent();
            SetupTimeTimer();
            SetupOnlineTimer();
            this.Text = "FOLauncher";
            try { this.Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            bool hasClient = LoadDefaultClient();
            if (hasClient)
            {
                UpdateButtonsState(true);
                ShowMessageInRightPanel("Клиент выбран: " + ClientPath);
            }
            else
            {
                UpdateButtonsState(false);
                this.Load += delegate { LoadModule(new ClientSelectionModule(this, false)); };
            }
        }


        private int _onlineCheckInProgress = 0;

        private void SetupOnlineTimer()
        {
            try
            {
                System.Net.ServicePointManager.SecurityProtocol = (System.Net.SecurityProtocolType)3072 | (System.Net.SecurityProtocolType)768 | System.Net.SecurityProtocolType.Tls;
            }
            catch { }
            _onlineTimer = new System.Windows.Forms.Timer();
            _onlineTimer.Interval = 5000;
            _onlineTimer.Tick += new EventHandler(OnlineTimer_Tick);
            _onlineTimer.Start();
            if (System.Threading.Interlocked.CompareExchange(ref _onlineCheckInProgress, 1, 0) == 0)
            {
                ThreadPool.QueueUserWorkItem(new WaitCallback(FetchOnlineStatus));
            }
        }

        private void OnlineTimer_Tick(object sender, EventArgs e)
        {
            if (System.Threading.Interlocked.CompareExchange(ref _onlineCheckInProgress, 1, 0) == 0)
            {
                ThreadPool.QueueUserWorkItem(new WaitCallback(FetchOnlineStatus));
            }
        }

        private void FetchOnlineStatus(object state)
        {
            try
            {
                FOnlineServerMonitor monitor = new FOnlineServerMonitor("fonline.anotherwaytodie.ru", 4002, 3000);
                ServerStatusData data = monitor.CheckStatus();

                string resultText = TextManager.Get("str_283");
                string uptimeText = "Аптайм: ";

                if (data.IsOffline)
                {
                    resultText += " OFF";
                    uptimeText += "OFF";
                }
                else
                {
                    resultText += " " + data.PlayersOnline.ToString();
                    uptimeText += data.UptimeFormatted;
                }

                if (_onlineLabel != null)
                {
                    try {
                        _onlineLabel.BeginInvoke(new EventHandler(delegate(object sender, EventArgs e)
                        {
                            if (_onlineLabel != null) _onlineLabel.Text = resultText;
                            if (_uptimeLabel != null) _uptimeLabel.Text = uptimeText;
                        }));
                    } catch { }
                }
            }
            finally
            {
                System.Threading.Interlocked.Exchange(ref _onlineCheckInProgress, 0);
            }
        }


        private bool LoadDefaultClient()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\FOnlineModder"))
                {
                    if (key != null)
                    {
                        string defaultPath = key.GetValue("DefaultClient") as string;
                        if (!string.IsNullOrEmpty(defaultPath) && File.Exists(Path.Combine(defaultPath, "FOnline.exe")))
                        {
                            ClientPath = defaultPath;
                            GlobalClientPath = defaultPath;
                            return true;
                        }
                    }
                }
            }
            catch { }
            return false;
        }

        public void UpdateButtonsState(bool enabled)
        {
            foreach (Button btn in menuButtons)
            {
                if (btn.Text == TextManager.Get("str_270") || btn.Text == "Выбрать клиент")
                    continue;
                btn.Enabled = enabled;
            }
        }

        private void InitializeComponent()
        {
            this.FormBorderStyle = FormBorderStyle.None;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.Size = new Size(1264, 768);
            this.BackColor = Color.Black;
            this.BackgroundImageLayout = ImageLayout.Stretch;
            try {
                System.IO.Stream stream = null;
                System.Reflection.Assembly asm = System.Reflection.Assembly.GetExecutingAssembly();
                foreach (string resName in asm.GetManifestResourceNames()) {
                    if (resName.EndsWith("bg.jpg", StringComparison.OrdinalIgnoreCase)) {
                        stream = asm.GetManifestResourceStream(resName);
                        break;
                    }
                }
                if (stream != null) this.BackgroundImage = Image.FromStream(stream);
                else if (System.IO.File.Exists("bg.jpg")) this.BackgroundImage = Image.FromFile("bg.jpg");
            } catch {}
            this.MouseDown += new MouseEventHandler(Form_MouseDown);

            _leftPanel = new Panel();
            _leftPanel.Dock = DockStyle.Left;
            _leftPanel.Width = 400;
            _leftPanel.BackColor = Color.Transparent;
            _leftPanel.MouseDown += new MouseEventHandler(Form_MouseDown);

            _rightPanel = new Panel();
            _rightPanel.Bounds = new Rectangle(423, 50, 806, 656);
            _rightPanel.BackColor = Color.Transparent;
            _rightPanel.Padding = new Padding(10);

            this.Controls.Add(_rightPanel);
            this.Controls.Add(_leftPanel);

            _dayLabel = new Label();
            _dayLabel.ForeColor = Color.LimeGreen;
            _dayLabel.Font = new Font("Courier New", 12F, FontStyle.Bold);
            _dayLabel.TextAlign = ContentAlignment.MiddleCenter;
            _dayLabel.AutoSize = false;
            _dayLabel.Bounds = new Rectangle(86, 34, 50, 35);
            _dayLabel.BackColor = Color.Transparent;
            _dayLabel.MouseDown += new MouseEventHandler(Form_MouseDown);
            _leftPanel.Controls.Add(_dayLabel);

            _monthLabel = new Label();
            _monthLabel.ForeColor = Color.LimeGreen;
            _monthLabel.Font = new Font("Courier New", 12F, FontStyle.Bold);
            _monthLabel.TextAlign = ContentAlignment.MiddleCenter;
            _monthLabel.AutoSize = false;
            _monthLabel.Bounds = new Rectangle(152, 34, 54, 35);
            _monthLabel.BackColor = Color.Transparent;
            _monthLabel.MouseDown += new MouseEventHandler(Form_MouseDown);
            _leftPanel.Controls.Add(_monthLabel);

            _yearLabel = new Label();
            _yearLabel.ForeColor = Color.LimeGreen;
            _yearLabel.Font = new Font("Courier New", 12F, FontStyle.Bold);
            _yearLabel.TextAlign = ContentAlignment.MiddleCenter;
            _yearLabel.AutoSize = false;
            _yearLabel.Bounds = new Rectangle(221, 34, 55, 35);
            _yearLabel.BackColor = Color.Transparent;
            _yearLabel.MouseDown += new MouseEventHandler(Form_MouseDown);
            _leftPanel.Controls.Add(_yearLabel);

            _timeLabel = new Label();
            _timeLabel.ForeColor = Color.LimeGreen;
            _timeLabel.Font = new Font("Courier New", 12F, FontStyle.Bold);
            _timeLabel.TextAlign = ContentAlignment.MiddleCenter;
            _timeLabel.AutoSize = false;
            _timeLabel.Bounds = new Rectangle(293, 34, 58, 35);
            _timeLabel.BackColor = Color.Transparent;
            _timeLabel.MouseDown += new MouseEventHandler(Form_MouseDown);
            _leftPanel.Controls.Add(_timeLabel);

            Label logoLabel = new Label();
            logoLabel.Text = " ";
            logoLabel.ForeColor = Color.DarkRed;
            logoLabel.Font = new Font("Impact", 18F, FontStyle.Italic);
            logoLabel.TextAlign = ContentAlignment.MiddleCenter;
            logoLabel.AutoSize = false;
            logoLabel.Bounds = new Rectangle(125, 109, 200, 60);
            logoLabel.BackColor = Color.Transparent;
            logoLabel.MouseDown += new MouseEventHandler(Form_MouseDown);
            _leftPanel.Controls.Add(logoLabel);

            string[] btnNames = new string[] {
                TextManager.Get("str_265"), TextManager.Get("str_266"), TextManager.Get("str_267"), TextManager.Get("str_268"), TextManager.Get("str_269"),
                "Выбрать клиент", "Калькулятор билдов", "ЗАПУСК FOnline", "Запуск D3D FOnline", TextManager.Get("str_270")
            };

            for (int i = 0; i < 10; i++)
            {
                Button b = new Button();
                b.Text = btnNames[i];

                int yPos = 314;
                if (i == 0) yPos = 314;
                if (i == 1) yPos = 347;
                if (i == 2) yPos = 382;
                if (i == 3) yPos = 414;
                if (i == 4) yPos = 446;
                if (i == 5) yPos = 478;
                if (i == 6) yPos = 511;
                if (i == 7) yPos = 544;
                if (i == 8) yPos = 576;
                if (i == 9) yPos = 608;

                b.Bounds = new Rectangle(110, yPos, 202, 32);
                b.Padding = new Padding(12, 0, 0, 0);
                b.TextAlign = ContentAlignment.MiddleCenter;
                b.Cursor = Cursors.Hand;
                if (i == 5) {
                    b.Enabled = true;
                    b.Click += new EventHandler(SelectClientButton_Click);
                } else {
                    b.Click += new EventHandler(MenuButton_Click);
                }
                menuButtons.Add(b);
                _leftPanel.Controls.Add(b);
            }

            _onlineLabel = new Label();
            _onlineLabel.Text = TextManager.Get("str_283");
            _onlineLabel.ForeColor = Color.DarkRed;
            _onlineLabel.Font = new Font("Calibri", 15F, FontStyle.Regular);
            _onlineLabel.TextAlign = ContentAlignment.MiddleCenter;
            _onlineLabel.AutoSize = false;
            _onlineLabel.Bounds = new Rectangle(110, 650, 200, 30);
            _onlineLabel.BackColor = Color.Transparent;
            _onlineLabel.MouseDown += new MouseEventHandler(Form_MouseDown);
            _leftPanel.Controls.Add(_onlineLabel);

            _uptimeLabel = new Label();
            _uptimeLabel.ForeColor = Color.DarkRed;
            _uptimeLabel.Font = new Font("Calibri", 10F, FontStyle.Regular);
            _uptimeLabel.TextAlign = ContentAlignment.MiddleCenter;
            _uptimeLabel.AutoSize = false;
            _uptimeLabel.Bounds = new Rectangle(110, 679, 200, 30);
            _uptimeLabel.BackColor = Color.Transparent;
            _uptimeLabel.MouseDown += new MouseEventHandler(Form_MouseDown);
            _leftPanel.Controls.Add(_uptimeLabel);

            Label creatorLabel2 = new Label();
            creatorLabel2.Text = TextManager.Get("str_271");
            creatorLabel2.ForeColor = Color.DarkRed;
            creatorLabel2.Font = new Font("Calibri", 11F, FontStyle.Regular);
            creatorLabel2.TextAlign = ContentAlignment.MiddleCenter;
            creatorLabel2.AutoSize = false;
            creatorLabel2.Bounds = new Rectangle(114, 709, 200, 30);
            creatorLabel2.BackColor = Color.Transparent;
            creatorLabel2.MouseDown += new MouseEventHandler(Form_MouseDown);
            _leftPanel.Controls.Add(creatorLabel2);

            ClassicPipBoy.RetroHelper.ApplyRetroTheme(this);
        }
        private void SelectClientButton_Click(object sender, EventArgs e)
        {
            LoadModule(new ClientSelectionModule(this, true));
        }

        private void SetupTimeTimer()
        {
            _timer = new System.Windows.Forms.Timer();
            _timer.Interval = 1000;
            _timer.Tick += new EventHandler(Timer_Tick);
            _timer.Start();
            UpdateTime();
        }

        private void Timer_Tick(object sender, EventArgs e)
        {
            UpdateTime();
        }

        private void UpdateTime()
        {
            DateTime now = DateTime.Now;
            string day = now.Day.ToString("D2");
            string month = now.ToString("MMM").ToUpper();
            string year = now.Year.ToString();
            string hm = now.ToString("HHmm");
            _dayLabel.Text = day;
            _monthLabel.Text = month;
            _yearLabel.Text = year;
            _timeLabel.Text = hm;
        }

        private void Form_MouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                ReleaseCapture();
                SendMessage(this.Handle, WM_NCLBUTTONDOWN, HT_CAPTION, 0);
            }
        }

        private void MenuButton_Click(object sender, EventArgs e)
        {
            Button btn = sender as Button;
            if (btn != null)
            {
                string text = btn.Text;

                if (text == TextManager.Get("str_270") || text == TextManager.Get("str_272"))
                {
                    Application.Exit();
                }
                else if (text == TextManager.Get("str_265") || text == TextManager.Get("str_273"))
                {
                    LoadModule(new FOnlineInfo.FOnlineInfoModule());
                }
                else if (text == TextManager.Get("str_266") || text == TextManager.Get("str_274"))
                {
                    LoadModule(new FOnlineModder.FOnlineModderModule());
                }
                else if (text == TextManager.Get("str_267") || text == TextManager.Get("str_275"))
                {
                    LoadModule(new FOnlineModder.ConfiguratorModule());
                }
                else if (text == TextManager.Get("str_268") || text == TextManager.Get("str_276"))
                {
                    LoadModule(new FOUpdater.UpdaterModule());
                }
                else if (text == "Калькулятор билдов")
                {
                    LaunchBuildCalculator();
                }
                else if (text == "Запуск D3D FOnline")
                {
                    RunExternalApp("FOnlineD3D.exe");
                }
                else if (text == "ЗАПУСК FOnline")
                {
                    CheckAndRunFOnline2();
                }
                else if (text == TextManager.Get("str_269") || text == TextManager.Get("str_277"))
                {
                    PromptClearCache();
                }
            }
        }

        private void RunExternalApp(string fileName)
        {
            try
            {
                string path = string.IsNullOrEmpty(ClientPath) ? fileName : Path.Combine(ClientPath, fileName);
                if (File.Exists(path))
                {
                    ProcessStartInfo pinfo = new ProcessStartInfo();
                    pinfo.FileName = path;
                    pinfo.WorkingDirectory = string.IsNullOrEmpty(ClientPath) ? AppDomain.CurrentDomain.BaseDirectory : ClientPath;
                    Process.Start(pinfo);
                }
                else
                {
                    ShowMessageInRightPanel(TextManager.Get("str_278") + fileName + TextManager.Get("str_279") + path);
                }
            }
            catch (Exception ex)
            {
                ShowMessageInRightPanel(TextManager.Get("str_280") + ex.Message);
            }
        }

        private void LaunchBuildCalculator()
        {
            try
            {
                string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                string tempDir = Path.Combine(Path.GetTempPath(), "FOLauncher_FOCalcNext");
                string tempExe = Path.Combine(tempDir, "FOCalcNext.exe");

                // 1. Prefer loose file / Enigma Virtual Box virtual file next to FOLauncher.exe
                // (allows updating FOCalcNext.exe without recompiling the launcher)
                string localExe = Path.Combine(baseDir, "FOCalcNext.exe");
                if (File.Exists(localExe))
                {
                    try
                    {
                        byte[] data = File.ReadAllBytes(localExe);
                        EnsureTempCalculatorFile(tempDir, tempExe, data);
                        StartCalculatorProcess(tempExe, baseDir);
                        return;
                    }
                    catch
                    {
                        StartCalculatorProcess(localExe, baseDir);
                        return;
                    }
                }

                // 2. Fallback: embedded manifest resource (/resource:FOCalcNext.exe,FOCalcNext.exe)
                Assembly asm = Assembly.GetExecutingAssembly();
                string resName = null;
                foreach (string name in asm.GetManifestResourceNames())
                {
                    if (name.EndsWith("FOCalcNext.exe", StringComparison.OrdinalIgnoreCase))
                    {
                        resName = name;
                        break;
                    }
                }

                if (resName != null)
                {
                    using (Stream resStream = asm.GetManifestResourceStream(resName))
                    {
                        if (resStream != null)
                        {
                            byte[] data;
                            using (MemoryStream ms = new MemoryStream())
                            {
                                resStream.CopyTo(ms);
                                data = ms.ToArray();
                            }

                            EnsureTempCalculatorFile(tempDir, tempExe, data);
                            StartCalculatorProcess(tempExe, baseDir);
                            return;
                        }
                    }
                }

                ShowMessageInRightPanel("Файл FOCalcNext.exe не найден.");
            }
            catch (Exception ex)
            {
                ShowMessageInRightPanel(TextManager.Get("str_280") + ex.Message);
            }
        }

        private static void EnsureTempCalculatorFile(string tempDir, string tempExe, byte[] data)
        {
            bool needsWrite = true;
            if (File.Exists(tempExe))
            {
                FileInfo info = new FileInfo(tempExe);
                if (info.Length == data.Length)
                {
                    byte[] existing = File.ReadAllBytes(tempExe);
                    needsWrite = false;
                    for (int i = 0; i < data.Length; i++)
                    {
                        if (existing[i] != data[i])
                        {
                            needsWrite = true;
                            break;
                        }
                    }
                }
            }

            if (needsWrite)
            {
                if (!Directory.Exists(tempDir))
                    Directory.CreateDirectory(tempDir);
                try
                {
                    File.WriteAllBytes(tempExe, data);
                }
                catch (IOException)
                {
                    if (!File.Exists(tempExe))
                        throw;
                }
            }
        }

        private static void StartCalculatorProcess(string exePath, string workingDir)
        {
            ProcessStartInfo pinfo = new ProcessStartInfo();
            pinfo.FileName = exePath;
            pinfo.WorkingDirectory = workingDir;
            pinfo.UseShellExecute = false;
            Process.Start(pinfo);
        }

        private void CheckAndRunFOnline2()
        {
            string path = string.IsNullOrEmpty(ClientPath) ? "FOnline 2.exe" : Path.Combine(ClientPath, "FOnline 2.exe");
            if (File.Exists(path))
            {
                RunExternalApp("FOnline 2.exe");
            }
            else
            {
                FOnline2FixModule fixModule = new FOnline2FixModule(this);
                LoadModule(fixModule);
            }
        }

        private void PromptClearCache()
        {
            ClearCacheConfirmModule m = new ClearCacheConfirmModule(this);
            LoadModule(m);
        }

        public void ClearCache()
        {
            try
            {
                int deletedCount = 0;
                string cacheDir;
                if (string.IsNullOrEmpty(ClientPath))
                    cacheDir = Path.Combine("data", "cache");
                else
                    cacheDir = Path.Combine(Path.Combine(ClientPath, "data"), "cache");

                if (Directory.Exists(cacheDir))
                {
                    string[] files = Directory.GetFiles(cacheDir);
                    foreach (string f in files)
                    {
                        if (Path.GetFileName(f).ToLower() != "default.cache")
                        {
                            File.Delete(f);
                            deletedCount++;
                        }
                    }
                    string[] dirs = Directory.GetDirectories(cacheDir);
                    foreach (string d in dirs)
                    {
                        Directory.Delete(d, true);
                        deletedCount++;
                    }
                }

                if (File.Exists("FOnline.log"))
                {
                    File.Delete("FOnline.log");
                    deletedCount++;
                }

                string[] rootFiles = Directory.GetFiles(AppDomain.CurrentDomain.BaseDirectory);
                foreach (string rf in rootFiles)
                {
                    if (Path.GetFileName(rf).ToLower().Contains("crash"))
                    {
                        File.Delete(rf);
                        deletedCount++;
                    }
                }

                ShowMessageInRightPanel(TextManager.Get("str_281") + deletedCount.ToString());
            }
            catch (Exception ex)
            {
                ShowMessageInRightPanel(TextManager.Get("str_282") + ex.Message);
            }
        }

        public void ShowMessageInRightPanel(string msg)
        {
            PipBoyModule m = new PipBoyModule();
            Label lbl = new Label();
            lbl.Text = msg;
            lbl.ForeColor = Color.Lime;
            lbl.Font = new Font("Courier New", 12F, FontStyle.Bold);
            lbl.Dock = DockStyle.Fill;
            lbl.TextAlign = ContentAlignment.MiddleCenter;
            m.Controls.Add(lbl);
            LoadModule(m);
        }

        public void LoadModule(PipBoyModule module)
        {
            if (_currentModule != null)
            {
                PipBoyModule old = _currentModule;
                _currentModule = null;
                try { _rightPanel.Controls.Remove(old); } catch { }
                try { old.Dispose(); } catch { }
            }

            _currentModule = module;
            if (module != null)
            {
                _currentModule.Dock = DockStyle.Fill;
                _rightPanel.Controls.Add(_currentModule);
                ClassicPipBoy.RetroHelper.ApplyRetroTheme(_currentModule);
            }
        }
        [STAThread]
        public static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try { TextManager.Load("strings.xml"); } catch { }
            Application.Run(new PipBoyForm());
        }
    }

    public class TabSelectorButton : System.Windows.Forms.Button
    {
        protected override bool ShowFocusCues
        {
            get { return false; }
        }
    }

    public static class RetroHelper
    {
        [System.Runtime.InteropServices.DllImport("uxtheme.dll", ExactSpelling = true, CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        public static extern int SetWindowTheme(IntPtr hwnd, string pszSubAppName, string pszSubIdList);

        private static void InvalidateBtn(object sender, EventArgs e) {
            Control c = sender as Control;
            if (c != null) c.Invalidate();
        }
        private static void InvalidateBtnMouse(object sender, MouseEventArgs e) {
            Control c = sender as Control;
            if (c != null) c.Invalidate();
        }

        public static void ApplyRetroTheme(System.Windows.Forms.Control root)
        {
            MakeTransparentRecursively(root);
        }

        private static void MakeTransparentRecursively(System.Windows.Forms.Control c)
        {
            try { SetWindowTheme(c.Handle, "DarkMode_Explorer", null); } catch { }
            if (c is System.Windows.Forms.Panel || c is System.Windows.Forms.UserControl || c is System.Windows.Forms.GroupBox || c is System.Windows.Forms.TabPage || c is System.Windows.Forms.TabControl)
            {
                if (!(c is FOnlineInfo.DarkTabControl)) {
                    c.BackColor = System.Drawing.Color.Transparent;
                }
            }

            if (c is System.Windows.Forms.Label)
            {
                if (c.Tag == null || c.Tag.ToString() != "IgnoreTheme") {
                    System.Windows.Forms.Label lbl = (System.Windows.Forms.Label)c;
                    lbl.BackColor = System.Drawing.Color.Transparent;
                    lbl.ForeColor = System.Drawing.Color.LimeGreen;
                    lbl.Font = new System.Drawing.Font("Courier New", lbl.Font.Size, System.Drawing.FontStyle.Bold);
                }
            }

            if (c is System.Windows.Forms.Button)
            {
                if (c.Tag == null || c.Tag.ToString() != "IgnoreTheme") {
                    System.Windows.Forms.Button btn = (System.Windows.Forms.Button)c;
                    btn.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
                    btn.FlatAppearance.BorderSize = 0;
                    btn.FlatAppearance.MouseDownBackColor = System.Drawing.Color.Transparent;
                    btn.FlatAppearance.MouseOverBackColor = System.Drawing.Color.Transparent;
                    btn.BackColor = System.Drawing.Color.Transparent;

                    btn.ForeColor = System.Drawing.Color.LimeGreen;
                    btn.Font = new System.Drawing.Font("Courier New", 10, System.Drawing.FontStyle.Bold);
                    btn.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
                    btn.Paint += new System.Windows.Forms.PaintEventHandler(GhostButton_Paint);
                    btn.MouseEnter += new EventHandler(InvalidateBtn);
                    btn.MouseLeave += new EventHandler(InvalidateBtn);
                    btn.MouseDown += new MouseEventHandler(InvalidateBtnMouse);
                    btn.MouseUp += new MouseEventHandler(InvalidateBtnMouse);
                    btn.Cursor = System.Windows.Forms.Cursors.Hand;
                }
            }

            foreach (System.Windows.Forms.Control child in c.Controls)
            {
                MakeTransparentRecursively(child);
            }
        }

        private static void GhostButton_Paint(object sender, System.Windows.Forms.PaintEventArgs e)
        {
            System.Windows.Forms.Button btn = (System.Windows.Forms.Button)sender;
            System.Drawing.Point p = btn.PointToClient(System.Windows.Forms.Cursor.Position);
            bool isHovered = btn.ClientRectangle.Contains(p);
            bool isPressed = (System.Windows.Forms.Control.MouseButtons & System.Windows.Forms.MouseButtons.Left) == System.Windows.Forms.MouseButtons.Left && isHovered;
            bool isFocused = btn.Focused;

            if (isPressed)
            {
                using (System.Drawing.SolidBrush b = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(60, 200, 200, 0)))
                {
                    Rectangle highlightRect = new Rectangle(0, 5, btn.Width, btn.Height - 10);
                    e.Graphics.FillRectangle(b, highlightRect);
                }
            }
            else if (isHovered || isFocused)
            {
                using (System.Drawing.SolidBrush b = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(30, 200, 200, 0)))
                {
                    Rectangle highlightRect = new Rectangle(0, 5, btn.Width, btn.Height - 10);
                    e.Graphics.FillRectangle(b, highlightRect);
                }
            }
        }

        public static void ApplyDarkInputTheme(System.Windows.Forms.Control root)
        {
            System.Drawing.Color back = System.Drawing.Color.FromArgb(25, 25, 25);
            System.Drawing.Color fore = System.Drawing.Color.FromArgb(210, 255, 210);
            ApplyDarkInputThemeRecursive(root, back, fore);
        }

        private static void ApplyDarkInputThemeRecursive(System.Windows.Forms.Control c, System.Drawing.Color back, System.Drawing.Color fore)
        {
            try { SetWindowTheme(c.Handle, "DarkMode_Explorer", null); } catch { }
            if (c is System.Windows.Forms.TextBox)
            {
                System.Windows.Forms.TextBox tb = (System.Windows.Forms.TextBox)c;
                tb.BackColor = back;
                tb.ForeColor = fore;
                tb.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            }
            else if (c is System.Windows.Forms.ComboBox)
            {
                System.Windows.Forms.ComboBox cb = (System.Windows.Forms.ComboBox)c;
                cb.BackColor = back;
                cb.ForeColor = fore;
                cb.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            }
            else if (c is System.Windows.Forms.NumericUpDown)
            {
                System.Windows.Forms.NumericUpDown nud = (System.Windows.Forms.NumericUpDown)c;
                nud.BackColor = back;
                nud.ForeColor = fore;
                nud.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            }

            foreach (System.Windows.Forms.Control child in c.Controls)
            {
                ApplyDarkInputThemeRecursive(child, back, fore);
            }
        }
    }
}

namespace FOnlineModder
{
    public class User32
    {
        [DllImport("user32.dll")]
        public static extern bool EnumDisplaySettings(string deviceName, int modeNum, ref User32.DEVMODE devMode);

        public const int ENUM_CURRENT_SETTINGS = -1;
        public const int ENUM_REGISTRY_SETTINGS = -2;

        public struct DEVMODE
        {
            private const int CCHDEVICENAME = 32;
            private const int CCHFORMNAME = 32;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string dmDeviceName;

            public short dmSpecVersion;
            public short dmDriverVersion;
            public short dmSize;
            public short dmDriverExtra;
            public int dmFields;
            public int dmPositionX;
            public int dmPositionY;
            public ScreenOrientation dmDisplayOrientation;
            public int dmDisplayFixedOutput;
            public short dmColor;
            public short dmDuplex;
            public short dmYResolution;
            public short dmTTOption;
            public short dmCollate;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string dmFormName;

            public short dmLogPixels;
            public int dmBitsPerPel;
            public int dmPelsWidth;
            public int dmPelsHeight;
            public int dmDisplayFlags;
            public int dmDisplayFrequency;
            public int dmICMMethod;
            public int dmICMIntent;
            public int dmMediaType;
            public int dmDitherType;
            public int dmReserved1;
            public int dmReserved2;
            public int dmPanningWidth;
            public int dmPanningHeight;
        }
    }
}

namespace FOnlineModder
{
    public partial class ConfiguratorModule : ClassicPipBoy.PipBoyModule
    {
        protected override void Dispose(bool disposing)
        {
            if (disposing && this.components != null)
            {
                this.components.Dispose();
            }
            base.Dispose(disposing);
        }

        private void InitializeComponent()
        {
            global::System.ComponentModel.ComponentResourceManager componentResourceManager = new global::System.ComponentModel.ComponentResourceManager(typeof(ConfiguratorModule));
            this.panelPage1 = new global::System.Windows.Forms.Panel();
            this.groupBox6 = new global::System.Windows.Forms.GroupBox();
            this.sw_RCtrl = new global::System.Windows.Forms.RadioButton();
            this.sw_AltShift = new global::System.Windows.Forms.RadioButton();
            this.sw_CtrlShift = new global::System.Windows.Forms.RadioButton();
            this.groupBox5 = new global::System.Windows.Forms.GroupBox();
            this.ch_Invert = new global::System.Windows.Forms.CheckBox();
            this.numericScrollStep = new global::System.Windows.Forms.NumericUpDown();
            this.numericScrollDelay = new global::System.Windows.Forms.NumericUpDown();
            this.label2 = new global::System.Windows.Forms.Label();
            this.label1 = new global::System.Windows.Forms.Label();
            this.groupBox4 = new global::System.Windows.Forms.GroupBox();
            this.ch_Flash = new global::System.Windows.Forms.CheckBox();
            this.ch_Beep = new global::System.Windows.Forms.CheckBox();
            this.groupBox3 = new global::System.Windows.Forms.GroupBox();
            this.sw_Both = new global::System.Windows.Forms.RadioButton();
            this.sw_Numbers = new global::System.Windows.Forms.RadioButton();
            this.sw_Lines = new global::System.Windows.Forms.RadioButton();
            this.groupBox2 = new global::System.Windows.Forms.GroupBox();
            this.sw_Ukrainian = new global::System.Windows.Forms.RadioButton();
            this.sw_Russian = new global::System.Windows.Forms.RadioButton();
            this.sw_English = new global::System.Windows.Forms.RadioButton();
            this.groupBox1 = new global::System.Windows.Forms.GroupBox();
            this.intr_prev = new global::System.Windows.Forms.PictureBox();
            this.interfaces = new global::System.Windows.Forms.ComboBox();
            this.intr_desc = new global::System.Windows.Forms.TextBox();
            this.panelPage2 = new global::System.Windows.Forms.Panel();
            this.groupBox8 = new global::System.Windows.Forms.GroupBox();
            this.ch_AlwaysRun = new global::System.Windows.Forms.CheckBox();
            this.label3 = new global::System.Windows.Forms.Label();
            this.numericDmgDelay = new global::System.Windows.Forms.NumericUpDown();
            this.numericTxtDelay = new global::System.Windows.Forms.NumericUpDown();
            this.label4 = new global::System.Windows.Forms.Label();
            this.groupBox7 = new global::System.Windows.Forms.GroupBox();
            this.sw_Short = new global::System.Windows.Forms.RadioButton();
            this.sw_Full = new global::System.Windows.Forms.RadioButton();
            this.panelPage3 = new global::System.Windows.Forms.Panel();
            this.groupBox10 = new global::System.Windows.Forms.GroupBox();
            this.label11 = new global::System.Windows.Forms.Label();
            this.txtProxyPass = new global::System.Windows.Forms.TextBox();
            this.txtProxyUser = new global::System.Windows.Forms.TextBox();
            this.label10 = new global::System.Windows.Forms.Label();
            this.label9 = new global::System.Windows.Forms.Label();
            this.numericProxyPort = new global::System.Windows.Forms.NumericUpDown();
            this.label8 = new global::System.Windows.Forms.Label();
            this.label7 = new global::System.Windows.Forms.Label();
            this.txtProxyHost = new global::System.Windows.Forms.TextBox();
            this.sw_HTTP = new global::System.Windows.Forms.RadioButton();
            this.sw_Socks5 = new global::System.Windows.Forms.RadioButton();
            this.sw_Socks4 = new global::System.Windows.Forms.RadioButton();
            this.sw_NoHost = new global::System.Windows.Forms.RadioButton();
            this.groupBox9 = new global::System.Windows.Forms.GroupBox();
            this.label6 = new global::System.Windows.Forms.Label();
            this.numericPort = new global::System.Windows.Forms.NumericUpDown();
            this.label5 = new global::System.Windows.Forms.Label();
            this.HostList = new global::System.Windows.Forms.ComboBox();
            this.panelPage4 = new global::System.Windows.Forms.Panel();
            this.groupBox14 = new global::System.Windows.Forms.GroupBox();
            this.numericFlushValue = new global::System.Windows.Forms.NumericUpDown();
            this.numericTextureSize = new global::System.Windows.Forms.NumericUpDown();
            this.label21 = new global::System.Windows.Forms.Label();
            this.label20 = new global::System.Windows.Forms.Label();
            this.numericFixedFPS = new global::System.Windows.Forms.NumericUpDown();
            this.label19 = new global::System.Windows.Forms.Label();
            this.numericAnimSmooth = new global::System.Windows.Forms.NumericUpDown();
            this.label18 = new global::System.Windows.Forms.Label();
            this.numeric3DFPS = new global::System.Windows.Forms.NumericUpDown();
            this.label17 = new global::System.Windows.Forms.Label();
            this.cmb_MultiSampling = new global::System.Windows.Forms.ComboBox();
            this.label16 = new global::System.Windows.Forms.Label();
            this.groupBox13 = new global::System.Windows.Forms.GroupBox();
            this.numericLight = new global::System.Windows.Forms.NumericUpDown();
            this.label15 = new global::System.Windows.Forms.Label();
            this.ch_AlwaysOnTop = new global::System.Windows.Forms.CheckBox();
            this.ch_VSync = new global::System.Windows.Forms.CheckBox();
            this.ch_FullScreen = new global::System.Windows.Forms.CheckBox();
            this.groupBox12 = new global::System.Windows.Forms.GroupBox();
            this.cmb_Resolutions = new global::System.Windows.Forms.ComboBox();
            this.panelPage5 = new global::System.Windows.Forms.Panel();
            this.groupBox15 = new global::System.Windows.Forms.GroupBox();
            this.musicScroll = new global::System.Windows.Forms.HScrollBar();
            this.groupBox11 = new global::System.Windows.Forms.GroupBox();
            this.soundScroll = new global::System.Windows.Forms.HScrollBar();
            this.btn_Save = new global::ClassicPipBoy.TabSelectorButton();
            this.panelPage1.SuspendLayout();
            this.groupBox6.SuspendLayout();
            this.groupBox5.SuspendLayout();
            ((global::System.ComponentModel.ISupportInitialize)this.numericScrollStep).BeginInit();
            ((global::System.ComponentModel.ISupportInitialize)this.numericScrollDelay).BeginInit();
            this.groupBox4.SuspendLayout();
            this.groupBox3.SuspendLayout();
            this.groupBox2.SuspendLayout();
            this.groupBox1.SuspendLayout();
            ((global::System.ComponentModel.ISupportInitialize)this.intr_prev).BeginInit();
            this.panelPage2.SuspendLayout();
            this.groupBox8.SuspendLayout();
            ((global::System.ComponentModel.ISupportInitialize)this.numericDmgDelay).BeginInit();
            ((global::System.ComponentModel.ISupportInitialize)this.numericTxtDelay).BeginInit();
            this.groupBox7.SuspendLayout();
            this.panelPage3.SuspendLayout();
            this.groupBox10.SuspendLayout();
            ((global::System.ComponentModel.ISupportInitialize)this.numericProxyPort).BeginInit();
            this.groupBox9.SuspendLayout();
            ((global::System.ComponentModel.ISupportInitialize)this.numericPort).BeginInit();
            this.panelPage4.SuspendLayout();
            this.groupBox14.SuspendLayout();
            ((global::System.ComponentModel.ISupportInitialize)this.numericFlushValue).BeginInit();
            ((global::System.ComponentModel.ISupportInitialize)this.numericTextureSize).BeginInit();
            ((global::System.ComponentModel.ISupportInitialize)this.numericFixedFPS).BeginInit();
            ((global::System.ComponentModel.ISupportInitialize)this.numericAnimSmooth).BeginInit();
            ((global::System.ComponentModel.ISupportInitialize)this.numeric3DFPS).BeginInit();
            this.groupBox13.SuspendLayout();
            ((global::System.ComponentModel.ISupportInitialize)this.numericLight).BeginInit();
            this.groupBox12.SuspendLayout();
            this.panelPage5.SuspendLayout();
            this.groupBox15.SuspendLayout();
            this.groupBox11.SuspendLayout();
            base.SuspendLayout();
            this.Controls.Add(this.panelPage1);
            this.Controls.Add(this.panelPage2);
            this.Controls.Add(this.panelPage3);
            this.Controls.Add(this.panelPage4);
            this.Controls.Add(this.panelPage5);
            this.panelPage1.Controls.Add(this.groupBox6);
            this.panelPage1.Controls.Add(this.groupBox5);
            this.panelPage1.Controls.Add(this.groupBox4);
            this.panelPage1.Controls.Add(this.groupBox3);
            this.panelPage1.Controls.Add(this.groupBox2);
            this.panelPage1.Controls.Add(this.groupBox1);
            this.panelPage1.Location = new global::System.Drawing.Point(4, 22);
            this.panelPage1.Name = "tabPage1";
            this.panelPage1.Padding = new global::System.Windows.Forms.Padding(3);
            this.panelPage1.Size = new global::System.Drawing.Size(634, 326);
            this.panelPage1.TabIndex = 0;
            this.panelPage1.Text = "Интерфейс";
            this.panelPage1.Click += new global::System.EventHandler(this.panelPage1_Click);
            this.groupBox6.Controls.Add(this.sw_RCtrl);
            this.groupBox6.Controls.Add(this.sw_AltShift);
            this.groupBox6.Controls.Add(this.sw_CtrlShift);
            this.groupBox6.Font = new global::System.Drawing.Font("Microsoft Sans Serif", 9.75f, global::System.Drawing.FontStyle.Bold, global::System.Drawing.GraphicsUnit.Point, 204);
            this.groupBox6.Location = new global::System.Drawing.Point(276, 166);
            this.groupBox6.Name = "groupBox6";
            this.groupBox6.Size = new global::System.Drawing.Size(352, 47);
            this.groupBox6.TabIndex = 16;
            this.groupBox6.TabStop = false;
            this.groupBox6.Text = "Переключение раскладки";
            this.sw_RCtrl.AutoSize = true;
            this.sw_RCtrl.Location = new global::System.Drawing.Point(269, 17);
            this.sw_RCtrl.Name = "sw_RCtrl";
            this.sw_RCtrl.Size = new global::System.Drawing.Size(60, 20);
            this.sw_RCtrl.TabIndex = 14;
            this.sw_RCtrl.TabStop = true;
            this.sw_RCtrl.Text = "RCtrl";
            this.sw_RCtrl.UseVisualStyleBackColor = true;
            this.sw_RCtrl.CheckedChanged += new global::System.EventHandler(this.sw_RCtrl_CheckedChanged);
            this.sw_AltShift.AutoSize = true;
            this.sw_AltShift.Font = new global::System.Drawing.Font("Microsoft Sans Serif", 9.75f, global::System.Drawing.FontStyle.Bold, global::System.Drawing.GraphicsUnit.Point, 204);
            this.sw_AltShift.Location = new global::System.Drawing.Point(142, 17);
            this.sw_AltShift.Name = "sw_AltShift";
            this.sw_AltShift.Size = new global::System.Drawing.Size(90, 20);
            this.sw_AltShift.TabIndex = 13;
            this.sw_AltShift.TabStop = true;
            this.sw_AltShift.Text = "Alt + Shift";
            this.sw_AltShift.UseVisualStyleBackColor = true;
            this.sw_AltShift.CheckedChanged += new global::System.EventHandler(this.sw_AltShift_CheckedChanged);
            this.sw_CtrlShift.AutoSize = true;
            this.sw_CtrlShift.Font = new global::System.Drawing.Font("Microsoft Sans Serif", 9.75f, global::System.Drawing.FontStyle.Bold, global::System.Drawing.GraphicsUnit.Point, 204);
            this.sw_CtrlShift.Location = new global::System.Drawing.Point(10, 18);
            this.sw_CtrlShift.Name = "sw_CtrlShift";
            this.sw_CtrlShift.Size = new global::System.Drawing.Size(95, 20);
            this.sw_CtrlShift.TabIndex = 12;
            this.sw_CtrlShift.TabStop = true;
            this.sw_CtrlShift.Text = "Ctrl + Shift";
            this.sw_CtrlShift.UseVisualStyleBackColor = true;
            this.sw_CtrlShift.CheckedChanged += new global::System.EventHandler(this.sw_CtrlShift_CheckedChanged);
            this.groupBox5.Controls.Add(this.ch_Invert);
            this.groupBox5.Controls.Add(this.numericScrollStep);
            this.groupBox5.Controls.Add(this.numericScrollDelay);
            this.groupBox5.Controls.Add(this.label2);
            this.groupBox5.Controls.Add(this.label1);
            this.groupBox5.Font = new global::System.Drawing.Font("Microsoft Sans Serif", 9.75f, global::System.Drawing.FontStyle.Bold, global::System.Drawing.GraphicsUnit.Point, 204);
            this.groupBox5.Location = new global::System.Drawing.Point(276, 219);
            this.groupBox5.Name = "groupBox5";
            this.groupBox5.Size = new global::System.Drawing.Size(352, 103);
            this.groupBox5.TabIndex = 15;
            this.groupBox5.TabStop = false;
            this.groupBox5.Text = "Разное";
            this.ch_Invert.Font = new global::System.Drawing.Font("Microsoft Sans Serif", 9.75f, global::System.Drawing.FontStyle.Bold, global::System.Drawing.GraphicsUnit.Point, 204);
            this.ch_Invert.Location = new global::System.Drawing.Point(6, 17);
            this.ch_Invert.Name = "ch_Invert";
            this.ch_Invert.Size = new global::System.Drawing.Size(352, 22);
            this.ch_Invert.TabIndex = 10;
            this.ch_Invert.Text = "Инвертирование текста в окне сообщений";
            this.ch_Invert.UseVisualStyleBackColor = true;
            this.ch_Invert.CheckedChanged += new global::System.EventHandler(this.ch_Invert_CheckedChanged);
            this.numericScrollStep.Font = new global::System.Drawing.Font("Microsoft Sans Serif", 8.25f, global::System.Drawing.FontStyle.Bold, global::System.Drawing.GraphicsUnit.Point, 204);
            this.numericScrollStep.Location = new global::System.Drawing.Point(305, 73);
            global::System.Windows.Forms.NumericUpDown numericUpDown = this.numericScrollStep;
            int[] array = new int[4];
            array[0] = 32;
            numericUpDown.Maximum = new decimal(array);
            this.numericScrollStep.Name = "numericScrollStep";
            this.numericScrollStep.Size = new global::System.Drawing.Size(41, 20);
            this.numericScrollStep.TabIndex = 14;
            global::System.Windows.Forms.NumericUpDown numericUpDown2 = this.numericScrollStep;
            int[] array2 = new int[4];
            array2[0] = 1;
            numericUpDown2.Value = new decimal(array2);
            this.numericScrollDelay.Font = new global::System.Drawing.Font("Microsoft Sans Serif", 8.25f, global::System.Drawing.FontStyle.Bold, global::System.Drawing.GraphicsUnit.Point, 204);
            this.numericScrollDelay.Location = new global::System.Drawing.Point(305, 43);
            global::System.Windows.Forms.NumericUpDown numericUpDown3 = this.numericScrollDelay;
            int[] array3 = new int[4];
            array3[0] = 32;
            numericUpDown3.Maximum = new decimal(array3);
            this.numericScrollDelay.Name = "numericScrollDelay";
            this.numericScrollDelay.Size = new global::System.Drawing.Size(41, 20);
            this.numericScrollDelay.TabIndex = 11;
            this.numericScrollDelay.ValueChanged += new global::System.EventHandler(this.numericScrollDelay_ValueChanged);
            this.label2.AutoSize = true;
            this.label2.Font = new global::System.Drawing.Font("Microsoft Sans Serif", 9.75f, global::System.Drawing.FontStyle.Bold, global::System.Drawing.GraphicsUnit.Point, 204);
            this.label2.Location = new global::System.Drawing.Point(6, 77);
            this.label2.Name = "label2";
            this.label2.Size = new global::System.Drawing.Size(126, 16);
            this.label2.TabIndex = 13;
            this.label2.Text = "Шаг скроллинга";
            this.label2.Click += new global::System.EventHandler(this.label2_Click);
            this.label1.AutoSize = true;
            this.label1.Font = new global::System.Drawing.Font("Microsoft Sans Serif", 9.75f, global::System.Drawing.FontStyle.Bold, global::System.Drawing.GraphicsUnit.Point, 204);
            this.label1.Location = new global::System.Drawing.Point(6, 47);
            this.label1.Name = "label1";
            this.label1.Size = new global::System.Drawing.Size(171, 16);
            this.label1.TabIndex = 12;
            this.label1.Text = "Задержка скроллинга";
            this.groupBox4.Controls.Add(this.ch_Flash);
            this.groupBox4.Controls.Add(this.ch_Beep);
            this.groupBox4.Font = new global::System.Drawing.Font("Microsoft Sans Serif", 9.75f, global::System.Drawing.FontStyle.Bold, global::System.Drawing.GraphicsUnit.Point, 204);
            this.groupBox4.Location = new global::System.Drawing.Point(276, 110);
            this.groupBox4.Name = "groupBox4";
            this.groupBox4.Size = new global::System.Drawing.Size(352, 50);
            this.groupBox4.TabIndex = 9;
            this.groupBox4.TabStop = false;
            this.groupBox4.Text = "Извещения при неактивном окне";
            this.ch_Flash.AutoSize = true;
            this.ch_Flash.Font = new global::System.Drawing.Font("Microsoft Sans Serif", 9.75f, global::System.Drawing.FontStyle.Bold, global::System.Drawing.GraphicsUnit.Point, 204);
            this.ch_Flash.Location = new global::System.Drawing.Point(186, 21);
            this.ch_Flash.Name = "ch_Flash";
            this.ch_Flash.Size = new global::System.Drawing.Size(91, 20);
            this.ch_Flash.TabIndex = 1;
            this.ch_Flash.Text = "Мигание";
            this.ch_Flash.UseVisualStyleBackColor = true;
            this.ch_Flash.CheckedChanged += new global::System.EventHandler(this.ch_Flash_CheckedChanged);
            this.ch_Beep.AutoSize = true;
            this.ch_Beep.Font = new global::System.Drawing.Font("Microsoft Sans Serif", 9.75f, global::System.Drawing.FontStyle.Bold, global::System.Drawing.GraphicsUnit.Point, 204);
            this.ch_Beep.Location = new global::System.Drawing.Point(10, 21);
            this.ch_Beep.Name = "ch_Beep";
            this.ch_Beep.Size = new global::System.Drawing.Size(63, 20);
            this.ch_Beep.TabIndex = 0;
            this.ch_Beep.Text = "Звук";
            this.ch_Beep.UseVisualStyleBackColor = true;
            this.ch_Beep.CheckedChanged += new global::System.EventHandler(this.ch_Beep_CheckedChanged);
            this.groupBox3.Controls.Add(this.sw_Both);
            this.groupBox3.Controls.Add(this.sw_Numbers);
            this.groupBox3.Controls.Add(this.sw_Lines);
            this.groupBox3.Font = new global::System.Drawing.Font("Microsoft Sans Serif", 9.75f, global::System.Drawing.FontStyle.Bold, global::System.Drawing.GraphicsUnit.Point, 204);
            this.groupBox3.Location = new global::System.Drawing.Point(276, 58);
            this.groupBox3.Name = "groupBox3";
            this.groupBox3.Size = new global::System.Drawing.Size(352, 46);
            this.groupBox3.TabIndex = 8;
            this.groupBox3.TabStop = false;
            this.groupBox3.Text = "Индикатор патронов и износа";
            this.sw_Both.AutoSize = true;
            this.sw_Both.Font = new global::System.Drawing.Font("Microsoft Sans Serif", 9.75f, global::System.Drawing.FontStyle.Bold, global::System.Drawing.GraphicsUnit.Point, 204);
            this.sw_Both.Location = new global::System.Drawing.Point(186, 21);
            this.sw_Both.Name = "sw_Both";
            this.sw_Both.Size = new global::System.Drawing.Size(55, 20);
            this.sw_Both.TabIndex = 11;
            this.sw_Both.TabStop = true;
            this.sw_Both.Text = "Оба";
            this.sw_Both.UseVisualStyleBackColor = true;
            this.sw_Both.CheckedChanged += new global::System.EventHandler(this.sw_Both_CheckedChanged);
            this.sw_Numbers.AutoSize = true;
            this.sw_Numbers.Font = new global::System.Drawing.Font("Microsoft Sans Serif", 9.75f, global::System.Drawing.FontStyle.Bold, global::System.Drawing.GraphicsUnit.Point, 204);
            this.sw_Numbers.Location = new global::System.Drawing.Point(93, 21);
            this.sw_Numbers.Name = "sw_Numbers";
            this.sw_Numbers.Size = new global::System.Drawing.Size(76, 20);
            this.sw_Numbers.TabIndex = 10;
            this.sw_Numbers.TabStop = true;
            this.sw_Numbers.Text = "Цифры";
            this.sw_Numbers.UseVisualStyleBackColor = true;
            this.sw_Numbers.CheckedChanged += new global::System.EventHandler(this.sw_Numbers_CheckedChanged);
            this.sw_Lines.AutoSize = true;
            this.sw_Lines.Font = new global::System.Drawing.Font("Microsoft Sans Serif", 9.75f, global::System.Drawing.FontStyle.Bold, global::System.Drawing.GraphicsUnit.Point, 204);
            this.sw_Lines.Location = new global::System.Drawing.Point(10, 20);
            this.sw_Lines.Name = "sw_Lines";
            this.sw_Lines.Size = new global::System.Drawing.Size(72, 20);
            this.sw_Lines.TabIndex = 9;
            this.sw_Lines.TabStop = true;
            this.sw_Lines.Text = "Линии";
            this.sw_Lines.UseVisualStyleBackColor = true;
            this.sw_Lines.CheckedChanged += new global::System.EventHandler(this.sw_Lines_CheckedChanged);
            this.groupBox2.Controls.Add(this.sw_Ukrainian);
            this.groupBox2.Controls.Add(this.sw_Russian);
            this.groupBox2.Controls.Add(this.sw_English);
            this.groupBox2.Font = new global::System.Drawing.Font("Microsoft Sans Serif", 9.75f, global::System.Drawing.FontStyle.Bold, global::System.Drawing.GraphicsUnit.Point, 204);
            this.groupBox2.Location = new global::System.Drawing.Point(276, 6);
            this.groupBox2.Name = "groupBox2";
            this.groupBox2.Size = new global::System.Drawing.Size(352, 46);
            this.groupBox2.TabIndex = 7;
            this.groupBox2.TabStop = false;
            this.groupBox2.Text = "Language/Язык/Мова";
            this.sw_Ukrainian.AutoSize = true;
            this.sw_Ukrainian.Font = new global::System.Drawing.Font("Microsoft Sans Serif", 9.75f, global::System.Drawing.FontStyle.Bold, global::System.Drawing.GraphicsUnit.Point, 204);
            this.sw_Ukrainian.Location = new global::System.Drawing.Point(186, 21);
            this.sw_Ukrainian.Name = "sw_Ukrainian";
            this.sw_Ukrainian.Size = new global::System.Drawing.Size(108, 20);
            this.sw_Ukrainian.TabIndex = 8;
            this.sw_Ukrainian.TabStop = true;
            this.sw_Ukrainian.Text = "Українська";
            this.sw_Ukrainian.UseVisualStyleBackColor = true;
            this.sw_Ukrainian.CheckedChanged += new global::System.EventHandler(this.sw_Ukrainian_CheckedChanged);
            this.sw_Russian.AutoSize = true;
            this.sw_Russian.Font = new global::System.Drawing.Font("Microsoft Sans Serif", 9.75f, global::System.Drawing.FontStyle.Bold, global::System.Drawing.GraphicsUnit.Point, 204);
            this.sw_Russian.Location = new global::System.Drawing.Point(93, 21);
            this.sw_Russian.Name = "sw_Russian";
            this.sw_Russian.Size = new global::System.Drawing.Size(87, 20);
            this.sw_Russian.TabIndex = 7;
            this.sw_Russian.TabStop = true;
            this.sw_Russian.Text = "Русский";
            this.sw_Russian.UseVisualStyleBackColor = true;
            this.sw_Russian.CheckedChanged += new global::System.EventHandler(this.sw_Russian_CheckedChanged);
            this.sw_English.AutoSize = true;
            this.sw_English.Font = new global::System.Drawing.Font("Microsoft Sans Serif", 9.75f, global::System.Drawing.FontStyle.Bold, global::System.Drawing.GraphicsUnit.Point, 204);
            this.sw_English.Location = new global::System.Drawing.Point(10, 21);
            this.sw_English.Name = "sw_English";
            this.sw_English.Size = new global::System.Drawing.Size(77, 20);
            this.sw_English.TabIndex = 6;
            this.sw_English.TabStop = true;
            this.sw_English.Text = "English";
            this.sw_English.UseVisualStyleBackColor = true;
            this.sw_English.CheckedChanged += new global::System.EventHandler(this.sw_English_CheckedChanged);
            this.groupBox1.Controls.Add(this.intr_prev);
            this.groupBox1.Controls.Add(this.interfaces);
            this.groupBox1.Controls.Add(this.intr_desc);
            this.groupBox1.Font = new global::System.Drawing.Font("Microsoft Sans Serif", 9.75f, global::System.Drawing.FontStyle.Bold, global::System.Drawing.GraphicsUnit.Point, 204);
            this.groupBox1.Location = new global::System.Drawing.Point(6, 6);
            this.groupBox1.Name = "groupBox1";
            this.groupBox1.Size = new global::System.Drawing.Size(264, 316);
            this.groupBox1.TabIndex = 4;
            this.groupBox1.TabStop = false;
            this.groupBox1.Text = "Интерфейс";
            this.intr_prev.Location = new global::System.Drawing.Point(8, 52);
            this.intr_prev.Name = "intr_prev";
            this.intr_prev.Size = new global::System.Drawing.Size(250, 119);
            this.intr_prev.TabIndex = 3;
            this.intr_prev.TabStop = false;
            this.interfaces.DropDownStyle = global::System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.interfaces.FormattingEnabled = true;
            this.interfaces.Location = new global::System.Drawing.Point(8, 22);
            this.interfaces.Name = "interfaces";
            this.interfaces.Size = new global::System.Drawing.Size(250, 24);
            this.interfaces.TabIndex = 0;
            this.interfaces.SelectedIndexChanged += new global::System.EventHandler(this.interfaces_SelectedIndexChanged);
            this.intr_desc.ImeMode = global::System.Windows.Forms.ImeMode.NoControl;
            this.intr_desc.Location = new global::System.Drawing.Point(8, 177);
            this.intr_desc.Multiline = true;
            this.intr_desc.Name = "intr_desc";
            this.intr_desc.ReadOnly = true;
            this.intr_desc.Size = new global::System.Drawing.Size(250, 133);
            this.intr_desc.TabIndex = 2;
            this.panelPage2.Controls.Add(this.groupBox8);
            this.panelPage2.Controls.Add(this.groupBox7);
            this.panelPage2.Location = new global::System.Drawing.Point(4, 22);
            this.panelPage2.Name = "tabPage2";
            this.panelPage2.Padding = new global::System.Windows.Forms.Padding(3);
            this.panelPage2.Size = new global::System.Drawing.Size(634, 326);
            this.panelPage2.TabIndex = 1;
            this.panelPage2.Text = "Игра";
            this.groupBox8.Controls.Add(this.ch_AlwaysRun);
            this.groupBox8.Controls.Add(this.label3);
            this.groupBox8.Controls.Add(this.numericDmgDelay);
            this.groupBox8.Controls.Add(this.numericTxtDelay);
            this.groupBox8.Controls.Add(this.label4);
            this.groupBox8.Font = new global::System.Drawing.Font("Microsoft Sans Serif", 9.75f, global::System.Drawing.FontStyle.Bold, global::System.Drawing.GraphicsUnit.Point, 204);
            this.groupBox8.Location = new global::System.Drawing.Point(6, 123);
            this.groupBox8.Name = "groupBox8";
            this.groupBox8.Size = new global::System.Drawing.Size(622, 112);
            this.groupBox8.TabIndex = 6;
            this.groupBox8.TabStop = false;
            this.groupBox8.Text = "Разное";
            this.groupBox8.Enter += new global::System.EventHandler(this.groupBox8_Enter);
            this.ch_AlwaysRun.AutoSize = true;
            this.ch_AlwaysRun.Font = new global::System.Drawing.Font("Microsoft Sans Serif", 9.75f, global::System.Drawing.FontStyle.Bold, global::System.Drawing.GraphicsUnit.Point, 204);
            this.ch_AlwaysRun.Location = new global::System.Drawing.Point(9, 21);
            this.ch_AlwaysRun.Name = "ch_AlwaysRun";
            this.ch_AlwaysRun.Size = new global::System.Drawing.Size(146, 20);
            this.ch_AlwaysRun.TabIndex = 0;
            this.ch_AlwaysRun.Text = "Постоянный бег";
            this.ch_AlwaysRun.UseVisualStyleBackColor = true;
            this.ch_AlwaysRun.CheckedChanged += new global::System.EventHandler(this.ch_AlwaysRun_CheckedChanged);
            this.label3.AutoSize = true;
            this.label3.Font = new global::System.Drawing.Font("Microsoft Sans Serif", 9.75f, global::System.Drawing.FontStyle.Bold, global::System.Drawing.GraphicsUnit.Point, 204);
            this.label3.Location = new global::System.Drawing.Point(6, 53);
            this.label3.Name = "label3";
            this.label3.Size = new global::System.Drawing.Size(216, 16);
            this.label3.TabIndex = 1;
            this.label3.Text = "Время задержки текста (мс)";
            this.numericDmgDelay.Font = new global::System.Drawing.Font("Microsoft Sans Serif", 9.75f, global::System.Drawing.FontStyle.Bold, global::System.Drawing.GraphicsUnit.Point, 204);
            this.numericDmgDelay.Location = new global::System.Drawing.Point(546, 77);
            global::System.Windows.Forms.NumericUpDown numericUpDown4 = this.numericDmgDelay;
            int[] array4 = new int[4];
            array4[0] = 3000;
            numericUpDown4.Maximum = new decimal(array4);
            this.numericDmgDelay.Name = "numericDmgDelay";
            this.numericDmgDelay.Size = new global::System.Drawing.Size(70, 22);
            this.numericDmgDelay.TabIndex = 4;
            this.numericTxtDelay.Font = new global::System.Drawing.Font("Microsoft Sans Serif", 9.75f, global::System.Drawing.FontStyle.Bold, global::System.Drawing.GraphicsUnit.Point, 204);
            global::System.Windows.Forms.NumericUpDown numericUpDown5 = this.numericTxtDelay;
            int[] array5 = new int[4];
            array5[0] = 100;
            numericUpDown5.Increment = new decimal(array5);
            this.numericTxtDelay.Location = new global::System.Drawing.Point(546, 47);
            global::System.Windows.Forms.NumericUpDown numericUpDown6 = this.numericTxtDelay;
            int[] array6 = new int[4];
            array6[0] = 9000;
            numericUpDown6.Maximum = new decimal(array6);
            this.numericTxtDelay.Name = "numericTxtDelay";
            this.numericTxtDelay.Size = new global::System.Drawing.Size(70, 22);
            this.numericTxtDelay.TabIndex = 2;
            global::System.Windows.Forms.NumericUpDown numericUpDown7 = this.numericTxtDelay;
            int[] array7 = new int[4];
            array7[0] = 1000;
            numericUpDown7.Value = new decimal(array7);
            this.label4.AutoSize = true;
            this.label4.Font = new global::System.Drawing.Font("Microsoft Sans Serif", 9.75f, global::System.Drawing.FontStyle.Bold, global::System.Drawing.GraphicsUnit.Point, 204);
            this.label4.Location = new global::System.Drawing.Point(6, 83);
            this.label4.Name = "label4";
            this.label4.Size = new global::System.Drawing.Size(370, 16);
            this.label4.TabIndex = 3;
            this.label4.Text = "Время индикации повреждений над головой (мс)";
            this.groupBox7.Controls.Add(this.sw_Short);
            this.groupBox7.Controls.Add(this.sw_Full);
            this.groupBox7.Font = new global::System.Drawing.Font("Microsoft Sans Serif", 9.75f, global::System.Drawing.FontStyle.Bold, global::System.Drawing.GraphicsUnit.Point, 204);
            this.groupBox7.Location = new global::System.Drawing.Point(6, 75);
            this.groupBox7.Name = "groupBox7";
            this.groupBox7.Size = new global::System.Drawing.Size(622, 42);
            this.groupBox7.TabIndex = 5;
            this.groupBox7.TabStop = false;
            this.groupBox7.Text = "Боевые сообщения";
            this.sw_Short.AutoSize = true;
            this.sw_Short.Location = new global::System.Drawing.Point(95, 16);
            this.sw_Short.Name = "sw_Short";
            this.sw_Short.Size = new global::System.Drawing.Size(87, 20);
            this.sw_Short.TabIndex = 1;
            this.sw_Short.TabStop = true;
            this.sw_Short.Text = "Краткие";
            this.sw_Short.UseVisualStyleBackColor = true;
            this.sw_Short.CheckedChanged += new global::System.EventHandler(this.sw_Short_CheckedChanged);
            this.sw_Full.AutoSize = true;
            this.sw_Full.Location = new global::System.Drawing.Point(6, 16);
            this.sw_Full.Name = "sw_Full";
            this.sw_Full.Size = new global::System.Drawing.Size(83, 20);
            this.sw_Full.TabIndex = 0;
            this.sw_Full.TabStop = true;
            this.sw_Full.Text = "Полные";
            this.sw_Full.UseVisualStyleBackColor = true;
            this.sw_Full.CheckedChanged += new global::System.EventHandler(this.sw_Full_CheckedChanged);
            this.panelPage3.Controls.Add(this.groupBox10);
            this.panelPage3.Controls.Add(this.groupBox9);
            this.panelPage3.Location = new global::System.Drawing.Point(4, 22);
            this.panelPage3.Name = "tabPage3";
            this.panelPage3.Size = new global::System.Drawing.Size(634, 326);
            this.panelPage3.TabIndex = 2;
            this.panelPage3.Text = "Сеть";
            this.groupBox10.Controls.Add(this.label11);
            this.groupBox10.Controls.Add(this.txtProxyPass);
            this.groupBox10.Controls.Add(this.txtProxyUser);
            this.groupBox10.Controls.Add(this.label10);
            this.groupBox10.Controls.Add(this.label9);
            this.groupBox10.Controls.Add(this.numericProxyPort);
            this.groupBox10.Controls.Add(this.label8);
            this.groupBox10.Controls.Add(this.label7);
            this.groupBox10.Controls.Add(this.txtProxyHost);
            this.groupBox10.Controls.Add(this.sw_HTTP);
            this.groupBox10.Controls.Add(this.sw_Socks5);
            this.groupBox10.Controls.Add(this.sw_Socks4);
            this.groupBox10.Controls.Add(this.sw_NoHost);
            this.groupBox10.Font = new global::System.Drawing.Font("Microsoft Sans Serif", 9.75f, global::System.Drawing.FontStyle.Bold, global::System.Drawing.GraphicsUnit.Point, 204);
            this.groupBox10.Location = new global::System.Drawing.Point(9, 120);
            this.groupBox10.Name = "groupBox10";
            this.groupBox10.Size = new global::System.Drawing.Size(620, 158);
            this.groupBox10.TabIndex = 1;
            this.groupBox10.TabStop = false;
            this.groupBox10.Text = "Прокси";
            this.label11.AutoSize = true;
            this.label11.Location = new global::System.Drawing.Point(356, 78);
            this.label11.Name = "label11";
            this.label11.Size = new global::System.Drawing.Size(63, 16);
            this.label11.TabIndex = 12;
            this.label11.Text = "Пароль";
            this.txtProxyPass.Location = new global::System.Drawing.Point(359, 102);
            this.txtProxyPass.Name = "txtProxyPass";
            this.txtProxyPass.Size = new global::System.Drawing.Size(202, 22);
            this.txtProxyPass.TabIndex = 11;
            this.txtProxyPass.TextChanged += new global::System.EventHandler(this.txtProxyPass_TextChanged);
            this.txtProxyUser.Location = new global::System.Drawing.Point(151, 102);
            this.txtProxyUser.Name = "txtProxyUser";
            this.txtProxyUser.Size = new global::System.Drawing.Size(202, 22);
            this.txtProxyUser.TabIndex = 10;
            this.label10.AutoSize = true;
            this.label10.Location = new global::System.Drawing.Point(148, 80);
            this.label10.Name = "label10";
            this.label10.Size = new global::System.Drawing.Size(52, 16);
            this.label10.TabIndex = 9;
            this.label10.Text = "Логин";
            this.label10.Click += new global::System.EventHandler(this.label10_Click);
            this.label9.AutoSize = true;
            this.label9.Location = new global::System.Drawing.Point(398, 27);
            this.label9.Name = "label9";
            this.label9.Size = new global::System.Drawing.Size(45, 16);
            this.label9.TabIndex = 8;
            this.label9.Text = "Порт";
            this.numericProxyPort.Location = new global::System.Drawing.Point(401, 48);
            global::System.Windows.Forms.NumericUpDown numericUpDown8 = this.numericProxyPort;
            int[] array8 = new int[4];
            array8[0] = 55777;
            numericUpDown8.Maximum = new decimal(array8);
            this.numericProxyPort.Name = "numericProxyPort";
            this.numericProxyPort.Size = new global::System.Drawing.Size(82, 22);
            this.numericProxyPort.TabIndex = 7;
            global::System.Windows.Forms.NumericUpDown numericUpDown9 = this.numericProxyPort;
            int[] array9 = new int[4];
            array9[0] = 1;
            numericUpDown9.Value = new decimal(array9);
            this.label8.AutoSize = true;
            this.label8.Location = new global::System.Drawing.Point(148, 27);
            this.label8.Name = "label8";
            this.label8.Size = new global::System.Drawing.Size(42, 16);
            this.label8.TabIndex = 6;
            this.label8.Text = "Хост";
            this.label7.AutoSize = true;
            this.label7.Location = new global::System.Drawing.Point(3, 27);
            this.label7.Name = "label7";
            this.label7.Size = new global::System.Drawing.Size(36, 16);
            this.label7.TabIndex = 5;
            this.label7.Text = "Тип";
            this.txtProxyHost.Location = new global::System.Drawing.Point(151, 50);
            this.txtProxyHost.Name = "txtProxyHost";
            this.txtProxyHost.Size = new global::System.Drawing.Size(244, 22);
            this.txtProxyHost.TabIndex = 4;
            this.sw_HTTP.AutoSize = true;
            this.sw_HTTP.Location = new global::System.Drawing.Point(6, 128);
            this.sw_HTTP.Name = "sw_HTTP";
            this.sw_HTTP.Size = new global::System.Drawing.Size(67, 20);
            this.sw_HTTP.TabIndex = 3;
            this.sw_HTTP.TabStop = true;
            this.sw_HTTP.Text = "HTTP";
            this.sw_HTTP.UseVisualStyleBackColor = true;
            this.sw_HTTP.CheckedChanged += new global::System.EventHandler(this.sw_HTTP_CheckedChanged);
            this.sw_Socks5.AutoSize = true;
            this.sw_Socks5.Location = new global::System.Drawing.Point(6, 102);
            this.sw_Socks5.Name = "sw_Socks5";
            this.sw_Socks5.Size = new global::System.Drawing.Size(77, 20);
            this.sw_Socks5.TabIndex = 2;
            this.sw_Socks5.TabStop = true;
            this.sw_Socks5.Text = "Socks5";
            this.sw_Socks5.UseVisualStyleBackColor = true;
            this.sw_Socks5.CheckedChanged += new global::System.EventHandler(this.sw_Socks5_CheckedChanged);
            this.sw_Socks4.AutoSize = true;
            this.sw_Socks4.Location = new global::System.Drawing.Point(6, 76);
            this.sw_Socks4.Name = "sw_Socks4";
            this.sw_Socks4.Size = new global::System.Drawing.Size(77, 20);
            this.sw_Socks4.TabIndex = 1;
            this.sw_Socks4.TabStop = true;
            this.sw_Socks4.Text = "Socks4";
            this.sw_Socks4.UseVisualStyleBackColor = true;
            this.sw_Socks4.CheckedChanged += new global::System.EventHandler(this.sw_Socks4_CheckedChanged);
            this.sw_NoHost.AutoSize = true;
            this.sw_NoHost.Location = new global::System.Drawing.Point(6, 50);
            this.sw_NoHost.Name = "sw_NoHost";
            this.sw_NoHost.Size = new global::System.Drawing.Size(109, 20);
            this.sw_NoHost.TabIndex = 0;
            this.sw_NoHost.TabStop = true;
            this.sw_NoHost.Text = "Отключено";
            this.sw_NoHost.UseVisualStyleBackColor = true;
            this.sw_NoHost.CheckedChanged += new global::System.EventHandler(this.sw_NoHost_CheckedChanged);
            this.groupBox9.Controls.Add(this.label6);
            this.groupBox9.Controls.Add(this.numericPort);
            this.groupBox9.Controls.Add(this.label5);
            this.groupBox9.Controls.Add(this.HostList);
            this.groupBox9.Font = new global::System.Drawing.Font("Microsoft Sans Serif", 9.75f, global::System.Drawing.FontStyle.Bold, global::System.Drawing.GraphicsUnit.Point, 204);
            this.groupBox9.Location = new global::System.Drawing.Point(6, 41);
            this.groupBox9.Name = "groupBox9";
            this.groupBox9.Size = new global::System.Drawing.Size(623, 73);
            this.groupBox9.TabIndex = 0;
            this.groupBox9.TabStop = false;
            this.groupBox9.Text = "Игровой сервер";
            this.label6.AutoSize = true;
            this.label6.Location = new global::System.Drawing.Point(278, 18);
            this.label6.Name = "label6";
            this.label6.Size = new global::System.Drawing.Size(45, 16);
            this.label6.TabIndex = 3;
            this.label6.Text = "Порт";
            this.numericPort.Location = new global::System.Drawing.Point(278, 38);
            global::System.Windows.Forms.NumericUpDown numericUpDown10 = this.numericPort;
            int[] array10 = new int[4];
            array10[0] = 55777;
            numericUpDown10.Maximum = new decimal(array10);
            this.numericPort.Name = "numericPort";
            this.numericPort.Size = new global::System.Drawing.Size(79, 22);
            this.numericPort.TabIndex = 2;
            global::System.Windows.Forms.NumericUpDown numericUpDown11 = this.numericPort;
            int[] array11 = new int[4];
            array11[0] = 1;
            numericUpDown11.Value = new decimal(array11);
            this.label5.AutoSize = true;
            this.label5.Location = new global::System.Drawing.Point(6, 18);
            this.label5.Name = "label5";
            this.label5.Size = new global::System.Drawing.Size(42, 16);
            this.label5.TabIndex = 1;
            this.label5.Text = "Хост";
            this.HostList.FormattingEnabled = true;
            this.HostList.Location = new global::System.Drawing.Point(6, 38);
            this.HostList.Name = "HostList";
            this.HostList.Size = new global::System.Drawing.Size(244, 24);
            this.HostList.TabIndex = 0;
            this.HostList.SelectedIndexChanged += new global::System.EventHandler(this.comboBox1_SelectedIndexChanged);
            this.panelPage4.Controls.Add(this.groupBox14);
            this.panelPage4.Controls.Add(this.groupBox13);
            this.panelPage4.Controls.Add(this.groupBox12);
            this.panelPage4.Location = new global::System.Drawing.Point(4, 22);
            this.panelPage4.Name = "tabPage4";
            this.panelPage4.Size = new global::System.Drawing.Size(634, 326);
            this.panelPage4.TabIndex = 3;
            this.panelPage4.Text = "Видео";
            this.groupBox14.Controls.Add(this.numericFlushValue);
            this.groupBox14.Controls.Add(this.numericTextureSize);
            this.groupBox14.Controls.Add(this.label21);
            this.groupBox14.Controls.Add(this.label20);
            this.groupBox14.Controls.Add(this.numericFixedFPS);
            this.groupBox14.Controls.Add(this.label19);
            this.groupBox14.Controls.Add(this.numericAnimSmooth);
            this.groupBox14.Controls.Add(this.label18);
            this.groupBox14.Controls.Add(this.numeric3DFPS);
            this.groupBox14.Controls.Add(this.label17);
            this.groupBox14.Controls.Add(this.cmb_MultiSampling);
            this.groupBox14.Controls.Add(this.label16);
            this.groupBox14.Font = new global::System.Drawing.Font("Microsoft Sans Serif", 9.75f, global::System.Drawing.FontStyle.Bold, global::System.Drawing.GraphicsUnit.Point, 204);
            this.groupBox14.Location = new global::System.Drawing.Point(10, 153);
            this.groupBox14.Name = "groupBox14";
            this.groupBox14.Size = new global::System.Drawing.Size(609, 157);
            this.groupBox14.TabIndex = 3;
            this.groupBox14.TabStop = false;
            this.groupBox14.Text = "Продвинутые";
            this.numericFlushValue.Location = new global::System.Drawing.Point(521, 24);
            global::System.Windows.Forms.NumericUpDown numericUpDown12 = this.numericFlushValue;
            int[] array12 = new int[4];
            array12[0] = 1000;
            numericUpDown12.Maximum = new decimal(array12);
            global::System.Windows.Forms.NumericUpDown numericUpDown13 = this.numericFlushValue;
            int[] array13 = new int[4];
            array13[0] = 1;
            numericUpDown13.Minimum = new decimal(array13);
            this.numericFlushValue.Name = "numericFlushValue";
            this.numericFlushValue.Size = new global::System.Drawing.Size(82, 22);
            this.numericFlushValue.TabIndex = 11;
            global::System.Windows.Forms.NumericUpDown numericUpDown14 = this.numericFlushValue;
            int[] array14 = new int[4];
            array14[0] = 1;
            numericUpDown14.Value = new decimal(array14);
            this.numericTextureSize.Location = new global::System.Drawing.Point(521, 53);
            global::System.Windows.Forms.NumericUpDown numericUpDown15 = this.numericTextureSize;
            int[] array15 = new int[4];
            array15[0] = 8192;
            numericUpDown15.Maximum = new decimal(array15);
            global::System.Windows.Forms.NumericUpDown numericUpDown16 = this.numericTextureSize;
            int[] array16 = new int[4];
            array16[0] = 256;
            numericUpDown16.Minimum = new decimal(array16);
            this.numericTextureSize.Name = "numericTextureSize";
            this.numericTextureSize.Size = new global::System.Drawing.Size(82, 22);
            this.numericTextureSize.TabIndex = 10;
            global::System.Windows.Forms.NumericUpDown numericUpDown17 = this.numericTextureSize;
            int[] array17 = new int[4];
            array17[0] = 256;
            numericUpDown17.Value = new decimal(array17);
            this.label21.AutoSize = true;
            this.label21.Location = new global::System.Drawing.Point(353, 59);
            this.label21.Name = "label21";
            this.label21.Size = new global::System.Drawing.Size(127, 16);
            this.label21.TabIndex = 9;
            this.label21.Text = "Размер текстур";
            this.label20.AutoSize = true;
            this.label20.Location = new global::System.Drawing.Point(353, 30);
            this.label20.Name = "label20";
            this.label20.Size = new global::System.Drawing.Size(167, 16);
            this.label20.TabIndex = 8;
            this.label20.Text = "Кэшируемые спрайты";
            this.numericFixedFPS.Location = new global::System.Drawing.Point(275, 112);
            global::System.Windows.Forms.NumericUpDown numericUpDown18 = this.numericFixedFPS;
            int[] array18 = new int[4];
            array18[0] = 1000;
            numericUpDown18.Maximum = new decimal(array18);
            this.numericFixedFPS.Name = "numericFixedFPS";
            this.numericFixedFPS.Size = new global::System.Drawing.Size(60, 22);
            this.numericFixedFPS.TabIndex = 7;
            this.label19.AutoSize = true;
            this.label19.Location = new global::System.Drawing.Point(6, 116);
            this.label19.Name = "label19";
            this.label19.Size = new global::System.Drawing.Size(160, 16);
            this.label19.TabIndex = 6;
            this.label19.Text = "Фиксированный FPS";
            global::System.Windows.Forms.NumericUpDown numericUpDown19 = this.numericAnimSmooth;
            int[] array19 = new int[4];
            array19[0] = 10;
            numericUpDown19.Increment = new decimal(array19);
            this.numericAnimSmooth.Location = new global::System.Drawing.Point(275, 84);
            global::System.Windows.Forms.NumericUpDown numericUpDown20 = this.numericAnimSmooth;
            int[] array20 = new int[4];
            array20[0] = 10000;
            numericUpDown20.Maximum = new decimal(array20);
            this.numericAnimSmooth.Name = "numericAnimSmooth";
            this.numericAnimSmooth.Size = new global::System.Drawing.Size(60, 22);
            this.numericAnimSmooth.TabIndex = 5;
            this.label18.AutoSize = true;
            this.label18.Location = new global::System.Drawing.Point(6, 91);
            this.label18.Name = "label18";
            this.label18.Size = new global::System.Drawing.Size(214, 16);
            this.label18.TabIndex = 4;
            this.label18.Text = "Сглаживание 3D-переходов";
            this.numeric3DFPS.Location = new global::System.Drawing.Point(289, 57);
            global::System.Windows.Forms.NumericUpDown numericUpDown21 = this.numeric3DFPS;
            int[] array21 = new int[4];
            array21[0] = 1000;
            numericUpDown21.Maximum = new decimal(array21);
            this.numeric3DFPS.Name = "numeric3DFPS";
            this.numeric3DFPS.Size = new global::System.Drawing.Size(47, 22);
            this.numeric3DFPS.TabIndex = 3;
            global::System.Windows.Forms.NumericUpDown numericUpDown22 = this.numeric3DFPS;
            int[] array22 = new int[4];
            array22[0] = 10;
            numericUpDown22.Value = new decimal(array22);
            this.label17.AutoSize = true;
            this.label17.Location = new global::System.Drawing.Point(6, 65);
            this.label17.Name = "label17";
            this.label17.Size = new global::System.Drawing.Size(60, 16);
            this.label17.TabIndex = 2;
            this.label17.Text = "3D FPS";
            this.cmb_MultiSampling.DropDownStyle = global::System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.cmb_MultiSampling.FormattingEnabled = true;
            this.cmb_MultiSampling.Items.AddRange(new object[]
            {
                "Auto",
                "Disable",
                "NonMaskable",
                "2x",
                "3x",
                "4x",
                "5x",
                "6x",
                "7x",
                "8x",
                "9x",
                "10",
                "11x",
                "12x",
                "13x",
                "14x",
                "15x",
                "16x"
            });
            this.cmb_MultiSampling.Location = new global::System.Drawing.Point(217, 27);
            this.cmb_MultiSampling.Name = "cmb_MultiSampling";
            this.cmb_MultiSampling.Size = new global::System.Drawing.Size(119, 24);
            this.cmb_MultiSampling.TabIndex = 1;
            this.cmb_MultiSampling.SelectedIndexChanged += new global::System.EventHandler(this.cmb_MultiSampling_SelectedIndexChanged);
            this.label16.AutoSize = true;
            this.label16.Location = new global::System.Drawing.Point(6, 35);
            this.label16.Name = "label16";
            this.label16.Size = new global::System.Drawing.Size(156, 16);
            this.label16.TabIndex = 0;
            this.label16.Text = "Мультисемплинг 3D";
            this.label16.Click += new global::System.EventHandler(this.label16_Click);
            this.groupBox13.Controls.Add(this.numericLight);
            this.groupBox13.Controls.Add(this.label15);
            this.groupBox13.Controls.Add(this.ch_AlwaysOnTop);
            this.groupBox13.Controls.Add(this.ch_VSync);
            this.groupBox13.Controls.Add(this.ch_FullScreen);
            this.groupBox13.Font = new global::System.Drawing.Font("Microsoft Sans Serif", 9.75f, global::System.Drawing.FontStyle.Bold, global::System.Drawing.GraphicsUnit.Point, 204);
            this.groupBox13.Location = new global::System.Drawing.Point(320, 13);
            this.groupBox13.Name = "groupBox13";
            this.groupBox13.Size = new global::System.Drawing.Size(299, 134);
            this.groupBox13.TabIndex = 2;
            this.groupBox13.TabStop = false;
            this.groupBox13.Text = "Другое";
            this.numericLight.Location = new global::System.Drawing.Point(230, 101);
            global::System.Windows.Forms.NumericUpDown numericUpDown23 = this.numericLight;
            int[] array23 = new int[4];
            array23[0] = 1;
            numericUpDown23.Minimum = new decimal(array23);
            this.numericLight.Name = "numericLight";
            this.numericLight.Size = new global::System.Drawing.Size(53, 22);
            this.numericLight.TabIndex = 4;
            global::System.Windows.Forms.NumericUpDown numericUpDown24 = this.numericLight;
            int[] array24 = new int[4];
            array24[0] = 30;
            numericUpDown24.Value = new decimal(array24);
            this.label15.AutoSize = true;
            this.label15.Location = new global::System.Drawing.Point(10, 107);
            this.label15.Name = "label15";
            this.label15.Size = new global::System.Drawing.Size(69, 16);
            this.label15.TabIndex = 3;
            this.label15.Text = "Яркость";
            this.ch_AlwaysOnTop.AutoSize = true;
            this.ch_AlwaysOnTop.Location = new global::System.Drawing.Point(13, 76);
            this.ch_AlwaysOnTop.Name = "ch_AlwaysOnTop";
            this.ch_AlwaysOnTop.Size = new global::System.Drawing.Size(157, 20);
            this.ch_AlwaysOnTop.TabIndex = 2;
            this.ch_AlwaysOnTop.Text = "Поверх всех окон";
            this.ch_AlwaysOnTop.UseVisualStyleBackColor = true;
            this.ch_AlwaysOnTop.CheckedChanged += new global::System.EventHandler(this.ch_AlwaysOnTop_CheckedChanged);
            this.ch_VSync.AutoSize = true;
            this.ch_VSync.Location = new global::System.Drawing.Point(13, 50);
            this.ch_VSync.Name = "ch_VSync";
            this.ch_VSync.Size = new global::System.Drawing.Size(249, 20);
            this.ch_VSync.TabIndex = 1;
            this.ch_VSync.Text = "Вертикальная синхронизация";
            this.ch_VSync.UseVisualStyleBackColor = true;
            this.ch_VSync.CheckedChanged += new global::System.EventHandler(this.ch_VSync_CheckedChanged);
            this.ch_FullScreen.AutoSize = true;
            this.ch_FullScreen.Location = new global::System.Drawing.Point(13, 24);
            this.ch_FullScreen.Name = "ch_FullScreen";
            this.ch_FullScreen.Size = new global::System.Drawing.Size(197, 20);
            this.ch_FullScreen.TabIndex = 0;
            this.ch_FullScreen.Text = "Полноэкранный режим";
            this.ch_FullScreen.UseVisualStyleBackColor = true;
            this.ch_FullScreen.CheckedChanged += new global::System.EventHandler(this.ch_FullScreen_CheckedChanged);
            this.groupBox12.Controls.Add(this.cmb_Resolutions);
            this.groupBox12.Font = new global::System.Drawing.Font("Microsoft Sans Serif", 9.75f, global::System.Drawing.FontStyle.Bold, global::System.Drawing.GraphicsUnit.Point, 204);
            this.groupBox12.Location = new global::System.Drawing.Point(10, 13);
            this.groupBox12.Name = "groupBox12";
            this.groupBox12.Size = new global::System.Drawing.Size(287, 70);
            this.groupBox12.TabIndex = 1;
            this.groupBox12.TabStop = false;
            this.groupBox12.Text = "Разрешение";
            this.groupBox12.Enter += new global::System.EventHandler(this.groupBox12_Enter);
            this.cmb_Resolutions.DropDownStyle = global::System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.cmb_Resolutions.FormattingEnabled = true;
            this.cmb_Resolutions.Items.AddRange(new object[]
            {
                "800x600",
                "1024x600",
                "1024x768",
                "1280x720",
                "1280x800",
                "1280x960",
                "1280x1024",
                "1366x768",
                "1440x900",
                "1680x1050",
                "1920x1080"
            });
            this.cmb_Resolutions.Location = new global::System.Drawing.Point(6, 24);
            this.cmb_Resolutions.Name = "cmb_Resolutions";
            this.cmb_Resolutions.Size = new global::System.Drawing.Size(261, 24);
            this.cmb_Resolutions.TabIndex = 1;
            this.cmb_Resolutions.SelectedIndexChanged += new global::System.EventHandler(this.cmb_Resolutions_SelectedIndexChanged);
            this.panelPage5.Controls.Add(this.groupBox15);
            this.panelPage5.Controls.Add(this.groupBox11);
            this.panelPage5.Location = new global::System.Drawing.Point(4, 22);
            this.panelPage5.Name = "tabPage5";
            this.panelPage5.Size = new global::System.Drawing.Size(634, 326);
            this.panelPage5.TabIndex = 4;
            this.panelPage5.Text = "Звук";
            this.groupBox15.Controls.Add(this.musicScroll);
            this.groupBox15.Font = new global::System.Drawing.Font("Microsoft Sans Serif", 9.75f, global::System.Drawing.FontStyle.Bold, global::System.Drawing.GraphicsUnit.Point, 204);
            this.groupBox15.Location = new global::System.Drawing.Point(17, 171);
            this.groupBox15.Name = "groupBox15";
            this.groupBox15.Size = new global::System.Drawing.Size(594, 62);
            this.groupBox15.TabIndex = 3;
            this.groupBox15.TabStop = false;
            this.groupBox15.Text = "Громкость музыки";
            this.musicScroll.LargeChange = 1;
            this.musicScroll.Location = new global::System.Drawing.Point(7, 27);
            this.musicScroll.Name = "musicScroll";
            this.musicScroll.Size = new global::System.Drawing.Size(573, 17);
            this.musicScroll.TabIndex = 1;
            this.musicScroll.Scroll += new global::System.Windows.Forms.ScrollEventHandler(this.musicScroll_Scroll);
            this.groupBox11.Controls.Add(this.soundScroll);
            this.groupBox11.Font = new global::System.Drawing.Font("Microsoft Sans Serif", 9.75f, global::System.Drawing.FontStyle.Bold, global::System.Drawing.GraphicsUnit.Point, 204);
            this.groupBox11.Location = new global::System.Drawing.Point(17, 86);
            this.groupBox11.Name = "groupBox11";
            this.groupBox11.Size = new global::System.Drawing.Size(594, 62);
            this.groupBox11.TabIndex = 2;
            this.groupBox11.TabStop = false;
            this.groupBox11.Text = "Громкость звука";
            this.soundScroll.LargeChange = 1;
            this.soundScroll.Location = new global::System.Drawing.Point(7, 27);
            this.soundScroll.Name = "soundScroll";
            this.soundScroll.Size = new global::System.Drawing.Size(573, 17);
            this.soundScroll.TabIndex = 0;
            this.soundScroll.Scroll += new global::System.Windows.Forms.ScrollEventHandler(this.soundScroll_Scroll);
            this.btn_Save.Font = new global::System.Drawing.Font("Microsoft Sans Serif", 9.75f, global::System.Drawing.FontStyle.Bold, global::System.Drawing.GraphicsUnit.Point, 204);
            this.btn_Save.Location = new global::System.Drawing.Point(419, 390);
            this.btn_Save.Name = "btn_Save";
            this.btn_Save.Size = new global::System.Drawing.Size(225, 36);
            this.btn_Save.TabIndex = 1;
            this.btn_Save.Text = "Сохранить";
            this.btn_Save.FlatStyle = global::System.Windows.Forms.FlatStyle.Flat;
            this.btn_Save.BackColor = global::System.Drawing.Color.FromArgb(60, 60, 70);
            this.btn_Save.ForeColor = global::System.Drawing.Color.LightGreen;
            this.btn_Save.Click += new global::System.EventHandler(this.btn_Save_Click);
            base.Controls.Add(this.btn_Save);
            base.Load += new global::System.EventHandler(this.ConfiguratorModule_Load);
            this.panelPage1.ResumeLayout(false);
            this.groupBox6.ResumeLayout(false);
            this.groupBox6.PerformLayout();
            this.groupBox5.ResumeLayout(false);
            this.groupBox5.PerformLayout();
            ((global::System.ComponentModel.ISupportInitialize)this.numericScrollStep).EndInit();
            ((global::System.ComponentModel.ISupportInitialize)this.numericScrollDelay).EndInit();
            this.groupBox4.ResumeLayout(false);
            this.groupBox4.PerformLayout();
            this.groupBox3.ResumeLayout(false);
            this.groupBox3.PerformLayout();
            this.groupBox2.ResumeLayout(false);
            this.groupBox2.PerformLayout();
            this.groupBox1.ResumeLayout(false);
            this.groupBox1.PerformLayout();
            ((global::System.ComponentModel.ISupportInitialize)this.intr_prev).EndInit();
            this.panelPage2.ResumeLayout(false);
            this.groupBox8.ResumeLayout(false);
            this.groupBox8.PerformLayout();
            ((global::System.ComponentModel.ISupportInitialize)this.numericDmgDelay).EndInit();
            ((global::System.ComponentModel.ISupportInitialize)this.numericTxtDelay).EndInit();
            this.groupBox7.ResumeLayout(false);
            this.groupBox7.PerformLayout();
            this.panelPage3.ResumeLayout(false);
            this.groupBox10.ResumeLayout(false);
            this.groupBox10.PerformLayout();
            ((global::System.ComponentModel.ISupportInitialize)this.numericProxyPort).EndInit();
            this.groupBox9.ResumeLayout(false);
            this.groupBox9.PerformLayout();
            ((global::System.ComponentModel.ISupportInitialize)this.numericPort).EndInit();
            this.panelPage4.ResumeLayout(false);
            this.groupBox14.ResumeLayout(false);
            this.groupBox14.PerformLayout();
            ((global::System.ComponentModel.ISupportInitialize)this.numericFlushValue).EndInit();
            ((global::System.ComponentModel.ISupportInitialize)this.numericTextureSize).EndInit();
            ((global::System.ComponentModel.ISupportInitialize)this.numericFixedFPS).EndInit();
            ((global::System.ComponentModel.ISupportInitialize)this.numericAnimSmooth).EndInit();
            ((global::System.ComponentModel.ISupportInitialize)this.numeric3DFPS).EndInit();
            this.groupBox13.ResumeLayout(false);
            this.groupBox13.PerformLayout();
            ((global::System.ComponentModel.ISupportInitialize)this.numericLight).EndInit();
            this.groupBox12.ResumeLayout(false);
            this.panelPage5.ResumeLayout(false);
            this.groupBox15.ResumeLayout(false);
            this.groupBox11.ResumeLayout(false);
            base.ResumeLayout(false);
        }

        private global::System.ComponentModel.IContainer components = null;

        private global::System.Windows.Forms.Panel panelPage1;
        private global::System.Windows.Forms.Panel panelPage2;
        private global::System.Windows.Forms.ComboBox interfaces;
        private global::System.Windows.Forms.TextBox intr_desc;
        private global::System.Windows.Forms.GroupBox groupBox1;
        private global::System.Windows.Forms.PictureBox intr_prev;
        private global::System.Windows.Forms.GroupBox groupBox2;
        private global::System.Windows.Forms.RadioButton sw_Ukrainian;
        private global::System.Windows.Forms.RadioButton sw_Russian;
        private global::System.Windows.Forms.RadioButton sw_English;
        private global::System.Windows.Forms.GroupBox groupBox3;
        private global::System.Windows.Forms.RadioButton sw_Both;
        private global::System.Windows.Forms.RadioButton sw_Numbers;
        private global::System.Windows.Forms.RadioButton sw_Lines;
        private global::System.Windows.Forms.GroupBox groupBox4;
        private global::System.Windows.Forms.CheckBox ch_Flash;
        private global::System.Windows.Forms.CheckBox ch_Beep;
        private global::System.Windows.Forms.CheckBox ch_Invert;
        private global::System.Windows.Forms.NumericUpDown numericScrollDelay;
        private global::System.Windows.Forms.Label label1;
        private global::System.Windows.Forms.Label label2;
        private global::System.Windows.Forms.NumericUpDown numericScrollStep;
        private global::System.Windows.Forms.GroupBox groupBox6;
        private global::System.Windows.Forms.RadioButton sw_AltShift;
        private global::System.Windows.Forms.RadioButton sw_CtrlShift;
        private global::System.Windows.Forms.GroupBox groupBox5;
        private global::System.Windows.Forms.NumericUpDown numericDmgDelay;
        private global::System.Windows.Forms.Label label4;
        private global::System.Windows.Forms.NumericUpDown numericTxtDelay;
        private global::System.Windows.Forms.Label label3;
        private global::System.Windows.Forms.CheckBox ch_AlwaysRun;
        private global::System.Windows.Forms.GroupBox groupBox7;
        private global::System.Windows.Forms.RadioButton sw_Short;
        private global::System.Windows.Forms.RadioButton sw_Full;
        private global::System.Windows.Forms.GroupBox groupBox8;
        private global::System.Windows.Forms.Panel panelPage3;
        private global::System.Windows.Forms.GroupBox groupBox9;
        private global::System.Windows.Forms.ComboBox HostList;
        private global::System.Windows.Forms.GroupBox groupBox10;
        private global::System.Windows.Forms.Label label8;
        private global::System.Windows.Forms.Label label7;
        private global::System.Windows.Forms.TextBox txtProxyHost;
        private global::System.Windows.Forms.RadioButton sw_HTTP;
        private global::System.Windows.Forms.RadioButton sw_Socks5;
        private global::System.Windows.Forms.RadioButton sw_Socks4;
        private global::System.Windows.Forms.RadioButton sw_NoHost;
        private global::System.Windows.Forms.Label label6;
        private global::System.Windows.Forms.NumericUpDown numericPort;
        private global::System.Windows.Forms.Label label5;
        private global::System.Windows.Forms.TextBox txtProxyUser;
        private global::System.Windows.Forms.Label label10;
        private global::System.Windows.Forms.Label label9;
        private global::System.Windows.Forms.NumericUpDown numericProxyPort;
        private global::System.Windows.Forms.TextBox txtProxyPass;
        private global::System.Windows.Forms.Label label11;
        private global::System.Windows.Forms.Panel panelPage4;
        private global::System.Windows.Forms.GroupBox groupBox12;
        private global::System.Windows.Forms.ComboBox cmb_Resolutions;
        private global::System.Windows.Forms.GroupBox groupBox13;
        private global::System.Windows.Forms.NumericUpDown numericLight;
        private global::System.Windows.Forms.Label label15;
        private global::System.Windows.Forms.CheckBox ch_AlwaysOnTop;
        private global::System.Windows.Forms.CheckBox ch_VSync;
        private global::System.Windows.Forms.CheckBox ch_FullScreen;
        private global::System.Windows.Forms.GroupBox groupBox14;
        private global::System.Windows.Forms.ComboBox cmb_MultiSampling;
        private global::System.Windows.Forms.Label label16;
        private global::System.Windows.Forms.NumericUpDown numericFixedFPS;
        private global::System.Windows.Forms.Label label19;
        private global::System.Windows.Forms.NumericUpDown numericAnimSmooth;
        private global::System.Windows.Forms.Label label18;
        private global::System.Windows.Forms.NumericUpDown numeric3DFPS;
        private global::System.Windows.Forms.Label label17;
        private global::System.Windows.Forms.NumericUpDown numericTextureSize;
        private global::System.Windows.Forms.Label label21;
        private global::System.Windows.Forms.Label label20;
        private global::System.Windows.Forms.NumericUpDown numericFlushValue;
        private global::ClassicPipBoy.TabSelectorButton btn_Save;
        private global::System.Windows.Forms.RadioButton sw_RCtrl;
        private global::System.Windows.Forms.Panel panelPage5;
        private global::System.Windows.Forms.HScrollBar soundScroll;
        private global::System.Windows.Forms.GroupBox groupBox15;
        private global::System.Windows.Forms.GroupBox groupBox11;
        private global::System.Windows.Forms.HScrollBar musicScroll;
    }
}

namespace FOnlineModder
{
    public partial class ConfiguratorModule : ClassicPipBoy.PipBoyModule
    {
        public ConfiguratorModule()
        {
            this.InitializeComponent();
            this.InitializeConfiguratorModule();
            global::ClassicPipBoy.RetroHelper.ApplyDarkInputTheme(this);
        }

        private void ConfiguratorModule_Load(object sender, EventArgs e)
        {
            if (File.Exists(GetPath("Fonline.cfg")))
            {
                StreamReader streamReader = File.OpenText(GetPath("Fonline.cfg"));
                string text;
                while ((text = streamReader.ReadLine()) != null)
                {
                    text = text.Replace(" ", string.Empty);
                    int num = text.LastIndexOf("=");
                    if (num != -1)
                    {
                        if (text.StartsWith("RemoteHost") && text.Length > num + 1)
                        {
                            this.HostList.Items.Add(text.Substring(num + 1));
                            if (text.LastIndexOf("_") != -1)
                            {
                                continue;
                            }
                            this.HostList.SelectedIndex = this.HostList.Items.Count - 1;
                        }
                        this.Settings[text.Substring(0, num)] = (text.Length == num + 1) ? "" : text.Substring(num + 1);
                    }
                }
                streamReader.Close();
            }
            if (string.IsNullOrEmpty(this.HostList.Text))
            {
                this.HostList.Text = "localhost";
            }
            DirectoryInfo directoryInfo = new DirectoryInfo(GetPath("data/art/intrface/configs"));
            if (directoryInfo.Exists)
            {
                string b = "none";
                if (File.Exists(GetPath("data/art/intrface/default.ini")))
                {
                    b = this.GetCheckSum(GetPath("data/art/intrface/default.ini"));
                }
                this.interfaces.BeginUpdate();
                foreach (FileInfo fileInfo in directoryInfo.GetFiles())
                {
                    if (!(fileInfo.Extension != ".ini"))
                    {
                        string text2 = fileInfo.Name;
                        text2 = text2.Substring(0, text2.LastIndexOf(".ini")).Replace("_", " ");
                        this.interfaces.Items.Add(text2);
                        if (this.GetCheckSum(fileInfo.FullName) == b)
                        {
                            this.interfaces.SelectedIndex = this.interfaces.Items.Count - 1;
                        }
                    }
                }
                this.interfaces.EndUpdate();
            }
            string text3 = "russ";
            if (!this.Settings.TryGetValue("Language", out text3))
            {
                this.Settings["Language"] = "russ";
            }
            string a;
            if ((a = text3) != null)
            {
                if (a == "russ")
                {
                    this.sw_Russian.Checked = true;
                    goto IL_2B2;
                }
                if (a == "engl")
                {
                    this.sw_English.Checked = true;
                    goto IL_2B2;
                }
                if (a == "ukra")
                {
                    this.sw_Ukrainian.Checked = true;
                    goto IL_2B2;
                }
            }
            this.sw_Russian.Checked = true;
            this.Settings["Language"] = "russ";
            IL_2B2:
            if (!this.Settings.TryGetValue("IndicatorType", out text3))
            {
                this.Settings["IndicatorType"] = "2";
            }
            string a2;
            if ((a2 = text3) != null)
            {
                if (a2 == "0")
                {
                    this.sw_Lines.Checked = true;
                    goto IL_344;
                }
                if (a2 == "1")
                {
                    this.sw_Numbers.Checked = true;
                    goto IL_344;
                }
                if (a2 == "2")
                {
                    this.sw_Both.Checked = true;
                    goto IL_344;
                }
            }
            this.sw_Both.Checked = true;
            IL_344:
            if (!this.Settings.TryGetValue("WinNotify", out text3))
            {
                this.Settings["WinNotify"] = "True";
                text3 = "True";
            }
            this.ch_Flash.Checked = (text3 == "True");
            if (!this.Settings.TryGetValue("SoundNotify", out text3))
            {
                this.Settings["SoundNotify"] = "True";
                text3 = "True";
            }
            this.ch_Beep.Checked = (text3 == "True");
            if (!this.Settings.TryGetValue("LangChange", out text3))
            {
                this.Settings["LangChange"] = "0";
            }
            else if (text3 == "1")
            {
                this.sw_AltShift.Checked = true;
            }
            else if (text3 == "2")
            {
                this.sw_RCtrl.Checked = true;
            }
            else
            {
                this.sw_CtrlShift.Checked = true;
            }
            if (!this.Settings.TryGetValue("InvertMessBox", out text3))
            {
                this.Settings["InvertMessBox"] = "False";
            }
            this.ch_Invert.Checked = (text3 == "True");
            int num2 = 10;
            if (!this.Settings.TryGetValue("ScrollDelay", out text3))
            {
                this.Settings["ScrollDelay"] = "10";
            }
            else
            {
                int.TryParse(text3, out num2);
            }
            this.numericScrollDelay.Value = num2;
            num2 = 10;
            if (!this.Settings.TryGetValue("ScrollStep", out text3))
            {
                this.Settings["ScrollStep"] = "10";
            }
            else
            {
                int.TryParse(text3, out num2);
            }
            this.numericScrollStep.Value = num2;
            if (!this.Settings.TryGetValue("AlwaysRun", out text3))
            {
                this.Settings["AlwaysRun"] = "True";
                text3 = "True";
            }
            this.ch_AlwaysRun.Checked = (text3 == "True");
            num2 = 100;
            if (!this.Settings.TryGetValue("SoundVolume", out text3))
            {
                this.Settings["SoundVolume"] = "100";
            }
            else
            {
                int.TryParse(text3, out num2);
            }
            this.soundScroll.Value = num2;
            this.tips[0] = new ToolTip();
            this.tips[0].SetToolTip(this.soundScroll, num2.ToString());
            num2 = 100;
            if (!this.Settings.TryGetValue("MusicVolume", out text3))
            {
                this.Settings["MusicVolume"] = "100";
            }
            else
            {
                int.TryParse(text3, out num2);
            }
            this.musicScroll.Value = num2;
            this.tips[1] = new ToolTip();
            this.tips[1].SetToolTip(this.musicScroll, num2.ToString());
            num2 = 3000;
            if (!this.Settings.TryGetValue("TextDelay", out text3))
            {
                this.Settings["TextDelay"] = "3000";
            }
            else
            {
                int.TryParse(text3, out num2);
            }
            this.numericTxtDelay.Value = num2;
            num2 = 2000;
            if (!this.Settings.TryGetValue("DamageHitDelay", out text3))
            {
                this.Settings["DamageHitDelay"] = "2000";
            }
            else
            {
                int.TryParse(text3, out num2);
            }
            this.numericDmgDelay.Value = num2;
            if (!this.Settings.TryGetValue("CombatMessagesType", out text3))
            {
                this.Settings["CombatMessagesType"] = "0";
            }
            if (text3 == "1")
            {
                this.sw_Short.Checked = true;
            }
            else
            {
                this.sw_Full.Checked = true;
            }
            num2 = 800;
            int num3 = 600;
            if (!this.Settings.TryGetValue("ScreenWidth", out text3))
            {
                this.Settings["ScreenWidth"] = "800";
            }
            else
            {
                int.TryParse(text3, out num2);
            }
            if (!this.Settings.TryGetValue("ScreenHeight", out text3))
            {
                this.Settings["ScreenHeight"] = "600";
            }
            else
            {
                int.TryParse(text3, out num3);
            }
            this.cmb_Resolutions.SelectedIndex = 0;
            for (int j = 0; j < this.cmb_Resolutions.Items.Count; j++)
            {
                string[] array = this.cmb_Resolutions.Items[j].ToString().Split(new char[]
                {
                    'x'
                });
                if (num2.ToString() == array[0] && num3.ToString() == array[1].ToString())
                {
                    this.cmb_Resolutions.SelectedIndex = j;
                    break;
                }
            }
            num2 = 4000;
            if (!this.Settings.TryGetValue("RemotePort", out text3))
            {
                this.Settings["RemotePort"] = "4000";
            }
            else
            {
                int.TryParse(text3, out num2);
            }
            this.numericPort.Value = num2;
            if (!this.Settings.TryGetValue("ProxyType", out text3))
            {
                this.Settings["ProxyType"] = "0";
            }
            string a3;
            if ((a3 = text3) != null)
            {
                if (a3 == "1")
                {
                    this.sw_Socks4.Checked = true;
                    goto IL_90E;
                }
                if (a3 == "2")
                {
                    this.sw_Socks5.Checked = true;
                    goto IL_90E;
                }
                if (a3 == "3")
                {
                    this.sw_HTTP.Checked = true;
                    goto IL_90E;
                }
            }
            this.sw_NoHost.Checked = true;
            IL_90E:
            if (!this.Settings.TryGetValue("ProxyHost", out text3))
            {
                this.Settings["ProxyHost"] = "";
            }
            this.txtProxyHost.Text = text3;
            num2 = 1080;
            if (!this.Settings.TryGetValue("ProxyPort", out text3))
            {
                this.Settings["ProxyPort"] = "1080";
            }
            else
            {
                int.TryParse(text3, out num2);
            }
            this.numericProxyPort.Value = num2;
            if (!this.Settings.TryGetValue("ProxyUser", out text3))
            {
                this.Settings["ProxyUser"] = "";
            }
            this.txtProxyUser.Text = text3;
            if (!this.Settings.TryGetValue("ProxyPass", out text3))
            {
                this.Settings["ProxyPass"] = "";
            }
            this.txtProxyPass.Text = text3;
            if (!this.Settings.TryGetValue("FullScreen", out text3))
            {
                this.Settings["FullScreen"] = "False";
            }
            this.ch_FullScreen.Checked = (text3 == "True");
            if (!this.Settings.TryGetValue("VSync", out text3))
            {
                this.Settings["VSync"] = "False";
            }
            this.ch_VSync.Checked = (text3 == "True");
            if (!this.Settings.TryGetValue("AlwaysOnTop", out text3))
            {
                this.Settings["AlwaysOnTop"] = "False";
            }
            this.ch_AlwaysOnTop.Checked = (text3 == "True");
            num2 = 0;
            if (!this.Settings.TryGetValue("Multisampling", out text3))
            {
                this.Settings["Multisampling"] = "0";
            }
            else
            {
                int.TryParse(text3, out num2);
            }
            this.cmb_MultiSampling.SelectedIndex = ((num2 + 1 < this.cmb_MultiSampling.Items.Count) ? (num2 + 1) : 1);
            num2 = 20;
            if (!this.Settings.TryGetValue("Light", out text3))
            {
                this.Settings["Light"] = "20";
            }
            else
            {
                int.TryParse(text3, out num2);
            }
            this.numericLight.Value = num2;
            num2 = 0;
            if (!this.Settings.TryGetValue("Animation3dFPS", out text3))
            {
                this.Settings["Animation3dFPS"] = "0";
            }
            else
            {
                int.TryParse(text3, out num2);
            }
            this.numeric3DFPS.Value = num2;
            num2 = 0;
            if (!this.Settings.TryGetValue("Animation3dSmoothTime", out text3))
            {
                this.Settings["Animation3dSmoothTime"] = "0";
            }
            else
            {
                int.TryParse(text3, out num2);
            }
            this.numericAnimSmooth.Value = num2;
            num2 = 0;
            if (!this.Settings.TryGetValue("FixedFPS", out text3))
            {
                this.Settings["FixedFPS"] = "0";
            }
            else
            {
                int.TryParse(text3, out num2);
            }
            this.numericFixedFPS.Value = num2;
            num2 = 100;
            if (!this.Settings.TryGetValue("FlushValue", out text3))
            {
                this.Settings["FlushValue"] = "100";
            }
            else
            {
                int.TryParse(text3, out num2);
            }
            this.numericFlushValue.Value = num2;
            num2 = 1024;
            if (!this.Settings.TryGetValue("BaseTexture", out text3))
            {
                this.Settings["BaseTexture"] = "1024";
            }
            else
            {
                int.TryParse(text3, out num2);
            }
            this.numericTextureSize.Value = num2;
            this.numericTextureSize.ValueChanged += this.numericTextureSize_ValueChanged;
        }

        private void panelPage1_Click(object sender, EventArgs e)
        {
        }

        private void interfaces_SelectedIndexChanged(object sender, EventArgs e)
        {
            string str = GetPath("data/art/intrface/configs") + "/" + this.interfaces.SelectedItem.ToString().Replace(" ", "_");
            if (File.Exists(str + ".txt"))
            {
                StreamReader streamReader = File.OpenText(str + ".txt");
                this.intr_desc.Text = streamReader.ReadToEnd();
                streamReader.Close();
            }
            if (File.Exists(str + ".png"))
            {
                this.intr_prev.Image = Image.FromFile(str + ".png");
            }
        }

        private void sw_Russian_CheckedChanged(object sender, EventArgs e)
        {
            if (this.sw_Russian.Checked)
            {
                this.Settings["Language"] = "russ";
            }
            this.ApplyLocalization("russ");
        }

        private void sw_Ukrainian_CheckedChanged(object sender, EventArgs e)
        {
            if (this.sw_Ukrainian.Checked)
            {
                this.Settings["Language"] = "ukra";
            }
            this.ApplyLocalization("ukra");
        }

        private void sw_English_CheckedChanged(object sender, EventArgs e)
        {
            if (this.sw_English.Checked)
            {
                this.Settings["Language"] = "engl";
            }
            this.ApplyLocalization("engl");
        }

        public string GetCheckSum(string file)
        {
            FileStream fileStream = File.OpenRead(file);
            if (fileStream != null)
            {
                SHA256Managed sha256Managed = new SHA256Managed();
                byte[] value = sha256Managed.ComputeHash(fileStream);
                fileStream.Close();
                return BitConverter.ToString(value).Replace("-", string.Empty);
            }
            return "";
        }

        private void ch_Beep_CheckedChanged(object sender, EventArgs e)
        {
            this.Settings["SoundNotify"] = (this.ch_Beep.Checked ? "True" : "False");
        }

        private void label2_Click(object sender, EventArgs e)
        {
        }

        private void sw_Both_CheckedChanged(object sender, EventArgs e)
        {
            if (this.sw_Both.Checked)
            {
                this.Settings["IndicatorType"] = "2";
            }
        }

        private void comboBox1_SelectedIndexChanged(object sender, EventArgs e)
        {
        }

        private void label10_Click(object sender, EventArgs e)
        {
        }

        private void txtProxyPass_TextChanged(object sender, EventArgs e)
        {
        }

        private void groupBox12_Enter(object sender, EventArgs e)
        {
        }

        private void cmb_Resolutions_SelectedIndexChanged(object sender, EventArgs e)
        {
            this.cmb_Resolutions.SelectedItem.ToString().Split(new char[]
            {
                'x'
            });
        }

        public void ApplyLocalization(string key)
        {
            if (key != null)
            {
                if (key == "engl")
                {
                    this.groupBox1.Text = "Interface";
                    this.groupBox3.Text = "Deterioration/ammo indicator";
                    this.sw_Lines.Text = "Lines";
                    this.sw_Numbers.Text = "Numbers";
                    this.sw_Both.Text = "Both";
                    this.groupBox4.Text = "Notifications in inactive window";
                    this.ch_Beep.Text = "Sound";
                    this.ch_Flash.Text = "Flashing";
                    this.groupBox6.Text = "Keyboard layout switch";
                    this.ch_Invert.Text = "Invert text in message box";
                    this.groupBox5.Text = (this.groupBox8.Text = (this.groupBox12.Text = "Others"));
                    this.label1.Text = "Scrolling delay";
                    this.label2.Text = "Scrolling step";
                    this.groupBox7.Text = "Combat messages";
                    this.sw_Full.Text = "Full";
                    this.sw_Short.Text = "Short";
                    this.label3.Text = "Text delay (ms)";
                    this.label4.Text = "Damage indicator delay (ms)";
                    this.groupBox9.Text = "Game server";
                    this.label5.Text = (this.label8.Text = "Host");
                    this.label6.Text = (this.label9.Text = "Port");
                    this.groupBox10.Text = "Proxy";
                    this.label7.Text = "Type";
                    this.sw_NoHost.Text = "Disabled";
                    this.label10.Text = "Login";
                    this.label11.Text = "Password";
                    this.groupBox12.Text = "Screen resolution";
                    this.groupBox13.Text = "Other";
                    this.ch_FullScreen.Text = "Fullscreen mode";
                    this.ch_VSync.Text = "Vertical synchronization";
                    this.ch_AlwaysOnTop.Text = "Always on top";
                    this.label15.Text = "Brightness";
                    this.groupBox14.Text = "Advanced";
                    this.label16.Text = "3D multisampling";
                    this.label18.Text = "Smooth 3D transition";
                    this.label19.Text = "Fixed FPS";
                    this.ch_AlwaysRun.Text = "Always run";
                    this.label20.Text = "Cached sprites";
                    this.label21.Text = "Texture size";
                    this.btn_Save.Text = "Save";
                    this.groupBox11.Text = "Sound Volume";
                    this.groupBox15.Text = "Music Volume";
                    return;
                }
                if (key == "ukra")
                {
                    this.groupBox1.Text = "Інтерфейс";
                    this.groupBox3.Text = "Індикатор набоїв i зносу";
                    this.sw_Lines.Text = "Лінії";
                    this.sw_Numbers.Text = "Цифри";
                    this.sw_Both.Text = "Обидва";
                    this.groupBox4.Text = "Сповіщення за неактивного вікна";
                    this.ch_Beep.Text = "Звук";
                    this.ch_Flash.Text = "Миготіння";
                    this.groupBox6.Text = "Зміна розкладки";
                    this.groupBox5.Text = (this.groupBox8.Text = (this.groupBox12.Text = "Інше"));
                    this.ch_Invert.Text = "Інвертування тексту у вікні повідомлень";
                    this.label1.Text = "Затримка скролінгу";
                    this.label2.Text = "Крок скролінгу";
                    this.groupBox7.Text = "Бойові повідомлення";
                    this.sw_Full.Text = "Повні";
                    this.sw_Short.Text = "Короткі";
                    this.label3.Text = "Час затримки тексту (мс)";
                    this.label4.Text = "Час индикації пошкоджень над головою (мс)";
                    this.groupBox9.Text = "Ігровой сервер";
                    this.label5.Text = (this.label8.Text = "Хост");
                    this.label6.Text = (this.label9.Text = "Порт");
                    this.groupBox10.Text = "Проксі";
                    this.label7.Text = "Тип";
                    this.sw_NoHost.Text = "Відключено";
                    this.label10.Text = "Логін";
                    this.label11.Text = "Пароль";
                    this.groupBox12.Text = "Роздільна здатність";
                    this.groupBox13.Text = "Iнше";
                    this.ch_FullScreen.Text = "Повноекранный режим";
                    this.ch_VSync.Text = "Вертикальна синхронізація";
                    this.ch_AlwaysOnTop.Text = "Поверх всіх вікон";
                    this.label15.Text = "Яскравість";
                    this.groupBox14.Text = "Додаткові";
                    this.label16.Text = "Мультисемплінг 3D";
                    this.label18.Text = "Згладжування 3D переходів";
                    this.label19.Text = "Фіксований FPS";
                    this.ch_AlwaysRun.Text = "Постійний біг";
                    this.label20.Text = "Кэшовані спрайти";
                    this.label21.Text = "Размір текстур";
                    this.btn_Save.Text = "Зберегти";
                    this.groupBox11.Text = "Гучність звуку";
                    this.groupBox15.Text = "Гучність музики";
                    return;
                }
            }
            this.groupBox1.Text = "Интерфейс";
            this.groupBox3.Text = "Индикатор патронов и износа";
            this.sw_Lines.Text = "Линии";
            this.sw_Numbers.Text = "Цифры";
            this.sw_Both.Text = "Оба";
            this.groupBox4.Text = "Извещения при неактивном окне";
            this.ch_Beep.Text = "Звук";
            this.ch_Flash.Text = "Мигание";
            this.groupBox6.Text = "Переключение раскладки";
            this.groupBox5.Text = (this.groupBox8.Text = (this.groupBox12.Text = "Другое"));
            this.ch_Invert.Text = "Инвертирование текста в окне сообщений";
            this.label1.Text = "Задержка скроллинга";
            this.label2.Text = "Шаг скроллинга";
            this.groupBox7.Text = "Боевые сообщения";
            this.sw_Full.Text = "Полные";
            this.sw_Short.Text = "Краткие";
            this.label3.Text = "Время задержки текста (мс)";
            this.label4.Text = "Время индикации повреждений над головой (мс)";
            this.groupBox9.Text = "Игровой сервер";
            this.label5.Text = (this.label8.Text = "Хост");
            this.label6.Text = (this.label9.Text = "Порт");
            this.groupBox10.Text = "Прокси";
            this.label7.Text = "Тип";
            this.sw_NoHost.Text = "Отключено";
            this.label10.Text = "Логин";
            this.label11.Text = "Пароль";
            this.groupBox13.Text = "Другое";
            this.groupBox12.Text = "Разрешение";
            this.ch_FullScreen.Text = "Полноэкранный режим";
            this.ch_VSync.Text = "Вертикальная синхронизация";
            this.ch_AlwaysOnTop.Text = "Поверх всех окон";
            this.label15.Text = "Яркость";
            this.groupBox14.Text = "Продвинутые";
            this.label16.Text = "Мультисэмплинг 3D";
            this.label18.Text = "Сглаживание 3D переходов";
            this.label19.Text = "Фиксированный FPS";
            this.ch_AlwaysRun.Text = "Постоянный бег";
            this.label20.Text = "Кэшируемые спрайты";
            this.label21.Text = "Размер текстур";
            this.btn_Save.Text = "Сохранить";
            this.btn_Save.FlatStyle = global::System.Windows.Forms.FlatStyle.Flat;
            this.btn_Save.BackColor = global::System.Drawing.Color.FromArgb(60, 60, 70);
            this.btn_Save.ForeColor = global::System.Drawing.Color.LightGreen;
            this.groupBox11.Text = "Громкость звука";
            this.groupBox15.Text = "Громкость музыки";
        }

        private void groupBox8_Enter(object sender, EventArgs e)
        {
        }

        private void numericTextureSize_ValueChanged(object sender, EventArgs e)
        {
            double num = Math.Log((double)this.numericTextureSize.Value) / Math.Log(2.0);
            num = ((Math.Round(num) < num) ? (Math.Round(num) + 1.0) : (Math.Round(num) - 1.0));
            decimal num2 = (decimal)Math.Pow(2.0, num);
            if (num2 > this.numericTextureSize.Maximum)
            {
                num2 = this.numericTextureSize.Maximum;
            }
            this.numericTextureSize.ValueChanged -= this.numericTextureSize_ValueChanged;
            this.numericTextureSize.Value = ((num2 > this.numericTextureSize.Minimum) ? num2 : this.numericTextureSize.Minimum);
            this.numericTextureSize.ValueChanged += this.numericTextureSize_ValueChanged;
        }

        private void sw_Lines_CheckedChanged(object sender, EventArgs e)
        {
            if (this.sw_Lines.Checked)
            {
                this.Settings["IndicatorType"] = "0";
            }
        }

        private void sw_Numbers_CheckedChanged(object sender, EventArgs e)
        {
            if (this.sw_Numbers.Checked)
            {
                this.Settings["IndicatorType"] = "1";
            }
        }

        private void ch_Flash_CheckedChanged(object sender, EventArgs e)
        {
            this.Settings["WinNotify"] = (this.ch_Flash.Checked ? "True" : "False");
        }

        private void sw_CtrlShift_CheckedChanged(object sender, EventArgs e)
        {
            if (this.sw_CtrlShift.Checked)
            {
                this.Settings["LangChange"] = "0";
            }
        }

        private void sw_AltShift_CheckedChanged(object sender, EventArgs e)
        {
            if (this.sw_AltShift.Checked)
            {
                this.Settings["LangChange"] = "1";
            }
        }

        private void ch_Invert_CheckedChanged(object sender, EventArgs e)
        {
            this.Settings["InvertMessBox"] = (this.ch_Invert.Checked ? "True" : "False");
        }

        private void sw_Full_CheckedChanged(object sender, EventArgs e)
        {
            if (this.sw_Full.Checked)
            {
                this.Settings["CombatMessagesType"] = "0";
            }
        }

        private void sw_Short_CheckedChanged(object sender, EventArgs e)
        {
            if (this.sw_Short.Checked)
            {
                this.Settings["CombatMessagesType"] = "1";
            }
        }

        private void ch_AlwaysRun_CheckedChanged(object sender, EventArgs e)
        {
            this.Settings["AlwaysRun"] = (this.ch_AlwaysRun.Checked ? "True" : "False");
        }

        private void ch_FullScreen_CheckedChanged(object sender, EventArgs e)
        {
            this.Settings["FullScreen"] = (this.ch_FullScreen.Checked ? "True" : "False");
        }

        private void ch_VSync_CheckedChanged(object sender, EventArgs e)
        {
            this.Settings["VSync"] = (this.ch_VSync.Checked ? "True" : "False");
        }

        private void ch_AlwaysOnTop_CheckedChanged(object sender, EventArgs e)
        {
            this.Settings["AlwaysOnTop"] = (this.ch_AlwaysOnTop.Checked ? "True" : "False");
        }

        private void label16_Click(object sender, EventArgs e)
        {
        }

        private void cmb_MultiSampling_SelectedIndexChanged(object sender, EventArgs e)
        {
            this.Settings["Multisampling"] = (this.cmb_MultiSampling.SelectedIndex - 1).ToString();
        }

        private void numericScrollDelay_ValueChanged(object sender, EventArgs e)
        {
        }

        private void sw_NoHost_CheckedChanged(object sender, EventArgs e)
        {
            if (this.sw_NoHost.Checked)
            {
                this.Settings["ProxyType"] = "0";
            }
        }

        private void sw_Socks4_CheckedChanged(object sender, EventArgs e)
        {
            if (this.sw_Socks4.Checked)
            {
                this.Settings["ProxyType"] = "1";
            }
        }

        private void sw_Socks5_CheckedChanged(object sender, EventArgs e)
        {
            if (this.sw_Socks5.Checked)
            {
                this.Settings["ProxyType"] = "2";
            }
        }

        private void sw_HTTP_CheckedChanged(object sender, EventArgs e)
        {
            if (this.sw_HTTP.Checked)
            {
                this.Settings["ProxyType"] = "3";
            }
        }

        private void sw_RCtrl_CheckedChanged(object sender, EventArgs e)
        {
            if (this.sw_RCtrl.Checked)
            {
                this.Settings["LangChange"] = "2";
            }
        }

        private void btn_Save_Click(object sender, EventArgs e)
        {
            int w = 800;
            int h = 600;
            string[] array = this.cmb_Resolutions.SelectedItem.ToString().Split(new char[]
            {
                'x'
            });
            int.TryParse(array[0], out w);
            int.TryParse(array[1], out h);
            if (this.Settings["FullScreen"] == "True" && !this.IsScreenModeSupported(w, h))
            {
                string a;
                string text;
                if ((a = this.Settings["Language"]) != null)
                {
                    if (a == "engl")
                    {
                        text = "The selected screen resolution is not supported by your display. Are you sure you want to continue?";
                        goto IL_BD;
                    }
                    if (a == "ukra")
                    {
                        text = "Обраний відеорежим не пітримується вашим монітором. Ви впевнені, що хочете продовжити?";
                        goto IL_BD;
                    }
                }
                text = "Выбранное разрешение не поддерживается вашим монитором. Вы уверены, что хотите продолжить?";
                IL_BD:
                DialogResult dialogResult = MessageBox.Show(text, "Warning!", MessageBoxButtons.YesNo, MessageBoxIcon.Exclamation);
                if (dialogResult == DialogResult.No)
                {
                    return;
                }
            }
            else if (this.Settings["FullScreen"] != "True" && this.IsOutOfScreen(w, h))
            {
                string a2;
                string text2;
                if ((a2 = this.Settings["Language"]) != null)
                {
                    if (a2 == "engl")
                    {
                        text2 = "Selected window size is beyond current screen resolution. Are you sure you want to continue?";
                        goto IL_14F;
                    }
                    if (a2 == "ukra")
                    {
                        text2 = "Обраний розмір вікна перевищуе розмір екрана. Ви впевнені, що хочете продовжити?";
                        goto IL_14F;
                    }
                }
                text2 = "Выбраный размер окна превышает разрешение экрана. Вы уверены, что хотите продолжить?";
                IL_14F:
                DialogResult dialogResult2 = MessageBox.Show(text2, "Warning!", MessageBoxButtons.YesNo, MessageBoxIcon.Exclamation);
                if (dialogResult2 == DialogResult.No)
                {
                    return;
                }
            }
            this.Settings["SoundVolume"] = this.soundScroll.Value.ToString();
            this.Settings["MusicVolume"] = this.musicScroll.Value.ToString();
            this.Settings["ScreenWidth"] = array[0];
            this.Settings["ScreenHeight"] = array[1];
            if (this.interfaces.SelectedItem != null)
            {
                string str = this.interfaces.SelectedItem.ToString().Replace(" ", "_");
                if (!File.Exists(GetPath("data/art/intrface/configs") + "/" + str + ".ini"))
                {
                    MessageBox.Show("Selected interface is missing or corrupted!", "Error!", MessageBoxButtons.OK, MessageBoxIcon.Hand);
                }
                else if (!File.Exists(GetPath("data/art/intrface/default.ini")) || this.GetCheckSum(GetPath("data/art/intrface/default.ini")) != this.GetCheckSum(GetPath("data/art/intrface/configs") + "/" + str + ".ini"))
                {
                    File.Copy(GetPath("data/art/intrface/configs") + "/" + str + ".ini", GetPath("data/art/intrface/default.ini"), true);
                    DirectoryInfo directoryInfo = new DirectoryInfo(GetPath("data/fonts") + "/" + str + "/");
                    if (directoryInfo.Exists)
                    {
                        foreach (FileInfo fileInfo in directoryInfo.GetFiles())
                        {
                            File.Copy(fileInfo.FullName, GetPath("data/fonts") + "/" + fileInfo.Name, true);
                        }
                    }
                }
            }
            this.Settings["RemoteHost"] = this.HostList.Text;
            this.Settings["ScrollDelay"] = this.numericScrollDelay.Value.ToString();
            this.Settings["ScrollStep"] = this.numericScrollStep.Value.ToString();
            this.Settings["TextDelay"] = this.numericTxtDelay.Value.ToString();
            this.Settings["DamageHitDelay"] = this.numericDmgDelay.Value.ToString();
            this.Settings["RemotePort"] = this.numericPort.Value.ToString();
            this.Settings["ProxyPort"] = this.numericProxyPort.Value.ToString();
            this.Settings["ProxyHost"] = this.txtProxyHost.Text;
            this.Settings["ProxyUser"] = this.txtProxyUser.Text;
            this.Settings["ProxyPass"] = this.txtProxyPass.Text;
            this.Settings["Light"] = this.numericLight.Value.ToString();
            this.Settings["Animation3dFPS"] = this.numeric3DFPS.Value.ToString();
            this.Settings["Animation3dSmoothTime"] = this.numericAnimSmooth.Value.ToString();
            this.Settings["FixedFPS"] = this.numericFixedFPS.Value.ToString();
            this.Settings["FlushValue"] = this.numericFlushValue.Value.ToString();
            this.Settings["BaseTexture"] = this.numericTextureSize.Value.ToString();
            StreamWriter streamWriter = File.CreateText(GetPath("Fonline.cfg"));
            streamWriter.WriteLine("[Game Options]");
            foreach (KeyValuePair<string, string> keyValuePair in this.Settings)
            {
                streamWriter.WriteLine(keyValuePair.Key + "=" + keyValuePair.Value);
            }
            int num = 0;
            foreach (object obj in this.HostList.Items)
            {
                string text3 = (string)obj;
                if (text3 != this.HostList.Text)
                {
                    streamWriter.WriteLine(string.Concat(new object[]
                    {
                        "RemoteHost_",
                        num,
                        "=",
                        text3
                    }));
                    num++;
                }
            }
            streamWriter.Close();
        }

        public bool IsScreenModeSupported(int w, int h)
        {
            User32.DEVMODE devmode = default(User32.DEVMODE);
            int num = 0;
            while (User32.EnumDisplaySettings(null, num, ref devmode))
            {
                if (devmode.dmPelsWidth == w && devmode.dmPelsHeight == h)
                {
                    return true;
                }
                num++;
            }
            return false;
        }

        public bool IsOutOfScreen(int w, int h)
        {
            User32.DEVMODE devmode = default(User32.DEVMODE);
            User32.EnumDisplaySettings(null, -1, ref devmode);
            return devmode.dmPelsHeight < h || devmode.dmPelsWidth < w;
        }

        private void soundScroll_Scroll(object sender, ScrollEventArgs e)
        {
            this.tips[0].SetToolTip(this.soundScroll, this.soundScroll.Value.ToString());
        }

        private void musicScroll_Scroll(object sender, ScrollEventArgs e)
        {
            this.tips[1].SetToolTip(this.musicScroll, this.musicScroll.Value.ToString());
        }

        public Dictionary<string, string> Settings = new Dictionary<string, string>();
        public ToolTip[] tips = new ToolTip[2];

        private global::System.Windows.Forms.Button[] tabButtons;
        private global::System.Windows.Forms.Panel[] tabPanels;

        private void InitializeConfiguratorModule()
        {
            this.Font = new System.Drawing.Font("Segoe UI", 12f);
            this.BackColor = System.Drawing.Color.Transparent;
            this.ForeColor = System.Drawing.Color.LightGreen;

            tabPanels = new global::System.Windows.Forms.Panel[] { panelPage1, panelPage2, panelPage3, panelPage4, panelPage5 };
            tabButtons = new global::System.Windows.Forms.Button[5];
            string[] tabNames = { "Интерфейс", "Игра", "Сеть", "Видео", "Звук" };

            global::System.Windows.Forms.Panel container = new global::System.Windows.Forms.Panel();
            container.Size = new global::System.Drawing.Size(647, 430);
            container.Location = new global::System.Drawing.Point((806 - 647) / 2, (656 - 430) / 2);
            container.BackColor = global::System.Drawing.Color.Transparent;

            for (int i = 0; i < 5; i++)
            {
                tabPanels[i].Location = new global::System.Drawing.Point(0, 30);
                tabPanels[i].Size = new global::System.Drawing.Size(642, 352);
                tabPanels[i].Visible = (i == 0);
                tabPanels[i].BackColor = global::System.Drawing.Color.Transparent;

                tabButtons[i] = new global::ClassicPipBoy.TabSelectorButton();
                tabButtons[i].Text = tabNames[i];
                tabButtons[i].Location = new global::System.Drawing.Point(0 + i * 128, 0);
                tabButtons[i].Size = new global::System.Drawing.Size(128, 30);
                tabButtons[i].FlatStyle = global::System.Windows.Forms.FlatStyle.Flat;
                tabButtons[i].FlatAppearance.BorderSize = 0;
                tabButtons[i].TabStop = false;
                tabButtons[i].BackColor = global::System.Drawing.Color.Transparent;
                tabButtons[i].ForeColor = global::System.Drawing.Color.LightGreen;
                int idx = i;
                tabButtons[i].Click += (s, e) => { SwitchTab(idx); };
                container.Controls.Add(tabButtons[i]);
            }

            global::System.Collections.Generic.List<global::System.Windows.Forms.Control> ctrls = new global::System.Collections.Generic.List<global::System.Windows.Forms.Control>();
            foreach (global::System.Windows.Forms.Control c in this.Controls) ctrls.Add(c);
            foreach (global::System.Windows.Forms.Control c in ctrls) container.Controls.Add(c);

            this.Controls.Add(container);

            this.Size = new global::System.Drawing.Size(806, 656);
            this.Dock = global::System.Windows.Forms.DockStyle.Fill;

            foreach (global::System.Windows.Forms.Control p in tabPanels) {
                foreach (global::System.Windows.Forms.Control c in p.Controls) {
                    if (c is global::System.Windows.Forms.GroupBox) {
                        c.ForeColor = System.Drawing.Color.LightSkyBlue;
                        foreach (global::System.Windows.Forms.Control child in c.Controls) {
                            child.ForeColor = System.Drawing.Color.LightGreen;
                        }
                    }
                }
            }

            this.Load += ConfiguratorModule_Load;
        }

        private void SwitchTab(int index)
        {
            for (int i = 0; i < 5; i++)
            {
                tabPanels[i].Visible = (i == index);
                tabButtons[i].BackColor = System.Drawing.Color.Transparent;
            }
        }

        private string GetClientPath()
        {
            return ClassicPipBoy.PipBoyForm.GlobalClientPath ?? "";
        }

        private string GetPath(string rel)
        {
            return System.IO.Path.Combine(GetClientPath(), rel);
        }
    }
}

namespace FOUpdater
{
    public class UpdaterCore
    {
        public string ProblemFile;
        public string ProblemFileHttpUrl;
        public long TotalClientBytes;

        public Action<string> OnLog;
        public Action<string> OnFileStatus;
        public Action<string> OnCounter;
        public Action<int> OnProgress;
        public Action<long> OnBytes;
        public Action OnFinished;

        private const bool USE_MODIFIED_CRC32 = true;
        private const int READ_TIMEOUT_MS = 60000;

        private string installDir;
        private string host;
        private int port;

        private long totalBytesReceived = 0;
        private int filesTotal = 0;
        private int filesDone = 0;

        // Флаг запроса остановки volatile
        private volatile bool _cancelRequested = false;

        public void Cancel() { _cancelRequested = true; }
        public bool IsCancelled { get { return _cancelRequested; } }

        public void Log(string s) { if (OnLog != null) OnLog(s); }
        public void SetFileStatus(string s) { if (OnFileStatus != null) OnFileStatus(s); }
        public void SetCounter(string s) { if (OnCounter != null) OnCounter(s); }
        public void SetProgress(int permille) { if (OnProgress != null) OnProgress(permille); }
        public void AddBytes(long n)
        {
            totalBytesReceived += n;
            if (OnBytes != null) OnBytes(totalBytesReceived);
            UpdateByteProgress();
        }

        private void UpdateByteProgress()
        {
            if (TotalClientBytes <= 0) return;
            long p = totalBytesReceived;
            if (p > TotalClientBytes) p = TotalClientBytes;
            int permille = (int)(p * 950 / TotalClientBytes);
            if (permille > 950) permille = 950;

            if (filesTotal > 0)
            {
                int tail = filesDone * 50 / filesTotal;
                permille += tail;
                if (permille > 1000) permille = 1000;
            }
            SetProgress(permille);
        }

        public void RunAsync(string dir, string h, int p)
        {
            System.Threading.Thread t = new System.Threading.Thread(delegate()
            {
                try { Run(dir, h, p); }
                catch (Exception ex)
                {
                    Log("");
                    Log("=== ОШИБКА ===");
                    Log(ex.GetType().Name + ": " + ex.Message);
                    if (ex.InnerException != null) Log("Inner: " + ex.InnerException.Message);
                }
                finally { if (OnFinished != null) OnFinished(); }
            });
            t.IsBackground = true;
            t.Start();
        }

        private void Run(string dir, string h, int p)
        {
            installDir = dir;
            host = h;
            port = p;

            Log("=== FOnline Updater ===");
            Log("Хост: " + host + ":" + port);
            Log("Каталог: " + installDir);
            Log("");

            if (_cancelRequested) { Log("Отменено пользователем."); return; }

            SetFileStatus("Проверка хэшей...");

            System.Collections.Generic.List<string> needFiles = new System.Collections.Generic.List<string>();
            System.Collections.Generic.List<string> needOptions = new System.Collections.Generic.List<string>();

            using (System.Net.Sockets.TcpClient client = new System.Net.Sockets.TcpClient())
            {
                client.ReceiveTimeout = READ_TIMEOUT_MS;
                client.SendTimeout = READ_TIMEOUT_MS;
                client.NoDelay = false;
                client.Connect(host, port);

                using (System.Net.Sockets.NetworkStream stream = client.GetStream())
                {
                    Session sess = new Session(stream, Log);

                    sess.SendLine("Hello");
                    string greet = sess.ReadLine("greet");
                    if (greet == null || greet.Trim() != "Greetings")
                    {
                        Log("!!! Сервер не ответил Greetings. Ответ: '" + greet + "'");
                        return;
                    }

                    sess.SendLine("Give hashes list");
                    string listStr = sess.ReadLine("listStr");
                    if (listStr == null)
                    {
                        Log("!!! Нет ответа на Give hashes list");
                        return;
                    }
                    listStr = listStr.Trim();
                    if (listStr != "Take hashes list" && listStr != "Take hashes list extended")
                    {
                        Log("!!! Неверный ответ: '" + listStr + "'");
                        return;
                    }

                    bool extended = listStr == "Take hashes list extended";

                    byte[] countBuf = sess.ReadExact(4);
                    if (!BitConverter.IsLittleEndian) Array.Reverse(countBuf);
                    uint hashesCount = BitConverter.ToUInt32(countBuf, 0);

                    filesTotal = (int)hashesCount;
                    Log("Файлов в списке: " + hashesCount);

                    for (uint i = 0; i < hashesCount; i++)
                    {
                        string fname = sess.ReadLine("fname");
                        string hashStr = sess.ReadLine("hash");
                        string fsize = extended ? sess.ReadLine("fsize") : "0";
                        string options = extended ? sess.ReadLine("opts") : "";

                        if (fname == null || hashStr == null)
                        {
                            Log("!!! Обрыв списка на " + i);
                            return;
                        }

                        uint serverHash = 0;
                        uint.TryParse(hashStr, out serverHash);

                        string filePath = System.IO.Path.Combine(installDir, fname);
                        bool getFile = false;

                        if (extended && options.IndexOf("<delete>", StringComparison.Ordinal) >= 0)
                        {
                            if (System.IO.File.Exists(filePath))
                            {
                                Log("[DEL] " + fname);
                                System.IO.File.Delete(filePath);
                            }
                            continue;
                        }

                        if (!System.IO.File.Exists(filePath))
                        {
                            getFile = true;
                        }
                        else
                        {
                            uint localHash = Utils.Crc32File(filePath, USE_MODIFIED_CRC32);
                            if (localHash != serverHash &&
                                (!extended || options.IndexOf("<norewrite>", StringComparison.Ordinal) < 0))
                            {
                                getFile = true;
                            }
                        }

                        if (getFile)
                        {
                            needFiles.Add(fname);
                            needOptions.Add(options);
                        }
                    }

                    try { sess.SendLine("Bye"); } catch { }
                }
            }

            if (needFiles.Count == 0)
            {
                Log("");
                Log("=== Обновление не требуется ===");
                SetFileStatus("Обновление не требуется");
                SetProgress(1000);
                return;
            }

            Log("");
            Log("=== К обновлению: " + needFiles.Count + " ===");
            filesTotal = needFiles.Count;
            filesDone = 0;
            SetCounter("Файлов: 0 / " + filesTotal);

            bool problemFound = false;
            int problemIndex = -1;

            for (int i = 0; i < needFiles.Count; i++)
            {
                if (_cancelRequested) { Log("Отменено пользователем."); return; }
                string fname = needFiles[i];
                string options = needOptions[i];

                if (string.Equals(fname, ProblemFile, StringComparison.OrdinalIgnoreCase))
                {
                    problemFound = true;
                    problemIndex = i;
                    continue;
                }

                string displayName = System.IO.Path.GetFileName(fname);
                Log("Загрузка файла " + displayName + " ...");
                SetFileStatus(displayName + ": 0%");

                bool ok = DownloadOne(fname, options, displayName);
                if (!ok)
                {
                    Log("[WARN] Файл пропущен: " + fname);
                }
                filesDone++;
                SetCounter("Файлов: " + filesDone + " / " + filesTotal);
                UpdateByteProgress();
            }

            if (problemFound)
            {
                string displayName = System.IO.Path.GetFileName(ProblemFile);
                SetFileStatus(displayName + ": скачивание по HTTP...");
                Log("");
                Log("=== Проблемный файл: " + ProblemFile + " ===");
                Log("HTTP: " + ProblemFileHttpUrl);

                bool httpOk = DownloadViaHttp(ProblemFile, displayName);

                if (httpOk)
                {
                    Log("[HTTP] Успешно скачан: " + ProblemFile);

                    try
                    {
                        string fp = System.IO.Path.Combine(installDir, ProblemFile);
                        if (System.IO.File.Exists(fp))
                        {
                            long sz = new System.IO.FileInfo(fp).Length;
                            AddBytes(sz);
                        }
                    }
                    catch { }

                    filesDone++;
                    SetCounter("Файлов: " + filesDone + " / " + filesTotal);
                    UpdateByteProgress();
                }
                else
                {
                    Log("[HTTP] ОШИБКА: " + ProblemFile);
                    Log("Хостинг https://catbox.moe/ недоступен. Попробуйте использовать VPN или заставьте админа наконец починить загрузку проблемного файла.");
                }

                for (int i = problemIndex + 1; i < needFiles.Count; i++)
                {
                    if (_cancelRequested) { Log("Отменено пользователем."); return; }
                    string fname = needFiles[i];
                    string options = needOptions[i];

                    if (string.Equals(fname, ProblemFile, StringComparison.OrdinalIgnoreCase))
                        continue;

                    string displayName2 = System.IO.Path.GetFileName(fname);
                    SetFileStatus(displayName2 + ": 0%");

                    bool ok = DownloadOne(fname, options, displayName2);
                    if (!ok)
                    {
                        Log("[WARN] Файл пропущен: " + fname);
                    }
                    filesDone++;
                    SetCounter("Файлов: " + filesDone + " / " + filesTotal);
                    UpdateByteProgress();
                }
            }

            Log("");
            Log("=== ОБНОВЛЕНИЕ ЗАВЕРШЕНО ===");
            SetFileStatus("Готово");
            SetCounter("Файлов: " + filesDone + " / " + filesTotal);
            SetProgress(1000);
        }

        private bool DownloadOne(string fname, string options, string displayName)
        {
            try
            {
                using (System.Net.Sockets.TcpClient client = new System.Net.Sockets.TcpClient())
                {
                    client.ReceiveTimeout = READ_TIMEOUT_MS;
                    client.SendTimeout = READ_TIMEOUT_MS;
                    client.NoDelay = false;
                    client.Connect(host, port);

                    using (System.Net.Sockets.NetworkStream stream = client.GetStream())
                    {
                        Session sess = new Session(stream, Log);

                        sess.SendLine("Hello");
                        string greet = sess.ReadLine("greet");
                        if (greet == null || greet.Trim() != "Greetings")
                            throw new System.IO.IOException("Нет Greetings");

                        sess.SendLine("Get");
                        sess.SendLine(fname);

                        string answer = sess.ReadLine("answer");
                        if (answer == null) throw new System.IO.IOException("Нет ответа");
                        answer = answer.Trim();
                        if (answer != "Catch" && answer != "Catchpack")
                            throw new System.IO.IOException("Ответ: '" + answer + "'");

                        byte[] sizeBuf = sess.ReadExact(4);
                        if (!BitConverter.IsLittleEndian) Array.Reverse(sizeBuf);
                        int size = BitConverter.ToInt32(sizeBuf, 0);
                        if (size <= 0) throw new System.IO.IOException("Нулевой размер");

                        string filePath = System.IO.Path.Combine(installDir, fname);
                        Utils.CheckDirectory(filePath);

                        bool needUnpack = answer == "Catchpack";
                        string tmp = filePath + ".tmp_pack";
                        string writeTo = needUnpack ? tmp : filePath;

                        long got = 0;
                        int lastPercent = -1;

                        using (System.IO.FileStream fs = new System.IO.FileStream(writeTo, System.IO.FileMode.Create,
                                                       System.IO.FileAccess.Write, System.IO.FileShare.None))
                        {
                            int left = size;
                            byte[] buf = new byte[65536];
                            while (left > 0)
                            {
                                if (_cancelRequested) throw new System.IO.IOException("Отменено пользователем");
                                int toRead = Math.Min(left, buf.Length);
                                int r = stream.Read(buf, 0, toRead);
                                if (r <= 0)
                                    throw new System.IO.IOException("Соединение закрыто (got " + got + " / " + size + ")");
                                fs.Write(buf, 0, r);
                                left -= r;
                                got += r;
                                AddBytes(r);

                                int pct = (int)(got * 100 / size);
                                if (pct != lastPercent)
                                {
                                    lastPercent = pct;
                                    SetFileStatus(displayName + ": " + pct + "%");
                                }
                            }
                        }

                        if (needUnpack)
                        {
                            using (System.IO.FileStream inFs = new System.IO.FileStream(tmp, System.IO.FileMode.Open,
                                                             System.IO.FileAccess.Read, System.IO.FileShare.Read))
                            using (System.IO.FileStream outFs = new System.IO.FileStream(filePath, System.IO.FileMode.Create,
                                                              System.IO.FileAccess.Write, System.IO.FileShare.None))
                            {
                                Utils.DecompressZlibFromFile(inFs, outFs);
                            }
                            try { System.IO.File.Delete(tmp); } catch { }
                        }

                        try { sess.SendLine("Bye"); } catch { }
                        return true;
                    }
                }
            }
            catch (Exception ex)
            {
                Log("!!! Ошибка при скачивании '" + fname + "': " + ex.Message);
                return false;
            }
        }

        private bool DownloadViaHttp(string fname, string displayName)
        {
            try
            {
                string filePath = System.IO.Path.Combine(installDir, fname);
                Utils.CheckDirectory(filePath);

                using (System.Net.WebClient wc = new System.Net.WebClient())
                {
                    wc.Headers.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64)");
                    wc.DownloadProgressChanged += new System.Net.DownloadProgressChangedEventHandler(delegate(object s, System.Net.DownloadProgressChangedEventArgs e)
                    {
                        SetFileStatus(displayName + ": " + e.ProgressPercentage + "% (HTTP)");
                    });

                    System.Threading.ManualResetEvent done = new System.Threading.ManualResetEvent(false);
                    Exception err = null;

                    wc.DownloadFileCompleted += new System.ComponentModel.AsyncCompletedEventHandler(delegate(object s, System.ComponentModel.AsyncCompletedEventArgs e)
                    {
                        if (e.Error != null) err = e.Error;
                        done.Set();
                    });

                    wc.DownloadFileAsync(new Uri(ProblemFileHttpUrl), filePath);

                    while (!done.WaitOne(200))
                    {
                        System.Windows.Forms.Application.DoEvents();
                        if (_cancelRequested)
                        {
                            try { wc.CancelAsync(); } catch { }
                            Log("[HTTP] Отменено пользователем.");
                            return false;
                        }
                    }

                    if (err != null)
                    {
                        Log("[HTTP] Ошибка: " + err.Message);
                        if (err.InnerException != null)
                            Log("[HTTP] Inner: " + err.InnerException.Message);
                        return false;
                    }
                }

                return System.IO.File.Exists(filePath) && new System.IO.FileInfo(filePath).Length > 0;
            }
            catch (Exception ex)
            {
                Log("[HTTP] Исключение: " + ex.Message);
                if (ex.InnerException != null)
                    Log("[HTTP] Inner: " + ex.InnerException.Message);
                return false;
            }
        }
    }

    public class Session
    {
        private System.Net.Sockets.NetworkStream stream;
        private Action<string> log;

        public Session(System.Net.Sockets.NetworkStream s, Action<string> log)
        {
            this.stream = s;
            this.log = log;
        }

        public void SendLine(string line)
        {
            byte[] data = System.Text.Encoding.GetEncoding(1251).GetBytes(line + "\n");
            stream.Write(data, 0, data.Length);
            stream.Flush();
        }

        public string ReadLine(string ctx)
        {
            System.Collections.Generic.List<byte> bytes = new System.Collections.Generic.List<byte>(128);
            int b;
            try
            {
                while ((b = stream.ReadByte()) != -1)
                {
                    if (b == '\n')
                    {
                        if (bytes.Count > 0 && bytes[bytes.Count - 1] == '\r')
                            bytes.RemoveAt(bytes.Count - 1);
                        return System.Text.Encoding.GetEncoding(1251).GetString(bytes.ToArray());
                    }
                    bytes.Add((byte)b);
                }
            }
            catch (System.IO.IOException)
            {
                return null;
            }
            return null;
        }

        public byte[] ReadExact(int count)
        {
            byte[] buf = new byte[count];
            int got = 0;
            while (got < count)
            {
                int r = stream.Read(buf, got, count - got);
                if (r <= 0) throw new System.IO.IOException("Закрыто при чтении " + count);
                got += r;
            }
            return buf;
        }
    }

    public static class Utils
    {
        private static readonly uint[] CrcTable = new uint[0x100];
        private const uint CRC_POLY = 0xEDB88320;
        private const uint CRC_MASK = 0xD202EF8D;

        static Utils()
        {
            for (uint i = 0; i < 0x100; i++)
            {
                uint r = i;
                for (int j = 8; j > 0; j--)
                    r = ((r & 1) != 0) ? (r >> 1) ^ CRC_POLY : (r >> 1);
                CrcTable[i] = r;
            }
        }

        public static uint Crc32File(string filePath, bool modified)
        {
            uint crc = 0;
            byte[] buf = new byte[65536];
            using (System.IO.FileStream fs = new System.IO.FileStream(filePath, System.IO.FileMode.Open,
                                           System.IO.FileAccess.Read, System.IO.FileShare.Read))
            {
                int read;
                while ((read = fs.Read(buf, 0, buf.Length)) > 0)
                {
                    for (int i = 0; i < read; i++)
                    {
                        crc = CrcTable[(crc ^ buf[i]) & 0xFF] ^ (crc >> 8);
                        if (modified) crc ^= CRC_MASK;
                    }
                }
            }
            if (modified) return crc;
            return crc ^ 0xFFFFFFFF;
        }

        public static void DecompressZlibFromFile(System.IO.Stream input, System.IO.Stream output)
        {
            int b1 = input.ReadByte();
            int b2 = input.ReadByte();
            if (b1 == -1 || b2 == -1) throw new System.IO.IOException("Пустой zlib-поток");
            if ((b1 & 0x0F) != 8) throw new System.IO.IOException("Неверный CMF");
            if (((b1 << 8) | b2) % 31 != 0) throw new System.IO.IOException("Ошибка FCHECK");
            if ((b2 & 0x20) != 0) { input.ReadByte(); input.ReadByte(); input.ReadByte(); input.ReadByte(); }

            using (System.IO.Compression.DeflateStream deflate = new System.IO.Compression.DeflateStream(
                input, System.IO.Compression.CompressionMode.Decompress, true))
            {
                byte[] buf = new byte[65536];
                int r;
                while ((r = deflate.Read(buf, 0, buf.Length)) > 0)
                    output.Write(buf, 0, r);
            }
        }

        public static void CheckDirectory(string fileName)
        {
            string dir = System.IO.Path.GetDirectoryName(fileName);
            if (!string.IsNullOrEmpty(dir) && !System.IO.Directory.Exists(dir))
                System.IO.Directory.CreateDirectory(dir);
        }

        [DllImport("kernel32", CharSet = CharSet.Ansi, SetLastError = true)]
        private static extern int GetPrivateProfileStringA(
            string lpAppName, string lpKeyName, string lpDefault,
            System.Text.StringBuilder lpReturnedString, int nSize, string lpFileName);

        public static string GetIniString(string section, string key, string defVal, string filePath)
        {
            if (!System.IO.File.Exists(filePath)) return defVal;
            System.Text.StringBuilder sb = new System.Text.StringBuilder(2048);
            GetPrivateProfileStringA(section, key, defVal, sb, sb.Capacity, filePath);
            return sb.ToString().Trim();
        }
    }

    public class DarkProgressBar : Control
    {
        private int _minimum = 0;
        public int Minimum { get { return _minimum; } set { _minimum = value; } }
        private int _maximum = 1000;
        public int Maximum { get { return _maximum; } set { _maximum = value; } }
        private int _value = 0;
        public int Value {
            get { return _value; }
            set { _value = value; this.Invalidate(); }
        }
        public DarkProgressBar() {
            this.DoubleBuffered = true;
        }
        protected override void OnPaint(PaintEventArgs e) {
            e.Graphics.Clear(Color.FromArgb(60, 60, 70));
            if (Maximum > 0 && Value > 0) {
                float pct = (float)Value / Maximum;
                int w = (int)(this.Width * pct);
                if (w > 0) {
                    using (SolidBrush b = new SolidBrush(Color.LimeGreen)) {
                        e.Graphics.FillRectangle(b, 0, 0, w, this.Height);
                    }
                }
            }
        }
    }

    public class UpdaterModule : ClassicPipBoy.PipBoyModule
    {
        private const string ProblemFile = "spr-mechanical_DE.bos";
        private const string ProblemFileHttpUrl = "https://files.catbox.moe/4o12kb.bos";
        private const long TotalClientBytes = 1440178176L;

        private RichTextBox txtLog;
        private Label lblFileStatus;
        private Label lblSpeed;
        private Label lblCounter;
        private Label lblPercent;
        private DarkProgressBar progress;
        private Button btnStart;
        private Button btnStop;
        private volatile bool _closing = false;
        private ComboBox cbHost;
        private NumericUpDown numPort;
        private Label lblHost;
        private Label lblPort;

        private UpdaterCore core;

        private DateTime lastSpeedUpdate = DateTime.MinValue;
        private long lastSpeedBytes = 0;

        private string installDir = "";

        public UpdaterModule()
        {
            installDir = ClassicPipBoy.PipBoyForm.GlobalClientPath;
            InitializeComponent();
            LoadConfig();
        }

        private void LoadConfig()
        {
            string baseDir = string.IsNullOrEmpty(installDir) ? Environment.CurrentDirectory : installDir;
            string cfg = Path.Combine(baseDir, "FOnline.cfg");
            string host = FOUpdater.Utils.GetIniString("Options", "UpdaterHost", "fonline.anotherwaytodie.ru", cfg);
            if (string.IsNullOrEmpty(host)) host = "fonline.anotherwaytodie.ru";
            cbHost.Text = host;
            numPort.Value = 4040;
        }

        private void InitializeComponent()
        {
            this.Size = new Size(806, 656);
            this.Dock = DockStyle.Fill;

            Color darkBack = Color.FromArgb(25, 25, 25);
            Color lightFore = Color.FromArgb(210, 255, 210);

            lblHost = new Label();
            lblHost.Text = "Хост";
            lblHost.Location = new Point(10, 10);
            lblHost.AutoSize = true;
            this.Controls.Add(lblHost);

            lblPort = new Label();
            lblPort.Text = "Порт";
            lblPort.Location = new Point(660, 10);
            lblPort.AutoSize = true;
            this.Controls.Add(lblPort);

            cbHost = new ComboBox();
            cbHost.Location = new Point(10, 32);
            cbHost.Size = new Size(630, 28);
            cbHost.Font = new Font("Microsoft Sans Serif", 10f);
            cbHost.DropDownStyle = ComboBoxStyle.DropDown;
            cbHost.BackColor = darkBack;
            cbHost.ForeColor = lightFore;
            cbHost.FlatStyle = FlatStyle.Flat;
            this.Controls.Add(cbHost);

            numPort = new NumericUpDown();
            numPort.Location = new Point(660, 32);
            numPort.Size = new Size(100, 28);
            numPort.Minimum = 1;
            numPort.Maximum = 65535;
            numPort.Value = 4040;
            numPort.Font = new Font("Microsoft Sans Serif", 10f);
            numPort.BackColor = darkBack;
            numPort.ForeColor = lightFore;
            numPort.BorderStyle = BorderStyle.FixedSingle;
            this.Controls.Add(numPort);

            lblCounter = new Label();
            lblCounter.Text = "";
            lblCounter.Location = new Point(10, 70);
            lblCounter.Size = new Size(260, 22);
            lblCounter.Font = new Font("Microsoft Sans Serif", 9f);
            this.Controls.Add(lblCounter);

            lblSpeed = new Label();
            lblSpeed.Text = "";
            lblSpeed.Location = new Point(280, 70);
            lblSpeed.Size = new Size(150, 22);
            lblSpeed.Font = new Font("Microsoft Sans Serif", 9f);
            this.Controls.Add(lblSpeed);

            lblPercent = new Label();
            lblPercent.Text = "0.0%";
            lblPercent.Location = new Point(650, 70);
            lblPercent.Size = new Size(110, 22);
            lblPercent.Font = new Font("Microsoft Sans Serif", 9f, FontStyle.Bold);
            lblPercent.TextAlign = ContentAlignment.MiddleRight;
            this.Controls.Add(lblPercent);

            lblFileStatus = new Label();
            lblFileStatus.Text = "";
            lblFileStatus.Location = new Point(10, 96);
            lblFileStatus.Size = new Size(750, 22);
            lblFileStatus.Font = new Font("Microsoft Sans Serif", 9f);
            lblFileStatus.AutoEllipsis = true;
            this.Controls.Add(lblFileStatus);

            txtLog = new RichTextBox();
            txtLog.Location = new Point(10, 122);
            txtLog.Size = new Size(750, 400);
            txtLog.Multiline = true;
            txtLog.ReadOnly = true;
            txtLog.ScrollBars = RichTextBoxScrollBars.Vertical;
            txtLog.WordWrap = false;
            txtLog.BackColor = Color.FromArgb(15, 15, 15);
            txtLog.ForeColor = Color.LightGreen;
            txtLog.Font = new Font("Consolas", 9f);
            txtLog.BorderStyle = BorderStyle.FixedSingle;
            this.Controls.Add(txtLog);

            progress = new DarkProgressBar();
            progress.Location = new Point(10, 532);
            progress.Size = new Size(750, 28);
            progress.Minimum = 0;
            progress.Maximum = 1000;
            this.Controls.Add(progress);

            btnStart = new Button();
            btnStart.Text = "Обновить";
            btnStart.Location = new Point(10, 570);
            btnStart.Size = new Size(490, 56);
            btnStart.Font = new Font("Microsoft Sans Serif", 12f, FontStyle.Bold);
            btnStart.FlatStyle = FlatStyle.Flat;
            btnStart.BackColor = Color.FromArgb(60, 60, 70);
            btnStart.ForeColor = Color.LightGreen;
            btnStart.Click += new EventHandler(BtnStart_Click);
            this.Controls.Add(btnStart);

            btnStop = new Button();
            btnStop.Text = "Остановить";
            btnStop.Location = new Point(510, 570);
            btnStop.Size = new Size(250, 56);
            btnStop.Font = new Font("Microsoft Sans Serif", 12f, FontStyle.Bold);
            btnStop.FlatStyle = FlatStyle.Flat;
            btnStop.BackColor = Color.FromArgb(80, 40, 40);
            btnStop.ForeColor = Color.LightCoral;
            btnStop.Enabled = false;
            btnStop.Click += new EventHandler(BtnStop_Click);
            this.Controls.Add(btnStop);

            this.Disposed += delegate(object s, EventArgs e) { _closing = true; };
        }

        private void BtnStart_Click(object sender, EventArgs e)
        {
            StartUpdate();
        }

        private void BtnStop_Click(object sender, EventArgs e)
        {
            if (core != null)
            {
                core.Cancel();
                lblFileStatus.Text = "Остановка...";
                btnStop.Enabled = false;
            }
        }

        private void StartUpdate()
        {
            btnStart.Enabled = false;
            btnStop.Enabled = true;
            txtLog.Clear();
            progress.Value = 0;
            lblPercent.Text = "0.0%";
            lblFileStatus.Text = "Проверка хэшей...";
            lblSpeed.Text = "";
            lblCounter.Text = "";
            lastSpeedUpdate = DateTime.MinValue;
            lastSpeedBytes = 0;

            core = new UpdaterCore();
            core.ProblemFile = ProblemFile;
            core.ProblemFileHttpUrl = ProblemFileHttpUrl;
            core.TotalClientBytes = TotalClientBytes;

            core.OnLog = delegate(string msg)
            {
                SafeInvoke(delegate() { txtLog.AppendText(msg + Environment.NewLine); });
            };

            core.OnFileStatus = delegate(string msg)
            {
                SafeInvoke(delegate() { lblFileStatus.Text = msg; });
            };

            core.OnCounter = delegate(string msg)
            {
                SafeInvoke(delegate() { lblCounter.Text = msg; });
            };

            core.OnProgress = delegate(int permille)
            {
                SafeInvoke(delegate()
                {
                    int pv = permille;
                    if (pv < 0) pv = 0;
                    if (pv > 1000) pv = 1000;
                    progress.Value = pv;
                    lblPercent.Text = (pv / 10.0).ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + "%";
                });
            };

            core.OnBytes = delegate(long totalBytes)
            {
                SafeInvoke(delegate() { UpdateSpeed(totalBytes); });
            };

            core.OnFinished = delegate()
            {
                SafeInvoke(delegate()
                {
                    btnStart.Enabled = true;
                    btnStop.Enabled = false;
                    lblSpeed.Text = "";
                });
            };

            string baseDir = string.IsNullOrEmpty(installDir) ? Environment.CurrentDirectory : installDir;
            core.RunAsync(baseDir, cbHost.Text, (int)numPort.Value);
        }

        private void UpdateSpeed(long totalBytes)
        {
            DateTime now = DateTime.Now;
            if (lastSpeedUpdate == DateTime.MinValue)
            {
                lastSpeedUpdate = now;
                lastSpeedBytes = totalBytes;
                return;
            }
            double dt = (now - lastSpeedUpdate).TotalSeconds;
            if (dt < 0.5) return;

            long db = totalBytes - lastSpeedBytes;
            double speed = db / dt / 1024.0 / 1024.0;
            lastSpeedUpdate = now;
            lastSpeedBytes = totalBytes;
            lblSpeed.Text = speed.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + " МБ/с";
        }
        private void SafeInvoke(Action a)
        {
            if (_closing) return;
            if (this.IsDisposed) return;
            if (!this.IsHandleCreated) return;
            try
            {
                this.BeginInvoke(new Action(delegate()
                {
                    if (_closing || this.IsDisposed) return;
                    try { a(); } catch { }
                }));
            }
            catch { }
        }
        protected override void Dispose(bool disposing)
        {
            _closing = true;
            if (core != null)
            {
                try { core.Cancel(); } catch { }
            }
            base.Dispose(disposing);
        }
    }
}
    public class ServerStatusData
    {
        public bool IsOffline;
        public uint PlayersOnline;
        public uint UptimeRaw;
        public string UptimeFormatted;

        public ServerStatusData()
        {
            IsOffline = true;
            PlayersOnline = 0;
            UptimeRaw = 0;
            UptimeFormatted = string.Empty;
        }
    }

    public class FOnlineServerMonitor
    {
        private string _host;
        private int _port;
        private int _timeoutMs;

        public FOnlineServerMonitor(string targetHost, int targetPort, int timeoutMilliseconds)
        {
            _host = targetHost;
            _port = targetPort;
            _timeoutMs = timeoutMilliseconds;
        }

        public ServerStatusData CheckStatus()
        {
            ServerStatusData data = new ServerStatusData();
            try
            {
                using (System.Net.Sockets.TcpClient client = new System.Net.Sockets.TcpClient())
                {
                    client.ReceiveTimeout = _timeoutMs;
                    client.SendTimeout = _timeoutMs;
                    IAsyncResult ar = client.BeginConnect(_host, _port, null, null);
                    if (ar.AsyncWaitHandle.WaitOne(_timeoutMs, false))
                    {
                        client.EndConnect(ar);
                        using (System.Net.Sockets.NetworkStream stream = client.GetStream())
                        {
                            byte[] pingPacket = new byte[] { 0xFF, 0xFF, 0xFF, 0xFF, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00 };
                            stream.Write(pingPacket, 0, pingPacket.Length);
                            byte[] response = new byte[8];
                            int read = stream.Read(response, 0, 8);
                            if (read >= 8)
                            {
                                data.PlayersOnline = BitConverter.ToUInt32(response, 0);
                                data.UptimeRaw = BitConverter.ToUInt32(response, 4);
                                data.IsOffline = false;
                                TimeSpan t = TimeSpan.FromSeconds(data.UptimeRaw);
                                data.UptimeFormatted = string.Format("{0} д. {1} ч. {2} м.", t.Days, t.Hours, t.Minutes);
                            }
                        }
                    }
                }
            }
            catch { }
            return data;
        }
    }