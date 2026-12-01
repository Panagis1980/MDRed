namespace MDRed
{
    /// <summary>A small dialog asking for one Microdrive name (file or cartridge).</summary>
    internal sealed class NameDialog : Form
    {
        private readonly TextBox box = new();

        /// <summary>The name typed, trimmed.</summary>
        public string Value => box.Text.Trim();

        public NameDialog(string title, string prompt, string initial, int maxLength = 10)
        {
            Text = title;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(340, 125);

            var label = new Label { Text = prompt, Location = new Point(12, 14), AutoSize = true };
            box.Location = new Point(12, 38);
            box.Width = 316;
            box.MaxLength = maxLength;
            box.Text = initial;

            var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Location = new Point(172, 80), Size = new Size(75, 28) };
            var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Location = new Point(253, 80), Size = new Size(75, 28) };
            AcceptButton = ok;
            CancelButton = cancel;

            Controls.AddRange(new Control[] { label, box, ok, cancel });
        }
    }
}
