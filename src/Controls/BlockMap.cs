using MDRed.Classes;

namespace MDRed
{
    /// <summary>
    /// The block map: the 254 blocks of a cartridge as a 16 x 16 grid, numbered 1-254 by sector number.
    /// White = free, green = used and checksums OK, red = used and a checksum is wrong,
    /// blue = blocks of the selected file. Clicking a block selects the file that uses it.
    /// </summary>
    internal sealed class BlockMap : Control
    {
        private const int Columns = 16;
        private const int Rows = 16;   // 254 blocks: the last row is partly empty

        private static readonly Color FreeColor = Color.White;
        private static readonly Color OkColor = Color.FromArgb(120, 200, 110);
        private static readonly Color BadColor = Color.FromArgb(220, 60, 60);
        private static readonly Color SelectedColor = Color.FromArgb(40, 100, 230);

        private readonly ToolTip tip = new();
        private readonly int[] state = new int[MDCartridge.BlockCount];   // 0 free, 1 OK, 2 bad
        private readonly bool[] selected = new bool[MDCartridge.BlockCount];
        private MDCartridge? cart;
        private string lastTip = "";

        /// <summary>Raised with the block number (1-254) when a block is clicked.</summary>
        public event Action<int>? BlockClicked;

        public BlockMap()
        {
            DoubleBuffered = true;
            BackColor = Color.White;
        }

        /// <summary>
        /// Size of one block in pixels: as large as fits the control, so the whole grid is always visible.
        /// </summary>
        private int Cell => Math.Max(10, Math.Min(ClientSize.Width / Columns, ClientSize.Height / Rows));

        /// <summary>Shows the cartridge; <paramref name="selectedFile"/> is the index in FileList, or -1.</summary>
        public void Update(MDCartridge c, int selectedFile)
        {
            cart = c;
            Array.Fill(state, 0);
            Array.Fill(selected, false);

            foreach (var s in c.Sectors)
            {
                int i = s.HDNUMB - 1;
                if (i >= 0 && i < state.Length)
                {
                    state[i] = s.IsFree ? 0 : s.ChecksumsOk ? 1 : 2;
                }
            }

            if (selectedFile >= 0 && selectedFile < c.FileList.Count)
            {
                foreach (int k in c.FileList[selectedFile].SectorList)
                {
                    int i = k >= 0 ? c.Sectors[k].HDNUMB - 1 : -1;
                    if (i >= 0 && i < selected.Length)
                    {
                        selected[i] = true;
                    }
                }
            }
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            for (int i = 0; i < MDCartridge.BlockCount; i++)
            {
                var rect = CellRect(i);
                Color fill = selected[i] ? SelectedColor
                    : state[i] == 0 ? FreeColor
                    : state[i] == 1 ? OkColor
                    : BadColor;
                using (var brush = new SolidBrush(fill))
                {
                    g.FillRectangle(brush, rect);
                }
                g.DrawRectangle(Pens.Gray, rect);

                Color text = selected[i] || state[i] == 2 ? Color.White : Color.Black;
                TextRenderer.DrawText(g, (i + 1).ToString(), Font, rect, text,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            int n = BlockAt(e.Location);
            if (n > 0 && e.Button == MouseButtons.Left)
            {
                BlockClicked?.Invoke(n);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int n = BlockAt(e.Location);
            string text = n > 0 && cart != null ? Describe(cart, n) : "";
            if (text != lastTip)
            {
                lastTip = text;
                tip.SetToolTip(this, text);
            }
        }

        private Rectangle CellRect(int i) =>
            new Rectangle((i % Columns) * Cell, (i / Columns) * Cell, Cell, Cell);

        /// <summary>The block number (1-254) under a point, or 0.</summary>
        private int BlockAt(Point p)
        {
            if (p.X < 0 || p.Y < 0)
            {
                return 0;
            }
            int col = p.X / Cell, row = p.Y / Cell;
            if (col >= Columns || row >= Rows)
            {
                return 0;
            }
            int i = row * Columns + col;
            return i < MDCartridge.BlockCount ? i + 1 : 0;
        }

        private static string Describe(MDCartridge c, int blockNumber)
        {
            int si = c.SectorIndexOfBlock(blockNumber);
            if (si < 0)
            {
                return $"Block {blockNumber}";
            }
            var s = c.Sectors[si];
            if (s.IsFree)
            {
                return $"Block {blockNumber}: free";
            }
            int fi = c.FileIndexOfSector(si);
            string owner = fi >= 0 ? c.FileList[fi].DisplayName : "no file";
            return $"Block {blockNumber}: {owner}" + (s.ChecksumsOk ? "" : " (checksum BAD)");
        }
    }
}
