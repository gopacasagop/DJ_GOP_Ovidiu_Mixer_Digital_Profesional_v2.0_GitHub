using System;
using System.Drawing;
using System.Windows.Forms;
using DJGopMixer.Audio;
using DJGopMixer.Models;

namespace DJGopMixer.Forms
{
    public class EqForm : Form
    {
        private readonly AudioEngine _engine;
        private readonly string _deviceId;
        private readonly OutputCardSettings _cfg;
        private readonly TrackBar[] _sliders = new TrackBar[10];
        private readonly Label[] _valLabels = new Label[10];
        private readonly Button[] _loadBtns = new Button[5];
        private readonly Button _btnPower;

        public EqForm(AudioEngine engine, string deviceId, string deviceName)
        {
            _engine = engine;
            _deviceId = deviceId;
            _cfg = engine.Settings.GetOrCreateOutput(deviceId);

            Text = $"EQ 10 Benzi — {deviceName}";
            Size = new Size(650, 400);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.FromArgb(14, 19, 30);
            ForeColor = Color.White;

            var lblTitle = new Label
            {
                Text = $"EGALIZATOR 10 BENZI — {deviceName}",
                Dock = DockStyle.Top,
                Height = 32,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                ForeColor = Color.FromArgb(56, 189, 248),
                BackColor = Color.FromArgb(10, 14, 22)
            };
            Controls.Add(lblTitle);

            var topBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 40,
                Padding = new Padding(10, 6, 10, 4),
                BackColor = Color.FromArgb(18, 24, 38)
            };

            _btnPower = MakeBtn("", 105);
            StylePowerBtn();
            _btnPower.Click += (s, e) =>
            {
                _cfg.EqEnabled = !_cfg.EqEnabled;
                StylePowerBtn();
                _engine.UpdateOutputEq(_deviceId);
            };

            var btnFlat = MakeBtn("0 dB Flat", 85);
            btnFlat.Click += (s, e) =>
            {
                for (int i = 0; i < 10; i++) _cfg.EqBands[i] = 0f;
                _cfg.ActivePresetIndex = -1;
                SyncSliders();
                UpdatePresetButtons();
                _engine.UpdateOutputEq(_deviceId);
            };

            var btnWinSound = MakeBtn("Panou Sunet Windows (Realtek)", 200);
            btnWinSound.BackColor = Color.FromArgb(37, 99, 235);
            btnWinSound.Click += (s, e) =>
            {
                try { System.Diagnostics.Process.Start("control", "mmsys.cpl,,0"); } catch { }
            };

            topBar.Controls.Add(_btnPower);
            topBar.Controls.Add(btnFlat);
            topBar.Controls.Add(btnWinSound);
            Controls.Add(topBar);
            topBar.BringToFront();

            var presetBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 38,
                Padding = new Padding(10, 4, 10, 4),
                BackColor = Color.FromArgb(14, 19, 30)
            };

            for (int i = 0; i < 5; i++)
            {
                int idx = i;
                var bLoad = MakeBtn(_cfg.Presets[i].Name, 82);
                bLoad.Click += (s, e) =>
                {
                    Array.Copy(_cfg.Presets[idx].Bands, _cfg.EqBands, 10);
                    _cfg.ActivePresetIndex = idx;
                    SyncSliders();
                    UpdatePresetButtons();
                    _engine.UpdateOutputEq(_deviceId);
                };
                _loadBtns[i] = bLoad;

                var bSave = MakeBtn("Save", 38);
                bSave.ForeColor = Color.FromArgb(251, 191, 36);
                bSave.Click += (s, e) =>
                {
                    Array.Copy(_cfg.EqBands, _cfg.Presets[idx].Bands, 10);
                    _cfg.ActivePresetIndex = idx;
                    _engine.SaveSettings();
                    UpdatePresetButtons();
                    MessageBox.Show($"Salvat în {_cfg.Presets[idx].Name}!", "EQ Preset", MessageBoxButtons.OK, MessageBoxIcon.Information);
                };

                presetBar.Controls.Add(bLoad);
                presetBar.Controls.Add(bSave);
            }
            Controls.Add(presetBar);
            presetBar.BringToFront();

