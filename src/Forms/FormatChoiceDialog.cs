namespace MDRed
{
    /// <summary>Asks which Microdrive format a new cartridge should use: Spectrum MDR or QL MDV.</summary>
    internal sealed class FormatChoiceDialog : Form
    {
        /// <summary>True for MDV (QL), false for MDR (Spectrum).</summary>
        public bool IsMdv { get; private set; }

        public FormatChoiceDialog()
        {
            Text = "New cartridge";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(380, 110);

            var label = new Label
            {
                Text = "Which format should the new cartridge use?",
                Location = new Point(12, 14),
                AutoSize = true,
            };
            var mdr = new Button { Text = "Spectrum MDR", Location = new Point(20, 56), Size = new Size(110, 30) };
            var mdv = new Button { Text = "QL MDV", Location = new Point(140, 56), Size = new Size(110, 30) };
            var cancel = new Button { Text = "Cancel", Location = new Point(260, 56), Size = new Size(100, 30) };
            mdr.Click += (_, _) => { IsMdv = false; DialogResult = DialogResult.OK; };
            mdv.Click += (_, _) => { IsMdv = true; DialogResult = DialogResult.OK; };
            cancel.Click += (_, _) => DialogResult = DialogResult.Cancel;
            AcceptButton = mdr;
            CancelButton = cancel;

            Controls.AddRange(new Control[] { label, mdr, mdv, cancel });
        }
    }
}
