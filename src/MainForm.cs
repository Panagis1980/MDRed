using MDRed.Classes;
using System.ComponentModel;
using System.Text;

namespace MDRed
{
    /// <summary>The file list, block map, file contents, menus and tool bar of MDRed.</summary>
    public partial class MainForm : Form
    {
        private const string AppName = "MDRed";
        private readonly MDCartridge cart = new();
        private readonly BindingList<FileRow> rows = new();
        private string? filePath;

        /// <summary>The format of a cartridge that has no file yet (chosen with File > New).</summary>
        private bool newCartridgeIsMdv;

        /// <summary>The format a cartridge is saved in: an opened file keeps its format; a new one uses the choice made with New.</summary>
        private bool SaveAsMdv => filePath != null ? IsMdv(filePath) : newCartridgeIsMdv;

        /// <param name="openPath">An .mdr file to open at start-up, or null for a blank cartridge.</param>
        public MainForm(string? openPath = null)
        {
            InitializeComponent();

            dgvFiles.DataSource = rows;
            dgvFiles.Columns["Name"].FillWeight = 40;
            dgvFiles.Columns["Size"].FillWeight = 18;
            dgvFiles.Columns["Blocks"].FillWeight = 16;
            dgvFiles.Columns["Status"].FillWeight = 26;
            dgvFiles.Columns["Size"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            dgvFiles.Columns["Blocks"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            dgvFiles.Columns["Status"].DefaultCellStyle.ForeColor = Color.Firebrick;

            mnuNew.Click += (_, _) => NewCartridge();
            btnNew.Click += (_, _) => NewCartridge();
            mnuOpen.Click += (_, _) => OpenDialog();
            btnOpen.Click += (_, _) => OpenDialog();
            mnuSave.Click += (_, _) => SaveCartridge();
            btnSave.Click += (_, _) => SaveCartridge();
            mnuSaveAs.Click += (_, _) => SaveCartridgeAs();
            mnuExit.Click += (_, _) => Close();

            mnuAdd.Click += (_, _) => AddFilesDialog();
            btnAdd.Click += (_, _) => AddFilesDialog();
            mnuExport.Click += (_, _) => ExportSelected();
            btnExport.Click += (_, _) => ExportSelected();
            mnuEdit.Click += (_, _) => EditSelected();
            btnEdit.Click += (_, _) => EditSelected();
            mnuRenameFile.Click += (_, _) => RenameSelected();
            btnRename.Click += (_, _) => RenameSelected();
            mnuDelete.Click += (_, _) => DeleteSelected();
            btnDelete.Click += (_, _) => DeleteSelected();

            mnuRenameCart.Click += (_, _) => RenameCartridge();
            mnuFormat.Click += (_, _) => FormatCartridge();
            mnuHelpContents.Click += (_, _) => new HelpForm().ShowDialog(this);
            mnuAbout.Click += (_, _) => ShowAbout();

            dgvFiles.SelectionChanged += (_, _) => UpdateViews();
            dgvFiles.KeyDown += (_, e) => { if (e.KeyCode == Keys.Delete) DeleteSelected(); };
            cmbView.SelectedIndexChanged += (_, _) => UpdateViews();
            blockMap.BlockClicked += SelectFileOfBlock;

            DragEnter += MainForm_DragEnter;
            DragDrop += MainForm_DragDrop;

            Shown += (_, _) =>
            {
                splitMain.SplitterDistance = 370;
                splitRight.Panel1MinSize = 120;
                splitRight.Panel2MinSize = 300;
                AdjustBlockMapSpace();
                EnableDragDrop();
            };
            Resize += (_, _) => AdjustBlockMapSpace();

            RefreshFiles(-1);
            if (openPath != null && File.Exists(openPath))
            {
                Shown += (_, _) => OpenPath(openPath);
            }
        }

        // ---------- commands ----------

        private void NewCartridge()
        {
            if (!ConfirmDiscard())
            {
                return;
            }
            using var choice = new FormatChoiceDialog();
            if (choice.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }
            newCartridgeIsMdv = choice.IsMdv;
            cart.New("Empty", newCartridgeIsMdv);
            filePath = null;
            RefreshFiles(-1);
            SetMessage(newCartridgeIsMdv ? "New blank QL MDV cartridge." : "New blank Spectrum MDR cartridge.");
        }

        private void OpenDialog()
        {
            if (!ConfirmDiscard())
            {
                return;
            }
            using var ofd = new OpenFileDialog { Filter = "Microdrive images (*.mdr;*.mdv)|*.mdr;*.mdv|Spectrum MDR (*.mdr)|*.mdr|QL MDV (*.mdv)|*.mdv|All files (*.*)|*.*" };
            if (ofd.ShowDialog(this) == DialogResult.OK)
            {
                OpenPath(ofd.FileName);
            }
        }

        private void OpenPath(string path)
        {
            try
            {
                if (IsMdv(path))
                {
                    List<string> skipped = cart.OpenMdv(path);
                    filePath = path;
                    RefreshFiles(0);
                    SetMessage(cart.FileList.Count == 0
                        ? $"Opened {Path.GetFileName(path)} (QL MDV): no files on this cartridge."
                        : $"Opened {Path.GetFileName(path)} (QL MDV).");
                    if (skipped.Count > 0)
                    {
                        // notes: names shortened for MDR, and anything that was not loaded
                        bool anyLost = skipped.Any(s => s.Contains("not loaded") || s.Contains("not written") || s.Contains("truncated") || s.Contains("skipped"));
                        MessageBox.Show(this,
                            "Notes on opening the QL image:\n\n" + string.Join("\n", skipped.Take(30)),
                            AppName, MessageBoxButtons.OK, anyLost ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
                    }
                    return;
                }

                List<int> bad = cart.Open(path);
                filePath = path;
                RefreshFiles(0);
                SetMessage($"Opened {Path.GetFileName(path)}.");
                if (bad.Count > 0)
                {
                    string list = string.Join(", ", bad.Take(40)) + (bad.Count > 40 ? ", ..." : "");
                    MessageBox.Show(this,
                        $"{bad.Count} block(s) fail their checksum: {list}.\n\n" +
                        "They are shown in red on the block map. The data is kept as it is in the file.",
                        AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            catch (Exception ex)
            {
                ShowError(ex);
            }
        }

        private void SaveCartridge()
        {
            if (filePath == null)
            {
                SaveCartridgeAs();
            }
            else
            {
                WriteCartridge(filePath);
            }
        }

        private void SaveCartridgeAs()
        {
            // a cartridge keeps its format: the dialog offers only that one
            string ext = SaveAsMdv ? ".mdv" : ".mdr";
            using var sfd = new SaveFileDialog
            {
                Filter = SaveAsMdv ? "QL Microdrive image (*.mdv)|*.mdv" : "Spectrum Microdrive image (*.mdr)|*.mdr",
                DefaultExt = ext.TrimStart('.'),
                AddExtension = true,
                FileName = filePath != null ? Path.GetFileName(filePath) : cart.HDNAME.TrimEnd() + ext,
                Title = SaveAsMdv ? "Save as QL MDV" : "Save as Spectrum MDR",
            };
            if (sfd.ShowDialog(this) == DialogResult.OK)
            {
                WriteCartridge(sfd.FileName);
            }
        }

        private static bool IsMdv(string path) => Path.GetExtension(path).Equals(".mdv", StringComparison.OrdinalIgnoreCase);

        private static bool IsMdr(string path) => Path.GetExtension(path).Equals(".mdr", StringComparison.OrdinalIgnoreCase);

        /// <summary>Saves to a path, as MDV for .mdv and as MDR otherwise. Returns false if the save failed.</summary>
        private bool WriteCartridge(string path)
        {
            // a cartridge is saved only in its own format; the two are never mixed
            if (IsMdv(path) != SaveAsMdv)
            {
                ShowError(new InvalidOperationException(SaveAsMdv
                    ? "This cartridge is QL MDV: save it with the .mdv extension."
                    : "This cartridge is Spectrum MDR: save it with the .mdr extension."));
                return false;
            }
            try
            {
                if (IsMdv(path))
                {
                    var (files, blocks) = MdvFormat.Save(cart, path);
                    filePath = path;
                    cart.MarkSaved();
                    SetMessage($"Saved {Path.GetFileName(path)} as QL MDV: {files} file(s), {blocks} blocks.");
                }
                else
                {
                    cart.Save(path);
                    filePath = path;
                    SetMessage($"Saved {Path.GetFileName(path)}.");
                }
                UpdateViews();
                return true;
            }
            catch (Exception ex)
            {
                ShowError(ex);
                return false;
            }
        }

        /// <summary>
        /// Erases the cartridge in memory after two confirmations: the warning, then typing FORMAT.
        /// Nothing on disk changes until the cartridge is saved.
        /// </summary>
        private void FormatCartridge()
        {
            if (cart.WriteProtection != 0)
            {
                ShowError(new InvalidOperationException("This cartridge is write-protected and cannot be formatted."));
                return;
            }

            using var nameDialog = new NameDialog("Format cartridge", "New cartridge name (up to 10 characters):", cart.HDNAME.TrimEnd());
            if (nameDialog.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }
            string name;
            try
            {
                name = MDCartridge.CheckName(nameDialog.Value);
            }
            catch (ArgumentException ex)
            {
                ShowError(ex);
                return;
            }

            int files = cart.FileList.Count;
            string which = files == 0
                ? "The cartridge has no files."
                : $"{files} file(s) will be erased: " +
                  string.Join(", ", cart.FileList.Take(8).Select(f => f.DisplayName)) + (files > 8 ? ", ..." : "") + ".";
            string unsaved = cart.Dirty ? "\nThere are unsaved changes too; they are lost as well." : "";
            var answer = MessageBox.Show(this,
                "FORMAT ERASES ALL DATA ON THIS CARTRIDGE.\n\n" + which + "\n\nThe data cannot be recovered" + unsaved +
                "\n\nThe file on disk is only changed when you save. Format now?",
                "Format cartridge - WARNING", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
            if (answer != DialogResult.Yes)
            {
                SetMessage("Format cancelled.");
                return;
            }

            using var confirm = new NameDialog("Confirm format", "Type FORMAT (in capitals) to erase the cartridge:", "");
            if (confirm.ShowDialog(this) != DialogResult.OK || confirm.Value != "FORMAT")
            {
                SetMessage("Format cancelled: FORMAT was not typed.");
                return;
            }

            try
            {
                cart.Format(name);
                RefreshFiles(-1);
                SetMessage($"Cartridge formatted as {name}. Save to keep it.");
            }
            catch (Exception ex)
            {
                ShowError(ex);
            }
        }

        private void AddFilesDialog()
        {
            using var ofd = new OpenFileDialog { Multiselect = true, Filter = "All files (*.*)|*.*", Title = "Add files to the cartridge" };
            if (ofd.ShowDialog(this) == DialogResult.OK)
            {
                AddFiles(ofd.FileNames);
            }
        }

        private void AddFiles(IEnumerable<string> paths)
        {
            var errors = new List<string>();
            int added = 0;
            foreach (string p in paths)
            {
                try
                {
                    cart.AddFile(p);
                    added++;
                }
                catch (Exception ex)
                {
                    errors.Add($"{Path.GetFileName(p)}: {ex.Message}");
                }
            }

            RefreshFiles(cart.FileList.Count - 1);
            SetMessage($"Added {added} file(s).");
            if (errors.Count > 0)
            {
                MessageBox.Show(this, string.Join("\n", errors), AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void ExportSelected()
        {
            int sel = SelectedFile;
            if (sel < 0)
            {
                return;
            }
            using var sfd = new SaveFileDialog
            {
                FileName = cart.FileList[sel].DisplayName,
                Filter = "All files (*.*)|*.*",
                Title = "Export file",
            };
            if (sfd.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }
            try
            {
                cart.ExportFile(sel, sfd.FileName);
                SetMessage($"Exported {cart.FileList[sel].DisplayName} to {Path.GetFileName(sfd.FileName)}.");
            }
            catch (Exception ex)
            {
                ShowError(ex);
            }
        }

        private void EditSelected()
        {
            int sel = SelectedFile;
            if (sel < 0)
            {
                return;
            }
            try
            {
                string name = cart.FileList[sel].DisplayName;
                using var dlg = new EditFileForm(name, cart.GetFileBytes(sel));
                if (dlg.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }
                cart.ReplaceFileContent(sel, dlg.Result);
                RefreshFiles(sel);
                SetMessage($"{name} updated.");
            }
            catch (Exception ex)
            {
                ShowError(ex);
            }
        }

        private void RenameSelected()
        {
            int sel = SelectedFile;
            if (sel < 0)
            {
                return;
            }
            int maxLength = cart.IsMdv ? MDCartridge.QlNameMax : MDCartridge.MdrNameMax;
            using var dlg = new NameDialog("Rename file", $"New name (up to {maxLength} characters):", cart.FileList[sel].DisplayName, maxLength);
            if (dlg.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }
            try
            {
                cart.RenameFile(sel, dlg.Value);
                RefreshFiles(sel);
                SetMessage($"Renamed to {dlg.Value}.");
            }
            catch (Exception ex)
            {
                ShowError(ex);
            }
        }

        private void DeleteSelected()
        {
            int sel = SelectedFile;
            if (sel < 0)
            {
                return;
            }
            string name = cart.FileList[sel].DisplayName;
            if (MessageBox.Show(this, $"Delete '{name}'? Its blocks will become free.", "Delete file",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            {
                return;
            }
            cart.DeleteFile(sel);
            RefreshFiles(sel);
            SetMessage($"Deleted {name}.");
        }

        private void RenameCartridge()
        {
            using var dlg = new NameDialog("Rename cartridge", "Cartridge name (up to 10 characters):", cart.HDNAME.TrimEnd());
            if (dlg.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }
            try
            {
                cart.RenameCartridge(dlg.Value);
                SetMessage($"Cartridge renamed to {dlg.Value}.");
                UpdateViews();
            }
            catch (Exception ex)
            {
                ShowError(ex);
            }
        }

        private void ShowAbout()
        {
            MessageBox.Show(this,
                $"MDRed Microdrive Editor\nVersion {Application.ProductVersion}\n\n" +
                "Opens, edits and saves ZX Spectrum Microdrive (.mdr) cartridges, " +
                "for use with Fuse, vDrive and Interface 1.",
                "About MDRed", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void SelectFileOfBlock(int blockNumber)
        {
            int si = cart.SectorIndexOfBlock(blockNumber);
            int fi = si >= 0 ? cart.FileIndexOfSector(si) : -1;
            if (fi < 0)
            {
                SetMessage($"Block {blockNumber} is free or belongs to no file.");
                return;
            }
            RefreshFiles(fi);
        }

        // ---------- saving and discarding ----------

        /// <summary>Asks to save unsaved changes. Returns false if the user cancelled.</summary>
        private bool ConfirmDiscard()
        {
            if (!cart.Dirty)
            {
                return true;
            }
            var answer = MessageBox.Show(this, "The cartridge has unsaved changes. Save them first?", AppName,
                MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (answer == DialogResult.Cancel)
            {
                return false;
            }
            if (answer == DialogResult.Yes)
            {
                if (filePath == null)
                {
                    string ext = newCartridgeIsMdv ? ".mdv" : ".mdr";
                    using var sfd = new SaveFileDialog
                    {
                        Filter = newCartridgeIsMdv ? "QL Microdrive image (*.mdv)|*.mdv" : "Spectrum Microdrive image (*.mdr)|*.mdr",
                        DefaultExt = ext.TrimStart('.'),
                        AddExtension = true,
                        FileName = cart.HDNAME.TrimEnd() + ext,
                    };
                    if (sfd.ShowDialog(this) != DialogResult.OK)
                    {
                        return false;
                    }
                    return WriteCartridge(sfd.FileName);
                }
                return WriteCartridge(filePath);
            }
            return true;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!ConfirmDiscard())
            {
                e.Cancel = true;
            }
            base.OnFormClosing(e);
        }

        // ---------- drag and drop ----------

        /// <summary>
        /// Gives the block map the height it needs (16 rows plus its header and legend) and the rest of
        /// the left column to the file list. Runs on show and on every resize.
        /// </summary>
        private void AdjustBlockMapSpace()
        {
            const int mapNeeds = 16 * 22 + 70;   // 16 rows of 22 px, header and legend
            if (splitRight.Height <= 0)
            {
                return;
            }
            int distance = splitRight.Height - mapNeeds;
            splitRight.SplitterDistance = Math.Clamp(distance, splitRight.Panel1MinSize, splitRight.Height - splitRight.Panel2MinSize);
        }

        /// <summary>
        /// Registers the window as a drop target. Done once the window exists: registering while the
        /// form is being built can fail ("DragDrop registration did not succeed"), and drag and drop is
        /// only a convenience, so a failure is ignored and the menus still work.
        /// </summary>
        private void EnableDragDrop()
        {
            try
            {
                AllowDrop = true;
            }
            catch (Exception)
            {
                AllowDrop = false;
            }
        }

        private void MainForm_DragEnter(object? sender, DragEventArgs e)
        {
            e.Effect = e.Data != null && e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        }

        private void MainForm_DragDrop(object? sender, DragEventArgs e)
        {
            if (e.Data?.GetData(DataFormats.FileDrop) is not string[] dropped)
            {
                return;
            }
            var files = dropped.Where(File.Exists).ToArray();
            if (files.Length == 1 && (IsMdr(files[0]) || IsMdv(files[0])))
            {
                if (ConfirmDiscard())
                {
                    OpenPath(files[0]);
                }
            }
            else if (files.Length > 0)
            {
                AddFiles(files);
            }
        }

        // ---------- display ----------

        private int SelectedFile => dgvFiles.CurrentRow?.Index ?? -1;

        /// <summary>Rebuilds the file list and selects a row (clamped to the list).</summary>
        private void RefreshFiles(int select)
        {
            rows.Clear();
            for (int i = 0; i < cart.FileList.Count; i++)
            {
                var f = cart.FileList[i];
                rows.Add(new FileRow(cart.DisplayNameOf(i), f.FileSize, f.Blocks, f.Complete ? "" : "missing blocks"));
            }
            if (rows.Count > 0)
            {
                int row = Math.Clamp(select, 0, rows.Count - 1);
                dgvFiles.ClearSelection();
                dgvFiles.Rows[row].Selected = true;
                dgvFiles.CurrentCell = dgvFiles.Rows[row].Cells[0];
            }
            UpdateViews();
        }

        /// <summary>Refreshes the map, the contents, the status bar and the enabled commands.</summary>
        private void UpdateViews()
        {
            int sel = SelectedFile;
            if (sel < 0 || sel >= cart.FileList.Count)
            {
                sel = -1;
            }
            blockMap.Update(cart, sel);
            ShowContents(sel);
            UpdateStatus();
            SetFileCommands(sel >= 0);
        }

        private void ShowContents(int sel)
        {
            if (sel < 0)
            {
                txtContents.Text = "";
                return;
            }
            var f = cart.FileList[sel];
            if (!f.Complete)
            {
                txtContents.Text = "This file has missing blocks and cannot be shown.";
                return;
            }
            byte[] data = cart.GetFileBytes(sel);
            txtContents.Text = cmbView.SelectedIndex == 1 ? HexDump(data) : AsText(data);
            lblContentsHeader.Text = $"File contents: {f.DisplayName} ({data.Length} bytes)";
        }

        private void UpdateStatus()
        {
            lblCart.Text = $"Cartridge: {cart.HDNAME.TrimEnd()}";
            lblFiles.Text = $"Files: {cart.FileList.Count}";
            lblFree.Text = $"Free blocks: {cart.FreeBlockCount} of {MDCartridge.BlockCount}";
            int bad = cart.Sectors.Count(s => !s.IsFree && !s.ChecksumsOk);
            lblBad.Text = bad == 0 ? "Checksums OK" : $"Bad checksums: {bad}";
            lblBad.ForeColor = bad == 0 ? Color.DarkGreen : Color.Firebrick;
            Text = $"{AppName} - {(filePath == null ? "untitled" : Path.GetFileName(filePath))}{(cart.Dirty ? " *" : "")}";
        }

        private void SetFileCommands(bool on)
        {
            mnuExport.Enabled = mnuEdit.Enabled = mnuRenameFile.Enabled = mnuDelete.Enabled = on;
            btnExport.Enabled = btnEdit.Enabled = btnRename.Enabled = btnDelete.Enabled = on;
        }

        private void SetMessage(string text) => lblMsg.Text = text;

        private void ShowError(Exception ex) =>
            MessageBox.Show(this, ex.Message, AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);

        /// <summary>Hex dump: offset, 16 bytes in hex, then the printable characters.</summary>
        private static string HexDump(byte[] data)
        {
            var sb = new StringBuilder();
            for (int off = 0; off < data.Length; off += 16)
            {
                sb.Append(off.ToString("X4")).Append("  ");
                for (int i = 0; i < 16; i++)
                {
                    sb.Append(off + i < data.Length ? data[off + i].ToString("X2") + " " : "   ");
                }
                sb.Append(' ');
                for (int i = 0; i < 16 && off + i < data.Length; i++)
                {
                    byte c = data[off + i];
                    sb.Append(c >= 32 && c < 127 ? (char)c : '.');
                }
                sb.AppendLine();
            }
            return sb.ToString();
        }

        /// <summary>Text view: printable characters and line ends (CR becomes a line break); others as dots.</summary>
        private static string AsText(byte[] data)
        {
            var sb = new StringBuilder(data.Length + 16);
            foreach (byte c in data)
            {
                if (c == 13)
                {
                    sb.Append("\r\n");
                }
                else if (c == 9 || c == 10 || (c >= 32 && c < 127))
                {
                    sb.Append((char)c);
                }
                else
                {
                    sb.Append('.');
                }
            }
            return sb.ToString();
        }

        /// <summary>One row of the file list.</summary>
        public record FileRow(string Name, int Size, int Blocks, string Status);
    }
}
