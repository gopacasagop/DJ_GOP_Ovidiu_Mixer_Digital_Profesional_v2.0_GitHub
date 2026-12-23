using System;
using System.Drawing;
using System.Windows.Forms;
using DJGopMixer.Audio;
using DJGopMixer.Forms;
using DJGopMixer.Models;

namespace DJGopMixer.Controls
{
    public class OutputChannelStrip : Panel
    {
        private readonly AudioEngine _engine;
        public AudioDeviceInfo Device { get; }
        private readonly OutputCardSettings _cfg;

        private readonly Panel _statusLed;
        private readonly Label _lblName;
        private readonly Button _btnEqToggle;
        private readonly Button _btnEqEdit;
        private readonly Button _btnDuckToggle;
        private readonly ComboBox _cmbDuckPct;
        private readonly ReactiveGlowPanel _meterBox;
        private readonly StudioVuMeter _vuL;
        private readonly StudioVuMeter _vuR;
        private readonly StudioFader _fader;
        private readonly StudioBalanceSlider _balance;
        private readonly Label _lblVol;
        private readonly Button _btnMute;
        private readonly Button _btnApps;

        private bool _lastMuted;
        private bool _lastDucked;
        private string _lastAppText = "";
        private ColorTheme _theme;

        public OutputChannelStrip(AudioEngine engine, AudioDeviceInfo device, ColorTheme theme)
        {
            _engine = engine;
            Device = device;
            _theme = theme;
            _cfg = engine.Settings.GetOrCreateOutput(device.Id);

            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);

            Dock = DockStyle.Fill;
            Margin = new Padding(2);
            BackColor = device.IsActive ? Color.FromArgb(20, 27, 42) : Color.FromArgb(14, 17, 24);
            BorderStyle = BorderStyle.FixedSingle;

            var header = new Panel
            {
                Dock = DockStyle.Top,
                Height = 46,
                BackColor = device.IsActive
                    ? (device.IsGpuHdmi ? Color.FromArgb(20, 18, 34) : Color.FromArgb(12, 18, 30))
                    : Color.FromArgb(18, 20, 26)
            };

            _statusLed = new Panel
            {
                Size = new Size(7, 7),
                Location = new Point(5, 5),
                BackColor = device.IsActive ? Color.FromArgb(34, 197, 94) : Color.FromArgb(100, 116, 139)
            };

            string slotTag = device.IsGpuHdmi ? $"HDMI {device.SlotNumber}" : $"PLACA {device.SlotNumber}";
            var lblIdx = new Label
            {
                Text = slotTag + (device.IsActive ? "" : " (OFF)"),
                Location = new Point(15, 2),
                Size = new Size(120, 13),
                Font = new Font("Consolas", 6.6f, FontStyle.Bold),
                ForeColor = device.IsActive
                    ? (device.IsGpuHdmi ? Color.FromArgb(192, 132, 252) : theme.Primary)
                    : Color.FromArgb(100, 116, 139)
            };

            string displayName = string.IsNullOrWhiteSpace(_cfg.CustomName) ? device.Name : _cfg.CustomName;
            _lblName = new Label
            {
                Text = displayName,
                Location = new Point(3, 15),
                Size = new Size(120, 29),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Font = new Font("Segoe UI", 6.6f, FontStyle.Bold),
                ForeColor = device.IsActive ? Color.White : Color.FromArgb(100, 116, 139),
                Cursor = Cursors.Hand
            };
            var tt = new ToolTip();
            tt.SetToolTip(_lblName, $"{device.Name}\n(Dublu-click pentru redenumire)");
            _lblName.DoubleClick += (s, e) => PromptRename();

            header.Controls.Add(_statusLed);
            header.Controls.Add(lblIdx);
            header.Controls.Add(_lblName);

            // Top controls panel (EQ + DUCK)
            var topCtrl = new Panel { Dock = DockStyle.Top, Height = 46, Padding = new Padding(3, 2, 3, 2) };

            _btnEqToggle = MakeBtn("", 0, 0, 60, 20);
            _btnEqToggle.Enabled = device.IsActive;
            _btnEqToggle.Click += (s, e) =>
            {
                _cfg.EqEnabled = !_cfg.EqEnabled;
                StyleEqBtn();
                _engine.UpdateOutputEq(device.Id);
            };

            _btnEqEdit = MakeBtn("EQ", 62, 0, 34, 20);
            _btnEqEdit.Enabled = device.IsActive;
            _btnEqEdit.BackColor = Color.FromArgb(15, 118, 110);
            _btnEqEdit.Click += (s, e) => OpenEqDialog();

            _btnDuckToggle = MakeBtn("", 0, 22, 50, 20);
            _btnDuckToggle.Enabled = device.IsActive;
            _btnDuckToggle.Click += (s, e) =>
            {
                _cfg.DuckingEnabled = !_cfg.DuckingEnabled;
                StyleDuckBtn();
                _engine.SaveSettings();
            };

