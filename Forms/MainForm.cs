using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using DJGopMixer.Audio;
using DJGopMixer.Controls;
using DJGopMixer.Models;

namespace DJGopMixer.Forms
{
    public class MainForm : Form
    {
        private readonly AudioEngine _engine = new();
        private readonly TableLayoutPanel _inputsGrid;
        private readonly TableLayoutPanel _outputsGrid;
        private readonly Button _btnShowUnplugged;
        private readonly Button _btnGlowToggle;
        private readonly ComboBox _cmbTheme;
        private readonly Label _lblStatus;
        private readonly Label _lblOutHdr;
        private readonly Label _lblMicTalk;
        private readonly System.Windows.Forms.Timer _uiTimer;
        private readonly SplitContainer _split;

        private readonly List<InputChannelStrip> _inputStrips = new();
        private readonly List<OutputChannelStrip> _outputStrips = new();
        private bool _lastMicTalking;

        // Win32 dragging & 8-edge resizing
        private const int WM_NCLBUTTONDOWN = 0xA1;
        private const int WM_NCHITTEST = 0x84;
        private const int HTCAPTION = 2;
        private const int HTLEFT = 10, HTRIGHT = 11, HTTOP = 12, HTTOPLEFT = 13, HTTOPRIGHT = 14, HTBOTTOM = 15, HTBOTTOMLEFT = 16, HTBOTTOMRIGHT = 17;
        [DllImport("user32.dll")] private static extern bool ReleaseCapture();
        [DllImport("user32.dll")] private static extern int SendMessage(IntPtr hWnd, int Msg, int wParam, int lParam);

        public MainForm()
        {
            Text = "DJ GOP Ovidiu Mixer Digital Profesional";
            Size = new Size(1280, 760);
            MinimumSize = new Size(680, 480);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.None;
            BackColor = Color.FromArgb(10, 14, 22);
            ForeColor = Color.White;
            DoubleBuffered = true;
            Padding = new Padding(2); // subtle resize border

            // Title Bar
            var titleBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 42,
                BackColor = Color.FromArgb(8, 11, 18),
                Padding = new Padding(10, 0, 4, 0)
            };
            titleBar.MouseDown += DragWindow;
            titleBar.DoubleClick += (s, e) => ToggleMaximize();

            var lblTitle = new Label
            {
                Text = "DJ GOP Ovidiu Mixer Digital Profesional",
                AutoSize = true,
                Location = new Point(12, 4),
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                ForeColor = Color.FromArgb(56, 189, 248)
            };
            lblTitle.MouseDown += DragWindow;

            var lblCredit = new Label
            {
                Text = "Creat și dezvoltat de GOP Ovidiu • Decembrie 2026 • Nativ Windows v2.1 (60 FPS)",
                AutoSize = true,
                Location = new Point(14, 24),
                Font = new Font("Segoe UI", 7.2f),
                ForeColor = Color.FromArgb(148, 163, 184)
            };
            lblCredit.MouseDown += DragWindow;

            var winBtns = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                Width = 120,
                FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(0, 7, 2, 0)
            };

            var btnClose = MakeWinBtn("X", Color.FromArgb(185, 28, 28));
            btnClose.Click += (s, e) => Close();
            var btnMax = MakeWinBtn("[]", Color.FromArgb(30, 41, 59));
            btnMax.Click += (s, e) => ToggleMaximize();
            var btnMin = MakeWinBtn("_", Color.FromArgb(30, 41, 59));
            btnMin.Click += (s, e) => WindowState = FormWindowState.Minimized;

            winBtns.Controls.AddRange(new Control[] { btnClose, btnMax, btnMin });
            titleBar.Controls.AddRange(new Control[] { lblTitle, lblCredit, winBtns });