            var grid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 10,
                RowCount = 3,
                Padding = new Padding(10, 6, 10, 4)
            };
            for (int i = 0; i < 10; i++)
                grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 10f));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
            grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));

            string[] freqLabels = { "31Hz", "62Hz", "125", "250", "500", "1kHz", "2kHz", "4kHz", "8kHz", "16k" };
            for (int i = 0; i < 10; i++)
            {
                int band = i;
                var lblVal = new Label
                {
                    Text = "0",
                    Dock = DockStyle.Fill,
                    TextAlign = ContentAlignment.MiddleCenter,
                    Font = new Font("Consolas", 8f),
                    ForeColor = Color.FromArgb(103, 232, 249)
                };
                _valLabels[i] = lblVal;

                var tb = new TrackBar
                {
                    Orientation = Orientation.Vertical,
                    Minimum = -12,
                    Maximum = 12,
                    TickFrequency = 3,
                    Value = (int)Math.Round(_cfg.EqBands[i]),
                    Dock = DockStyle.Fill
                };
                tb.Scroll += (s, e) =>
                {
                    _cfg.EqBands[band] = tb.Value;
                    _cfg.ActivePresetIndex = -1;
                    lblVal.Text = $"{(tb.Value > 0 ? "+" : "")}{tb.Value}";
                    UpdatePresetButtons();
                    _engine.UpdateOutputEq(_deviceId);
                };
                _sliders[i] = tb;

                var lblFreq = new Label
                {
                    Text = freqLabels[i],
                    Dock = DockStyle.Fill,
                    TextAlign = ContentAlignment.MiddleCenter,
                    Font = new Font("Segoe UI", 8f, FontStyle.Bold),
                    ForeColor = Color.FromArgb(148, 163, 184)
                };

                grid.Controls.Add(lblVal, i, 0);
                grid.Controls.Add(tb, i, 1);
                grid.Controls.Add(lblFreq, i, 2);
            }
            Controls.Add(grid);
            grid.BringToFront();

            var lblNote = new Label
            {
                Text = "EQ-ul procesează audio-ul rutat prin mixer (Mic, Line-In, Stereo Mix). Pentru EQ-ul intern al plăcii Realtek pe tot Windows-ul, apasă butonul albastru de sus (Properties -> Enhancements).",
                Dock = DockStyle.Bottom,
                Height = 32,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 7.4f, FontStyle.Italic),
                ForeColor = Color.FromArgb(148, 163, 184),
                BackColor = Color.FromArgb(10, 14, 22)
            };
            Controls.Add(lblNote);

            SyncSliders();
            UpdatePresetButtons();
        }

        private void StylePowerBtn()
        {
            _btnPower.Text = _cfg.EqEnabled ? "EQ: ON" : "EQ: OFF";
            _btnPower.BackColor = _cfg.EqEnabled ? Color.FromArgb(8, 145, 178) : Color.FromArgb(30, 41, 59);
            _btnPower.ForeColor = Color.White;
        }

        private void SyncSliders()
        {
            for (int i = 0; i < 10; i++)
            {
                int v = (int)Math.Clamp(Math.Round(_cfg.EqBands[i]), -12, 12);
                _sliders[i].Value = v;
                _valLabels[i].Text = $"{(v > 0 ? "+" : "")}{v}";
            }
        }

        private void UpdatePresetButtons()
        {
            for (int i = 0; i < 5; i++)
                _loadBtns[i].BackColor = (_cfg.ActivePresetIndex == i) ? Color.FromArgb(14, 116, 144) : Color.FromArgb(30, 41, 59);
        }

        private static Button MakeBtn(string text, int w)
        {
            return new Button
            {
                Text = text,
                Width = w,
                Height = 26,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(30, 41, 59),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 8f, FontStyle.Bold),
                Margin = new Padding(2)
            };
        }
    }
}
