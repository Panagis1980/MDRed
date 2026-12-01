namespace MDRed
{
    /// <summary>Short help for the main window.</summary>
    internal sealed class HelpForm : Form
    {
        private const string HelpText =
@"MDRed - Microdrive (.mdr) editor

OPEN AND SAVE
  File > Open (Ctrl+O) opens an .mdr image. You can also drop an .mdr file on the window.
  File > Save (Ctrl+S) saves it; Save As writes a new file.
  New (Ctrl+N) starts a blank cartridge.

FILES
  Content > Add File (Ctrl+A) adds files from disk. Names on the cartridge are the file names,
  up to 10 characters. You can also drop files on the window.
  Export File (Ctrl+E) saves a file from the cartridge to disk.
  Edit File Contents (Ctrl+Enter) changes the text of a file. It must fit in the free blocks.
  Rename File (F2) and Delete (Delete key) act on the selected file.

CARTRIDGE
  Cartridge > Rename Cartridge gives the cartridge a new name (up to 10 characters).

BLOCK MAP
  White = free block. Green = used, checksums OK. Red = used, a checksum is wrong.
  Blue = blocks of the selected file. Click a block to select the file that uses it.

Save writes new checksums only for the blocks you changed. Blocks that were already bad stay red.";

        public HelpForm()
        {
            Text = "MDRed help";
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(640, 480);
            var box = new RichTextBox
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                BorderStyle = BorderStyle.None,
                Font = new Font("Segoe UI", 10F),
                Text = HelpText,
                BackColor = SystemColors.Window,
            };
            Controls.Add(box);
        }
    }
}