            // Toolbar
            var toolbar = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 36,
                BackColor = Color.FromArgb(15, 21, 34),
                Padding = new Padding(8, 4, 8, 2),
                WrapContents = false
            };

            _btnShowUnplugged = MakeToolBtn("", 155);
            StyleUnpluggedBtn();
            _btnShowUnplugged.Click += (s, e) =>
            {
                _engine.Settings.ShowUnplugged = !_engine.Settings.ShowUnplugged;
                _engine.SaveSettings();
                StyleUnpluggedBtn();
                ReloadMixer();
            };

            var btnRefresh = MakeToolBtn("Reincarca", 82);
            btnRefresh.Click += (s, e) => ReloadMixer();

            var btnEqMenu = MakeToolBtn("EQ 10 Benzi", 90);
            btnEqMenu.BackColor = Color.FromArgb(15, 118, 110);
            btnEqMenu.Click += (s, e) => ShowEqSelectorMenu(btnEqMenu);

            var btnWinRec = MakeToolBtn("Sunet Windows", 105);
            btnWinRec.Click += (s, e) => { try { System.Diagnostics.Process.Start("control", "mmsys.cpl,,0"); } catch { } };

            _btnGlowToggle = MakeToolBtn("", 92);
            StyleGlowBtn();
            _btnGlowToggle.Click += (s, e) =>
            {
                _engine.Settings.ReactiveBorderGlow = !_engine.Settings.ReactiveBorderGlow;
                _engine.SaveSettings();
                StyleGlowBtn();
                ApplyCurrentTheme();
            };

            _cmbTheme = new ComboBox
            {
                Width = 148,
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = Color.FromArgb(15, 23, 42),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 7.8f, FontStyle.Bold),
                Margin = new Padding(0, 3, 8, 0)
            };
            foreach (var t in MixerThemes.All) _cmbTheme.Items.Add(t.Name);
            _cmbTheme.SelectedIndex = Math.Clamp(_engine.Settings.ColorThemeIndex, 0, MixerThemes.All.Length - 1);
            _cmbTheme.SelectedIndexChanged += (s, e) =>
            {
                _engine.Settings.ColorThemeIndex = _cmbTheme.SelectedIndex;
                _engine.SaveSettings();
                ApplyCurrentTheme();
            };

            var cmbThresh = new ComboBox
            {
                Width = 72,
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = Color.FromArgb(15, 23, 42),
                ForeColor = Color.FromArgb(253, 224, 71),
                Font = new Font("Segoe UI", 7.6f),
                Margin = new Padding(0, 3, 6, 0)
            };
            cmbThresh.Items.AddRange(new object[] { "Sensibil", "Normal", "Mediu", "Tare" });
            cmbThresh.SelectedIndex = 1;
            cmbThresh.SelectedIndexChanged += (s, e) =>
            {
                float[] vals = { 0.04f, 0.08f, 0.15f, 0.25f };
                _engine.Settings.DuckingMicThreshold = vals[cmbThresh.SelectedIndex];
                _engine.SaveSettings();
            };

            _lblMicTalk = new Label
            {
                Text = "MIC: LINISTE",
                AutoSize = true,
                Padding = new Padding(4, 6, 4, 0),
                Font = new Font("Consolas", 8f, FontStyle.Bold),
                ForeColor = Color.FromArgb(100, 116, 139)
            };

            toolbar.Controls.AddRange(new Control[]
            {
                _btnShowUnplugged, btnRefresh, btnEqMenu, btnWinRec, _btnGlowToggle, _cmbTheme, cmbThresh, _lblMicTalk
            });

            // Status bar
            var statusBar = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 22,
                BackColor = Color.FromArgb(8, 11, 18),
                Padding = new Padding(10, 0, 10, 0)
            };
            _lblStatus = new Label
            {
                Text = "Pregătit.",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI", 7.6f),
                ForeColor = Color.FromArgb(148, 163, 184)
            };
            statusBar.Controls.Add(_lblStatus);

            // SplitContainer: Top = Inputs, Bottom = Outputs (NO vertical scrollbars, strips scale cleanly!)
            _split = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Horizontal,
                SplitterWidth = 4,
                BackColor = Color.FromArgb(30, 41, 59),
                Panel1MinSize = 25,
                Panel2MinSize = 25
            };

            var lblInHdr = new Label
            {
                Text = "  INTRARI / RECORDING (Microfoane, Line-In / AUX, Stereo Mix)",
                Dock = DockStyle.Top,
                Height = 20,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI", 7.8f, FontStyle.Bold),
                ForeColor = Color.FromArgb(251, 191, 36),
                BackColor = Color.FromArgb(16, 20, 34)
            };
            _inputsGrid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                RowCount = 1,
                BackColor = Color.FromArgb(12, 16, 26),
                Padding = new Padding(2)
            };
            _inputsGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            _split.Panel1.Controls.Add(_inputsGrid);
            _split.Panel1.Controls.Add(lblInHdr);

            _lblOutHdr = new Label
            {
                Text = "  IESIRI / PLACI DE SUNET (0/10 reale)",
                Dock = DockStyle.Top,
                Height = 20,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI", 7.8f, FontStyle.Bold),
                ForeColor = Color.FromArgb(56, 189, 248),
                BackColor = Color.FromArgb(14, 22, 36)
            };
            _outputsGrid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                RowCount = 1,
                BackColor = Color.FromArgb(10, 14, 24),
                Padding = new Padding(2)
            };
            _outputsGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            _split.Panel2.Controls.Add(_outputsGrid);
            _split.Panel2.Controls.Add(_lblOutHdr);

            Controls.Add(_split);
            Controls.Add(statusBar);
            Controls.Add(toolbar);
            Controls.Add(titleBar);

            // 60 FPS lightweight UI timer (only reads cached snapshots, zero COM calls!)
            _uiTimer = new System.Windows.Forms.Timer { Interval = 16 };
            _uiTimer.Tick += (s, e) =>
            {
                bool talking = _engine.IsMicTalking;
                if (talking != _lastMicTalking)
                {
                    _lastMicTalking = talking;
                    _lblMicTalk.Text = talking ? "MIC: DUCKING!" : "MIC: LINISTE";
                    _lblMicTalk.ForeColor = talking ? Color.FromArgb(250, 204, 21) : Color.FromArgb(100, 116, 139);
                }

                foreach (var strip in _inputStrips)
                    strip.UpdateFromSnapshot(_engine.GetInputSnapshot(strip.Device.Id));
                foreach (var strip in _outputStrips)
                    strip.UpdateFromSnapshot(_engine.GetOutputSnapshot(strip.Device.Id));
            };

            Load += (s, e) =>
            {
                try
                {
                    int h = _split.Height;
                    if (h > 420)
                    {
                        _split.Panel1MinSize = 160;
                        _split.Panel2MinSize = 190;
                    }
                    int desired = (int)(h * 0.45f);
                    int minD = _split.Panel1MinSize;
                    int maxD = Math.Max(minD, h - _split.Panel2MinSize - _split.SplitterWidth);
                    _split.SplitterDistance = Math.Clamp(desired, minD, maxD);
                }
                catch { }
                ReloadMixer();
                _uiTimer.Start();
            };

            FormClosing += (s, e) =>
            {
                _uiTimer.Stop();
                _engine.SaveSettings();
                _engine.Dispose();
            };
        }

        private void ShowEqSelectorMenu(Control anchor)
        {
            var menu = new ContextMenuStrip { BackColor = Color.FromArgb(18, 24, 38), ForeColor = Color.White };
            var activeStrips = _outputStrips.Where(s => s.Device.IsActive).ToList();
            if (activeStrips.Count == 0)
            {
                menu.Items.Add("Nicio placă activă").Enabled = false;
            }
            else
            {
                foreach (var st in activeStrips)
                {
                    var cfg = _engine.Settings.GetOrCreateOutput(st.Device.Id);
                    string name = string.IsNullOrWhiteSpace(cfg.CustomName) ? st.Device.Name : cfg.CustomName;
                    var item = new ToolStripMenuItem($"{(cfg.EqEnabled ? "[ON] " : "[OFF] ")}{name}");
                    item.Click += (s, e) => st.OpenEqDialog();
                    menu.Items.Add(item);
                }
            }
            menu.Show(anchor, new Point(0, anchor.Height));
        }

        private void ToggleMaximize()
        {
            WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_NCHITTEST && WindowState == FormWindowState.Normal)
            {
                base.WndProc(ref m);
                long lp = m.LParam.ToInt64();
                int sx = unchecked((short)(lp & 0xFFFF));
                int sy = unchecked((short)((lp >> 16) & 0xFFFF));
                Point pos = PointToClient(new Point(sx, sy));
                const int grip = 8;
                bool left = pos.X <= grip;
                bool right = pos.X >= ClientSize.Width - grip;
                bool top = pos.Y <= grip;
                bool bottom = pos.Y >= ClientSize.Height - grip;

                if (top && left) m.Result = (IntPtr)HTTOPLEFT;
                else if (top && right) m.Result = (IntPtr)HTTOPRIGHT;
                else if (bottom && left) m.Result = (IntPtr)HTBOTTOMLEFT;
                else if (bottom && right) m.Result = (IntPtr)HTBOTTOMRIGHT;
                else if (left) m.Result = (IntPtr)HTLEFT;
                else if (right) m.Result = (IntPtr)HTRIGHT;
                else if (top) m.Result = (IntPtr)HTTOP;
                else if (bottom) m.Result = (IntPtr)HTBOTTOM;
                return;
            }
            base.WndProc(ref m);
        }

        private void DragWindow(object? sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                ReleaseCapture();
                SendMessage(Handle, WM_NCLBUTTONDOWN, HTCAPTION, 0);
            }
        }

        private void StyleUnpluggedBtn()
        {
            bool on = _engine.Settings.ShowUnplugged;
            _btnShowUnplugged.Text = on ? "Neconectate: ON" : "Neconectate: OFF";
            _btnShowUnplugged.BackColor = on ? Color.FromArgb(14, 116, 144) : Color.FromArgb(30, 41, 59);
        }

        private void StyleGlowBtn()
        {
            bool on = _engine.Settings.ReactiveBorderGlow;
            _btnGlowToggle.Text = on ? "Lumini: ON" : "Lumini: OFF";
            _btnGlowToggle.BackColor = on ? Color.FromArgb(126, 34, 206) : Color.FromArgb(30, 41, 59);
        }

        private void ApplyCurrentTheme()
        {
            var theme = MixerThemes.Get(_engine.Settings.ColorThemeIndex);
            bool glow = _engine.Settings.ReactiveBorderGlow;
            foreach (var s in _outputStrips) s.ApplyTheme(theme, glow);
            foreach (var s in _inputStrips) s.ApplyTheme(theme, glow);
        }

        private void ReloadMixer()
        {
            _inputsGrid.SuspendLayout();
            _outputsGrid.SuspendLayout();
            _inputsGrid.Controls.Clear();
            _outputsGrid.Controls.Clear();
            _inputsGrid.ColumnStyles.Clear();
            _outputsGrid.ColumnStyles.Clear();
            _inputStrips.Clear();
            _outputStrips.Clear();

            var (realOutputs, hdmiOutputs, inputs) = _engine.RefreshDevices(_engine.Settings.ShowUnplugged);
            var allOutputs = realOutputs.Concat(hdmiOutputs).ToList();
            var theme = MixerThemes.Get(_engine.Settings.ColorThemeIndex);

            _inputsGrid.ColumnCount = Math.Max(1, inputs.Count);
            float inPct = 100f / _inputsGrid.ColumnCount;
            for (int i = 0; i < inputs.Count; i++)
            {
                _inputsGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, inPct));
                var strip = new InputChannelStrip(_engine, inputs[i], allOutputs, theme);
                _inputStrips.Add(strip);
                _inputsGrid.Controls.Add(strip, i, 0);
            }

            _outputsGrid.ColumnCount = Math.Max(1, allOutputs.Count);
            float outPct = 100f / _outputsGrid.ColumnCount;
            for (int i = 0; i < allOutputs.Count; i++)
            {
                _outputsGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, outPct));
                var strip = new OutputChannelStrip(_engine, allOutputs[i], theme);
                _outputStrips.Add(strip);
                _outputsGrid.Controls.Add(strip, i, 0);
            }

            _inputsGrid.ResumeLayout();
            _outputsGrid.ResumeLayout();

            _lblOutHdr.Text = $"  IESIRI / PLACI DE SUNET — {realOutputs.Count}/10 placi reale  |  {hdmiOutputs.Count} iesiri GPU/HDMI";
            _lblStatus.Text = $"Plăci de sunet reale: {realOutputs.Count}/10 • Ieșiri GPU/HDMI: {hdmiOutputs.Count} • Intrări/Recording: {inputs.Count} • Dublu-click pe orice nume pentru redenumire.";
        }

        private static Button MakeWinBtn(string text, Color bg)
        {
            return new Button
            {
                Text = text,
                Size = new Size(34, 24),
                FlatStyle = FlatStyle.Flat,
                BackColor = bg,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Margin = new Padding(2, 0, 2, 0)
            };
        }

        private static Button MakeToolBtn(string text, int w)
        {
            return new Button
            {
                Text = text,
                Size = new Size(w, 24),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(30, 41, 59),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 7.6f, FontStyle.Bold),
                Margin = new Padding(0, 1, 5, 0)
            };
        }
    }
}
