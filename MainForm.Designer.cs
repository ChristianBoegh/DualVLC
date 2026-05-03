using System.Drawing;
using System.Windows.Forms;
using LibVLCSharp.WinForms;

namespace DualVLC
{
    partial class MainForm
    {
        private System.ComponentModel.IContainer? components = null;

        private VideoView _videoView1 = null!;
        private VideoView _videoView2 = null!;
        private Panel _controlPanel = null!;
        private Button btnLoad1 = null!;
        private Button btnLoad2 = null!;
        private Button btnPlay = null!;
        private Button btnPause = null!;
        private Button btnStop = null!;
        private Button btnStepBack = null!;
        private Button btnStepForward = null!;
        private Button btnReset = null!;
        private Button btnHelp = null!;
        private TableLayoutPanel _videoPanel = null!;
        private Label _label1 = null!;
        private Label _label2 = null!;
        private Label _timeLabel1 = null!;
        private Label _timeLabel2 = null!;
        private Label _infoLabel1 = null!;
        private Label _infoLabel2 = null!;

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                components?.Dispose();
            base.Dispose(disposing);
        }

        private void InitializeComponent()
        {
            SuspendLayout();

            // ── Form ────────────────────────────────────────────────
            Text = "Dual VLC Player";
            Size = new Size(1280, 780);
            MinimumSize = new Size(800, 520);
            BackColor = Color.Black;

            // ── Control panel (top bar) ─────────────────────────────
            _controlPanel = new Panel
            {
                Height = 50,
                Dock = DockStyle.Top,
                BackColor = Color.FromArgb(45, 45, 48),
                Padding = new Padding(8, 0, 8, 0)
            };

            int x = 8, y = 10, h = 30;

            btnLoad1 = MakeButton("Load Video 1", x, y, 105, h, Color.FromArgb(0, 122, 204));
            x += 115;
            btnLoad2 = MakeButton("Load Video 2", x, y, 105, h, Color.FromArgb(0, 122, 204));
            x += 135;

            btnPlay = MakeButton("▶  Play", x, y, 80, h, Color.FromArgb(60, 60, 60));
            x += 88;
            btnPause = MakeButton("⏸  Pause", x, y, 88, h, Color.FromArgb(60, 60, 60));
            x += 96;
            btnStop = MakeButton("⏹  Stop", x, y, 80, h, Color.FromArgb(60, 60, 60));
            x += 96;

            btnReset = MakeButton("↺  Reset", x, y, 82, h, Color.FromArgb(120, 80, 0));
            x += 90;
            btnStepBack = MakeButton("◀  Frame", x, y, 90, h, Color.FromArgb(80, 60, 60));
            x += 98;
            btnStepForward = MakeButton("Frame  ▶", x, y, 90, h, Color.FromArgb(60, 80, 60));
            x += 106;
            btnHelp = MakeButton("?  Help", x, y, 72, h, Color.FromArgb(80, 80, 80));

            btnLoad1.Click += btnLoad1_Click;
            btnLoad2.Click += btnLoad2_Click;
            btnPlay.Click += btnPlay_Click;
            btnPause.Click += btnPause_Click;
            btnStop.Click += btnStop_Click;
            btnReset.Click += btnReset_Click;
            btnStepBack.Click += btnStepBack_Click;
            btnStepForward.Click += btnStepForward_Click;
            btnHelp.Click += btnHelp_Click;

            _controlPanel.Controls.AddRange(new Control[]
            {
                btnLoad1, btnLoad2, btnPlay, btnPause, btnStop, btnReset, btnStepBack, btnStepForward, btnHelp
            });

            // ── Labels ──────────────────────────────────────────────
            _label1     = MakeLabel("Video 1 — not loaded", Color.FromArgb(180, 180, 180), Color.FromArgb(30, 30, 30), new Font("Segoe UI", 8f), center: true);
            _label2     = MakeLabel("Video 2 — not loaded", Color.FromArgb(180, 180, 180), Color.FromArgb(30, 30, 30), new Font("Segoe UI", 8f), center: true);
            _timeLabel1 = MakeLabel("—", Color.FromArgb(140, 200, 140), Color.FromArgb(25, 25, 25), new Font("Consolas", 8f), center: true);
            _timeLabel2 = MakeLabel("—", Color.FromArgb(140, 200, 140), Color.FromArgb(25, 25, 25), new Font("Consolas", 8f), center: true);
            _infoLabel1 = MakeLabel(string.Empty, Color.FromArgb(160, 160, 160), Color.FromArgb(28, 28, 28), new Font("Consolas", 8f), center: false);
            _infoLabel2 = MakeLabel(string.Empty, Color.FromArgb(160, 160, 160), Color.FromArgb(28, 28, 28), new Font("Consolas", 8f), center: false);
            _infoLabel1.Padding = new Padding(8, 0, 0, 0);
            _infoLabel2.Padding = new Padding(8, 0, 0, 0);

            // ── Video panel — all rows live here so VLC stays contained
            _videoPanel = new TableLayoutPanel
            {
                ColumnCount = 2,
                RowCount = 4,
                Dock = DockStyle.Fill,
                BackColor = Color.Black,
                CellBorderStyle = TableLayoutPanelCellBorderStyle.Single
            };
            _videoPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            _videoPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            _videoPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100f)); // videos
            _videoPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 20f)); // filenames
            _videoPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 20f)); // time / frame
            _videoPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 62f)); // media info

            _videoView1 = new VideoView { Dock = DockStyle.Fill, BackColor = Color.Black, AllowDrop = true };
            _videoView2 = new VideoView { Dock = DockStyle.Fill, BackColor = Color.Black, AllowDrop = true };

            _videoView1.DragEnter += OnDragEnter;
            _videoView2.DragEnter += OnDragEnter;
            _videoView1.DragDrop += videoView1_DragDrop;
            _videoView2.DragDrop += videoView2_DragDrop;

            // Wrapping each VideoView in a Panel gives VLC's native Win32 rendering
            // surface a proper clipping boundary, preventing it from painting over
            // sibling managed controls (buttons, labels).
            var videoContainer1 = new Panel { Dock = DockStyle.Fill, BackColor = Color.Black };
            var videoContainer2 = new Panel { Dock = DockStyle.Fill, BackColor = Color.Black };
            videoContainer1.Controls.Add(_videoView1);
            videoContainer2.Controls.Add(_videoView2);

            _videoPanel.Controls.Add(videoContainer1, 0, 0);
            _videoPanel.Controls.Add(videoContainer2, 1, 0);
            _videoPanel.Controls.Add(_label1,      0, 1);
            _videoPanel.Controls.Add(_label2,      1, 1);
            _videoPanel.Controls.Add(_timeLabel1,  0, 2);
            _videoPanel.Controls.Add(_timeLabel2,  1, 2);
            _videoPanel.Controls.Add(_infoLabel1,  0, 3);
            _videoPanel.Controls.Add(_infoLabel2,  1, 3);

            Controls.Add(_videoPanel);
            Controls.Add(_controlPanel);

            ResumeLayout(false);
        }

        private static Label MakeLabel(string text, Color fore, Color back, Font font, bool center)
        {
            return new Label
            {
                Text = text,
                ForeColor = fore,
                BackColor = back,
                Font = font,
                Dock = DockStyle.Fill,
                TextAlign = center ? ContentAlignment.MiddleCenter : ContentAlignment.MiddleLeft
            };
        }

        private static Button MakeButton(string text, int x, int y, int w, int h, Color backColor)
        {
            var btn = new Button
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(w, h),
                FlatStyle = FlatStyle.Flat,
                BackColor = backColor,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9f),
                Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderColor = Color.FromArgb(100, 100, 100);
            btn.FlatAppearance.MouseOverBackColor = ControlPaint.Light(backColor, 0.2f);
            return btn;
        }
    }
}
