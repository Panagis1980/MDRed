namespace MDRed
{
    partial class MainForm
    {
        // Menus
        private MenuStrip menuStrip;
        private ToolStripMenuItem mnuFile, mnuNew, mnuOpen, mnuSave, mnuSaveAs, mnuExit;
        private ToolStripMenuItem mnuContent, mnuAdd, mnuExport, mnuEdit, mnuRenameFile, mnuDelete;
        private ToolStripMenuItem mnuCartridge, mnuRenameCart, mnuFormat;
        private ToolStripMenuItem mnuHelp, mnuHelpContents, mnuAbout;

        // Tool bar
        private ToolStrip toolStrip;
        private ToolStripButton btnNew, btnOpen, btnSave, btnAdd, btnExport, btnEdit, btnRename, btnDelete;
        private ToolStripSeparator sepA;

        // Status bar
        private StatusStrip statusStrip;
        private ToolStripStatusLabel lblCart, lblFiles, lblFree, lblBad, lblMsg;

        // Layout
        private SplitContainer splitMain, splitRight;
        private Label lblFilesHeader, lblMapHeader, lblContentsHeader;
        private FlowLayoutPanel panelLegend;
        private Panel panelContentsBar;
        private Label lgFree, lgOk, lgBad, lgSelected;

        // Content
        private DataGridView dgvFiles;
        private BlockMap blockMap;
        private ComboBox cmbView;
        private TextBox txtContents;

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        private void InitializeComponent()
        {
            System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(MainForm));

            menuStrip = new MenuStrip();
            mnuFile = new ToolStripMenuItem { Text = "&File" };
            mnuNew = new ToolStripMenuItem { Text = "&New", ShortcutKeys = Keys.Control | Keys.N };
            mnuOpen = new ToolStripMenuItem { Text = "&Open...", ShortcutKeys = Keys.Control | Keys.O };
            mnuSave = new ToolStripMenuItem { Text = "&Save", ShortcutKeys = Keys.Control | Keys.S };
            mnuSaveAs = new ToolStripMenuItem { Text = "Save &As..." };
            mnuExit = new ToolStripMenuItem { Text = "E&xit" };
            mnuFile.DropDownItems.AddRange(new ToolStripItem[] { mnuNew, mnuOpen, mnuSave, mnuSaveAs, new ToolStripSeparator(), mnuExit });

            mnuContent = new ToolStripMenuItem { Text = "&Content" };
            mnuAdd = new ToolStripMenuItem { Text = "&Add File...", ShortcutKeys = Keys.Control | Keys.A };
            mnuExport = new ToolStripMenuItem { Text = "&Export File...", ShortcutKeys = Keys.Control | Keys.E };
            mnuEdit = new ToolStripMenuItem { Text = "Edit File &Contents...", ShortcutKeys = Keys.Control | Keys.Enter };
            mnuRenameFile = new ToolStripMenuItem { Text = "&Rename File...", ShortcutKeys = Keys.F2 };
            mnuDelete = new ToolStripMenuItem { Text = "&Delete File", ShortcutKeys = Keys.Delete };
            mnuContent.DropDownItems.AddRange(new ToolStripItem[] { mnuAdd, mnuExport, mnuEdit, new ToolStripSeparator(), mnuRenameFile, mnuDelete });

            mnuCartridge = new ToolStripMenuItem { Text = "&Cartridge" };
            mnuRenameCart = new ToolStripMenuItem { Text = "&Rename Cartridge..." };
            mnuFormat = new ToolStripMenuItem { Text = "&Format Cartridge..." };
            mnuCartridge.DropDownItems.AddRange(new ToolStripItem[] { mnuRenameCart, new ToolStripSeparator(), mnuFormat });

            mnuHelp = new ToolStripMenuItem { Text = "&Help" };
            mnuHelpContents = new ToolStripMenuItem { Text = "&Help Contents", ShortcutKeys = Keys.F1 };
            mnuAbout = new ToolStripMenuItem { Text = "&About MDRed" };
            mnuHelp.DropDownItems.AddRange(new ToolStripItem[] { mnuHelpContents, new ToolStripSeparator(), mnuAbout });

            menuStrip.Items.AddRange(new ToolStripItem[] { mnuFile, mnuContent, mnuCartridge, mnuHelp });
            menuStrip.Name = "menuStrip";

            // tool bar
            toolStrip = new ToolStrip { GripStyle = ToolStripGripStyle.Hidden, Name = "toolStrip" };
            btnNew = ToolButton("New", "New cartridge (Ctrl+N)");
            btnOpen = ToolButton("Open", "Open an .mdr file (Ctrl+O)");
            btnSave = ToolButton("Save", "Save the cartridge (Ctrl+S)");
            sepA = new ToolStripSeparator();
            btnAdd = ToolButton("Add file", "Add files from disk (Ctrl+A)");
            btnExport = ToolButton("Export", "Save the selected file to disk (Ctrl+E)");
            btnEdit = ToolButton("Edit", "Edit the contents of the selected file (Ctrl+Enter)");
            btnRename = ToolButton("Rename", "Rename the selected file (F2)");
            btnDelete = ToolButton("Delete", "Delete the selected file (Delete)");
            toolStrip.Items.AddRange(new ToolStripItem[] { btnNew, btnOpen, btnSave, sepA, btnAdd, btnExport, btnEdit, btnRename, btnDelete });

            // status bar
            statusStrip = new StatusStrip { Name = "statusStrip" };
            lblCart = new ToolStripStatusLabel { BorderSides = ToolStripStatusLabelBorderSides.Right, BorderStyle = Border3DStyle.Etched };
            lblFiles = new ToolStripStatusLabel { BorderSides = ToolStripStatusLabelBorderSides.Right, BorderStyle = Border3DStyle.Etched };
            lblFree = new ToolStripStatusLabel { BorderSides = ToolStripStatusLabelBorderSides.Right, BorderStyle = Border3DStyle.Etched };
            lblBad = new ToolStripStatusLabel { BorderSides = ToolStripStatusLabelBorderSides.Right, BorderStyle = Border3DStyle.Etched };
            lblMsg = new ToolStripStatusLabel { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
            statusStrip.Items.AddRange(new ToolStripItem[] { lblCart, lblFiles, lblFree, lblBad, lblMsg });

            // main split: file list | (block map over contents)
            // left column: file list over the block map; right: the file preview (the large area)
            splitMain = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Vertical, Panel1MinSize = 340, Name = "splitMain" };
            splitRight = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, Name = "splitRight" };
            splitMain.Panel1.Controls.Add(splitRight);

            // file list
            dgvFiles = new DataGridView
            {
                Name = "dgvFiles",
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                MultiSelect = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                RowHeadersVisible = false,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.None,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
            };
            lblFilesHeader = Header("Files on the cartridge");
            splitRight.Panel1.Controls.Add(dgvFiles);
            splitRight.Panel1.Controls.Add(lblFilesHeader);

            // block map and legend
            blockMap = new BlockMap { Name = "blockMap", Dock = DockStyle.Fill };
            panelLegend = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 32, WrapContents = false, Padding = new Padding(0, 4, 0, 0) };
            lgFree = Swatch("free", Color.White, Color.Black);
            lgOk = Swatch("used, OK", Color.FromArgb(120, 200, 110), Color.Black);
            lgBad = Swatch("used, bad checksum", Color.FromArgb(220, 60, 60), Color.White);
            lgSelected = Swatch("selected file", Color.FromArgb(40, 100, 230), Color.White);
            panelLegend.Controls.AddRange(new Control[] { lgFree, lgOk, lgBad, lgSelected });
            lblMapHeader = Header("Block map (sector numbers 1-254)");
            splitRight.Panel2.Padding = new Padding(8, 0, 8, 0);
            splitRight.Panel2.Controls.Add(blockMap);
            splitRight.Panel2.Controls.Add(panelLegend);
            splitRight.Panel2.Controls.Add(lblMapHeader);

            // contents
            txtContents = new TextBox
            {
                Name = "txtContents",
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Both,
                WordWrap = false,
                Font = new Font("Consolas", 9.5F),
                BackColor = Color.White,
            };
            cmbView = new ComboBox
            {
                Name = "cmbView",
                DropDownStyle = ComboBoxStyle.DropDownList,
                Dock = DockStyle.Right,
                Width = 110,
            };
            cmbView.Items.AddRange(new object[] { "Text", "Hex" });
            cmbView.SelectedIndex = 0;
            lblContentsHeader = Header("File contents");
            lblContentsHeader.Dock = DockStyle.Fill;   // beside the Text/Hex selector, not above it
            panelContentsBar = new Panel { Dock = DockStyle.Top, Height = 30, Padding = new Padding(0, 2, 0, 0) };
            panelContentsBar.Controls.Add(cmbView);
            panelContentsBar.Controls.Add(lblContentsHeader);
            splitMain.Panel2.Padding = new Padding(8, 0, 8, 8);
            splitMain.Panel2.Controls.Add(txtContents);
            splitMain.Panel2.Controls.Add(panelContentsBar);

            // form
            SuspendLayout();
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(1120, 720);
            WindowState = FormWindowState.Maximized;   // the block map needs the full height
            MinimumSize = new Size(900, 600);
            Font = new Font("Segoe UI", 9F);
            Icon = (Icon)resources.GetObject("$this.Icon");
            MainMenuStrip = menuStrip;
            StartPosition = FormStartPosition.CenterScreen;
            Text = "MDRed Microdrive Editor";
            Controls.Add(splitMain);
            Controls.Add(statusStrip);
            Controls.Add(toolStrip);
            Controls.Add(menuStrip);
            ResumeLayout(false);
            PerformLayout();
        }

        private static ToolStripButton ToolButton(string text, string tip) => new ToolStripButton
        {
            Text = text,
            ToolTipText = tip,
            DisplayStyle = ToolStripItemDisplayStyle.Text,
        };

        private static Label Header(string text) => new Label
        {
            Text = text,
            Dock = DockStyle.Top,
            Height = 26,
            Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft,
        };

        private static Label Swatch(string text, Color back, Color fore) => new Label
        {
            Text = " " + text + " ",
            AutoSize = true,
            BackColor = back,
            ForeColor = fore,
            BorderStyle = BorderStyle.FixedSingle,
            Margin = new Padding(0, 0, 8, 0),
            Padding = new Padding(2),
        };

        #endregion
    }
}
