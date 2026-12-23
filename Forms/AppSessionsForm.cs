using System;
using System.Drawing;
using System.Windows.Forms;
using DJGopMixer.Audio;

namespace DJGopMixer.Forms
{
    public class AppSessionsForm : Form
    {
        private readonly AudioEngine _engine;
        private readonly string _outputId;
        private readonly FlowLayoutPanel _listPanel;

        public AppSessionsForm(AudioEngine engine, string outputId, string outputName)
        {
            _engine = engine;
            _outputId = outputId;

            Text = $"Aplicații audio — {outputName}";
            Size = new Size(460, 380);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.FromArgb(14, 19, 30);
            ForeColor = Color.White;

            var lbl = new Label
            {
                Text = $"VOLUM PER APLICAȚIE — {outputName}",
                Dock = DockStyle.Top,
                Height = 32,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(52, 211, 153),
                BackColor = Color.FromArgb(10, 14, 22)
            };
            Controls.Add(lbl);

            var btnRefresh = new Button
            {
                Text = "Actualizează lista de aplicații",
                Dock = DockStyle.Bottom,
                Height = 30,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(30, 41, 59),
                ForeColor = Color.White
            };
            btnRefresh.Click += (s, e) => LoadSessions();
            Controls.Add(btnRefresh);

            _listPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                Padding = new Padding(8)
            };
            Controls.Add(_listPanel);
            _listPanel.BringToFront();

            LoadSessions();
        }

        private void LoadSessions()
        {
            _listPanel.Controls.Clear();
            var sessions = _engine.GetAppSessions(_outputId);
            if (sessions.Count == 0)
            {
                _listPanel.Controls.Add(new Label
                {
                    Text = "Nicio aplicație nu folosește această placă de sunet în acest moment.",
                    AutoSize = true,
                    ForeColor = Color.FromArgb(148, 163, 184),
                    Padding = new Padding(10)
                });
                return;
            }

            foreach (var s in sessions)
            {
                var row = new Panel
                {
                    Width = 415,
                    Height = 62,
                    BackColor = Color.FromArgb(22, 30, 46),
                    Margin = new Padding(0, 0, 0, 6)
                };

                var lblName = new Label
                {
                    Text = (s.IsActive ? "[ACTIV] " : "") + s.DisplayName,
                    Location = new Point(8, 5),
                    Size = new Size(340, 18),
                    AutoEllipsis = true,
                    Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                    ForeColor = s.IsActive ? Color.FromArgb(110, 231, 183) : Color.FromArgb(148, 163, 184)
                };

                var lblPct = new Label
                {
                    Text = $"{(int)Math.Round(s.Volume * 100)}%",
                    Location = new Point(352, 5),
                    Size = new Size(50, 18),
                    TextAlign = ContentAlignment.MiddleRight,
                    Font = new Font("Consolas", 8.5f, FontStyle.Bold),
                    ForeColor = Color.FromArgb(56, 189, 248)
                };

                var tb = new TrackBar
                {
                    Minimum = 0,
                    Maximum = 100,
                    Value = (int)Math.Clamp(Math.Round(s.Volume * 100), 0, 100),
                    TickStyle = TickStyle.None,
                    Location = new Point(6, 26),
                    Size = new Size(320, 28)
                };
                int pid = s.ProcessId;
                bool isSys = s.IsSystemSounds;
                tb.Scroll += (sender, e) =>
                {
                    lblPct.Text = $"{tb.Value}%";
                    _engine.SetAppSessionVolume(_outputId, pid, isSys, tb.Value / 100f);
                };

                bool muted = s.Mute;
                var btnMute = new Button
                {
                    Text = muted ? "MUTED" : "MUTE",
                    Location = new Point(332, 26),
                    Size = new Size(72, 26),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = muted ? Color.FromArgb(185, 28, 28) : Color.FromArgb(40, 52, 72),
                    ForeColor = Color.White,
                    Font = new Font("Segoe UI", 7.5f, FontStyle.Bold)
                };
                btnMute.Click += (sender, e) =>
                {
                    muted = !muted;
                    btnMute.Text = muted ? "MUTED" : "MUTE";
                    btnMute.BackColor = muted ? Color.FromArgb(185, 28, 28) : Color.FromArgb(40, 52, 72);
                    _engine.SetAppSessionMute(_outputId, pid, isSys, muted);
                };

                row.Controls.AddRange(new Control[] { lblName, lblPct, tb, btnMute });
                _listPanel.Controls.Add(row);
            }
        }
    }
}
