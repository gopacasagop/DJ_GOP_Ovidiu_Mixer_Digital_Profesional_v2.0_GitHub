using System;
using System.Drawing;
using System.Windows.Forms;

namespace DJGopMixer.Forms
{
    public class RenameDialog : Form
    {
        public string EnteredName => _txt.Text.Trim();
        private readonly TextBox _txt;

        public RenameDialog(string currentName, string originalName)
        {
            Text = "Redenumește eticheta";
            Size = new Size(380, 155);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.FromArgb(16, 22, 36);
            ForeColor = Color.White;

            var lbl = new Label
            {
                Text = $"Original Windows: {originalName}",
                Location = new Point(12, 10),
                Size = new Size(340, 20),
                AutoEllipsis = true,
                Font = new Font("Segoe UI", 8f, FontStyle.Italic),
                ForeColor = Color.FromArgb(148, 163, 184)
            };

            _txt = new TextBox
            {
                Text = currentName,
                Location = new Point(12, 36),
                Size = new Size(340, 26),
                BackColor = Color.FromArgb(10, 14, 22),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
            };

            var btnReset = new Button
            {
                Text = "Resetează",
                Location = new Point(12, 74),
                Size = new Size(90, 28),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(40, 52, 72),
                ForeColor = Color.White
            };
            btnReset.Click += (s, e) => { _txt.Text = ""; DialogResult = DialogResult.OK; };

            var btnOk = new Button
            {
                Text = "Salvează",
                DialogResult = DialogResult.OK,
                Location = new Point(182, 74),
                Size = new Size(82, 28),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(8, 145, 178),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold)
            };

            var btnCancel = new Button
            {
                Text = "Anulează",
                DialogResult = DialogResult.Cancel,
                Location = new Point(270, 74),
                Size = new Size(82, 28),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(40, 52, 72),
                ForeColor = Color.White
            };

            AcceptButton = btnOk;
            CancelButton = btnCancel;

            Controls.AddRange(new Control[] { lbl, _txt, btnReset, btnOk, btnCancel });
        }
    }
}