            _cmbDuckPct = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = Color.FromArgb(15, 23, 42),
                ForeColor = Color.FromArgb(253, 224, 71),
                Font = new Font("Consolas", 6.8f, FontStyle.Bold),
                Enabled = device.IsActive
            };
            int[] pcts = { 5, 10, 15, 20, 25, 30, 35 };
            foreach (int p in pcts) _cmbDuckPct.Items.Add($"{p}%");
            int selIdx = Array.IndexOf(pcts, _cfg.DuckingTargetPercent);
            _cmbDuckPct.SelectedIndex = selIdx >= 0 ? selIdx : 2;
            _cmbDuckPct.SelectedIndexChanged += (s, e) =>
            {
                if (_cmbDuckPct.SelectedIndex >= 0)
                {
                    _cfg.DuckingTargetPercent = pcts[_cmbDuckPct.SelectedIndex];
                    _engine.SaveSettings();
                }
            };

            topCtrl.Controls.AddRange(new Control[] { _btnEqToggle, _btnEqEdit, _btnDuckToggle, _cmbDuckPct });
            topCtrl.Resize += (s, e) =>
            {
                int w = topCtrl.ClientSize.Width - 6;
                int eqEditW = Math.Clamp(w / 3, 28, 38);
                _btnEqToggle.SetBounds(3, 2, Math.Max(20, w - eqEditW - 2), 20);
                _btnEqEdit.SetBounds(3 + _btnEqToggle.Width + 2, 2, eqEditW, 20);

                int cmbW = Math.Clamp(w / 2 - 4, 38, 48);
                _btnDuckToggle.SetBounds(3, 24, Math.Max(20, w - cmbW - 2), 20);
                _cmbDuckPct.SetBounds(3 + _btnDuckToggle.Width + 2, 24, cmbW, 20);
            };

            // Bottom controls panel (Vol %, Balance, Mute, Apps)
            var botCtrl = new Panel { Dock = DockStyle.Bottom, Height = 82, Padding = new Padding(3, 2, 3, 2) };

            float initVol = device.IsActive ? engine.GetDeviceVolume(device.Id, true) : 0f;
            _lblVol = new Label
            {
                Text = device.IsActive ? $"{(int)Math.Round(initVol * 100)}%" : "--%",
                Dock = DockStyle.Top,
                Height = 14,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Consolas", 8f, FontStyle.Bold),
                ForeColor = theme.Primary
            };

            _balance = new StudioBalanceSlider
            {
                Dock = DockStyle.Top,
                Height = 16,
                Enabled = device.IsActive,
                Value = _cfg.Balance,
                AccentColor = theme.Primary
            };
            _balance.ValueChanged += (s, b) =>
            {
                _engine.SetOutputBalance(device.Id, b);
                _engine.SaveSettings();
            };

            _btnMute = MakeBtn("MUTE", 3, 33, 100, 21);
            _btnMute.Dock = DockStyle.Top;
            _btnMute.Enabled = device.IsActive;
            _btnMute.Click += (s, e) =>
            {
                bool cur = _engine.GetDeviceMute(device.Id, true);
                _engine.SetDeviceMute(device.Id, true, !cur);
                UpdateMuteStyle(!cur);
            };

            var spacer = new Panel { Dock = DockStyle.Top, Height = 2 };

            _btnApps = MakeBtn("Aplicatii (0)", 3, 56, 100, 22);
            _btnApps.Dock = DockStyle.Top;
            _btnApps.Enabled = device.IsActive;
            _btnApps.BackColor = Color.FromArgb(16, 48, 42);
            _btnApps.ForeColor = Color.FromArgb(110, 231, 183);
            _btnApps.Font = new Font("Segoe UI", 6.8f, FontStyle.Bold);
            _btnApps.Click += (s, e) =>
            {
                using var f = new AppSessionsForm(_engine, device.Id, _lblName.Text);
                f.ShowDialog(FindForm());
            };

            // Add in reverse DockStyle.Top order
            botCtrl.Controls.Add(_btnApps);
            botCtrl.Controls.Add(spacer);
            botCtrl.Controls.Add(_btnMute);
            botCtrl.Controls.Add(_balance);
            botCtrl.Controls.Add(_lblVol);

            // Center reactive glow meter box
            _meterBox = new ReactiveGlowPanel
            {
                Dock = DockStyle.Fill,
                GlowEnabled = engine.Settings.ReactiveBorderGlow && device.IsActive
            };

            _vuL = new StudioVuMeter { ChannelLabel = "L" };
            _vuR = new StudioVuMeter { ChannelLabel = "R" };
            _fader = new StudioFader
            {
                AccentColor = theme.Primary,
                Enabled = device.IsActive,
                Value = initVol
            };
            // Fix CS8602: _lblVol is already initialized above
            _fader.ValueChanged += (s, v) =>
            {
                _lblVol.Text = $"{(int)Math.Round(v * 100)}%";
                _engine.SetDeviceVolume(device.Id, true, v);
            };

