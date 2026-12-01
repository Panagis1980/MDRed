using MDRed.Classes;
using System.Text;

namespace MDRed
{
    /// <summary>
    /// Edits the text of a file. The text is shown as Latin-1 with ZX Spectrum line ends (CR) turned
    /// into line breaks; <see cref="Result"/> converts them back, so the bytes round-trip unchanged.
    /// </summary>
    internal sealed class EditFileForm : Form
    {
        private readonly TextBox box = new();
        private readonly Label info = new();

        /// <summary>The edited contents as bytes (read after the dialog returns OK).</summary>
        public byte[] Result => ToBytes(box.Text);

        // A text box cannot show a zero byte (it ends the text there), so control codes are shown as
        // placeholders in the private-use range U+F700..U+F7FF and turned back into the same byte on save.
        private const int PlaceholderBase = 0xF700;

        private static string ToDisplay(byte[] content)
        {
            var sb = new StringBuilder(content.Length + 16);
            foreach (byte b in content)
            {
                if (b == 13)
                {
                    sb.Append("\r\n");                         // ZX Spectrum line end
                }
                else if (b == 10 || b == 9 || (b >= 32 && b != 127))
                {
                    sb.Append((char)b);
                }
                else
                {
                    sb.Append((char)(PlaceholderBase + b));
                }
            }
            return sb.ToString();
        }

        private static byte[] ToBytes(string text)
        {
            var bytes = new List<byte>(text.Length);
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                {
                    bytes.Add(13);                             // a line break in the box is the Spectrum CR
                    i++;
                }
                else if (c >= PlaceholderBase && c <= PlaceholderBase + 255)
                {
                    bytes.Add((byte)(c - PlaceholderBase));
                }
                else if (c < 256)
                {
                    bytes.Add((byte)c);
                }
                else
                {
                    bytes.Add((byte)'?');                      // a character that cannot be stored
                }
            }
            return bytes.ToArray();
        }

        public EditFileForm(string fileName, byte[] content)
        {
            Text = $"Edit file contents - {fileName}";
            StartPosition = FormStartPosition.CenterParent;
            MinimumSize = new Size(600, 420);
            ClientSize = new Size(720, 480);

            box.Multiline = true;
            box.ScrollBars = ScrollBars.Both;
            box.WordWrap = false;
            box.AcceptsTab = true;
            box.Font = new Font("Consolas", 10F);
            box.Dock = DockStyle.Fill;
            box.Text = ToDisplay(content);
            box.SelectionStart = 0;          // nothing selected: a key press must not overwrite the text
            box.SelectionLength = 0;
            box.TextChanged += (_, _) => UpdateInfo();

            // bottom bar: the size on the left; Save and Cancel docked on the right, so they are always visible
            var bottom = new Panel { Dock = DockStyle.Bottom, Height = 48 };
            info.AutoSize = true;
            info.Location = new Point(10, 14);
            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                Width = 250,
                FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(6, 8, 6, 0),
            };
            var ok = new Button { Text = "Save changes", DialogResult = DialogResult.OK, Size = new Size(120, 28), Margin = new Padding(6, 0, 0, 0) };
            var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Size = new Size(90, 28), Margin = new Padding(6, 0, 0, 0) };
            buttons.Controls.Add(ok);       // right-to-left flow: the first added is the rightmost button
            buttons.Controls.Add(cancel);
            bottom.Controls.Add(buttons);
            bottom.Controls.Add(info);

            AcceptButton = ok;              // Enter saves
            CancelButton = cancel;          // Esc discards

            Controls.Add(box);
            Controls.Add(bottom);
            UpdateInfo();
        }

        private void UpdateInfo()
        {
            int bytes = ToBytes(box.Text).Length;
            int blocks = (bytes + Sector.DataLen - 1) / Sector.DataLen;
            info.Text = $"{bytes} bytes, {blocks} block(s)";
        }
    }
}