            _meterBox.Controls.Add(_vuL);
            _meterBox.Controls.Add(_fader);
            _meterBox.Controls.Add(_vuR);
            _meterBox.Resize += (s, e) => LayoutMeters();

            // Correct Dock order: Fill first, then Bottom, then Top
            Controls.Add(_meterBox);
            Controls.Add(botCtrl);
            Controls.Add(topCtrl);
            Controls.Add(header);

            StyleEqBtn();
            StyleDuckBtn();
            _lastMuted = device.IsActive && engine.GetDeviceMute(device.Id, true);
            UpdateMuteStyle(_lastMuted);
        }

        public void OpenEqDialog()
        {
            using var f = new EqForm(_engine, Device.Id, _lblName.Text);
            f.ShowDialog(FindForm());
            StyleEqBtn();
        }

        private void PromptRename()
        {
            using var dlg = new RenameDialog(_cfg.CustomName ?? Device.Name, Device.Name);
            if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
            {
                _cfg.CustomName = string.IsNullOrWhiteSpace(dlg.EnteredName) ? null : dlg.EnteredName;
                _lblName.Text = _cfg.CustomName ?? Device.Name;
                _engine.SaveSettings();
            }
        }

        private void LayoutMeters()
        {
            int w = _meterBox.ClientSize.Width;
            int h = Math.Max(40, _meterBox.ClientSize.Height - 6);
            int vuW = Math.Clamp(w / 6, 10, 15);
            int fadW = Math.Clamp(w / 3, 24, 38);
            int gap = Math.Clamp((w - vuW * 2 - fadW) / 4, 2, 10);
            int totalW = vuW * 2 + fadW + gap * 2;
            int startX = Math.Max(2, (w - totalW) / 2);

            _vuL.SetBounds(startX, 3, vuW, h);
            _fader.SetBounds(startX + vuW + gap, 3, fadW, h);
            _vuR.SetBounds(startX + vuW + gap + fadW + gap, 3, vuW, h);
        }

        public void ApplyTheme(ColorTheme theme, bool glowEnabled)
        {
            _theme = theme;
            _fader.AccentColor = theme.Primary;
            _balance.AccentColor = theme.Primary;
            _lblVol.ForeColor = theme.Primary;
            _meterBox.GlowEnabled = glowEnabled && Device.IsActive;
            _fader.Invalidate();
            _balance.Invalidate();
        }

        public void UpdateFromSnapshot(in LiveMeterSnapshot snap)
        {
            if (!Device.IsActive) return;
            _vuL.SetLevel(snap.Left);
            _vuR.SetLevel(snap.Right);

            float peak = MathF.Max(snap.Left, snap.Right);
            float glow = peak > 0.01f ? MathF.Pow(Math.Clamp(peak, 0f, 1f), 0.65f) : 0f;
            _meterBox.SetGlow(_theme.Glow, glow);

            if (snap.Ducked != _lastDucked)
            {
                _lastDucked = snap.Ducked;
                _statusLed.BackColor = snap.Ducked ? Color.FromArgb(250, 204, 21) : Color.FromArgb(34, 197, 94);
            }

            if (snap.Muted != _lastMuted)
            {
                _lastMuted = snap.Muted;
                UpdateMuteStyle(snap.Muted);
            }

            string appTxt = !string.IsNullOrEmpty(snap.TopAppName)
                ? $"{snap.TopAppName}" + (snap.AppCount > 1 ? $" (+{snap.AppCount - 1})" : "")
                : $"Aplicatii ({snap.AppCount})";

            if (appTxt != _lastAppText)
            {
                _lastAppText = appTxt;
                _btnApps.Text = appTxt;
            }
        }

        private void StyleEqBtn()
        {
            _btnEqToggle.Text = _cfg.EqEnabled ? "ON" : "OFF";
            _btnEqToggle.BackColor = _cfg.EqEnabled ? Color.FromArgb(8, 145, 178) : Color.FromArgb(30, 41, 59);
        }

        private void StyleDuckBtn()
        {
            _btnDuckToggle.Text = _cfg.DuckingEnabled ? "DK:ON" : "DK:OFF";
            _btnDuckToggle.BackColor = _cfg.DuckingEnabled ? Color.FromArgb(180, 83, 9) : Color.FromArgb(30, 41, 59);
        }

        private void UpdateMuteStyle(bool muted)
        {
            _btnMute.Text = muted ? "MUTED" : "MUTE";
            _btnMute.BackColor = muted ? Color.FromArgb(185, 28, 28) : Color.FromArgb(35, 46, 66);
        }

        private static Button MakeBtn(string text, int x, int y, int w, int h)
        {
            return new Button
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(w, h),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(30, 41, 59),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 6.8f, FontStyle.Bold)
            };
        }
    }
}
