using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using LibVLCSharp.Shared;
using LibVLCSharp.WinForms;

namespace DualVLC
{
    public partial class MainForm : Form
    {
        private LibVLC _libVLC = null!;
        private MediaPlayer _player1 = null!;
        private MediaPlayer _player2 = null!;
        private System.Windows.Forms.Timer _timer = null!;

        public MainForm()
        {
            InitializeComponent();
            InitVLC();
        }

        private void InitVLC()
        {
            Core.Initialize();
            _libVLC = new LibVLC();
            _player1 = new MediaPlayer(_libVLC);
            _player2 = new MediaPlayer(_libVLC);
            _videoView1.MediaPlayer = _player1;
            _videoView2.MediaPlayer = _player2;

            _timer = new System.Windows.Forms.Timer { Interval = 100 };
            _timer.Tick += Timer_Tick;
            _timer.Start();
        }

        // ── Load ────────────────────────────────────────────────────

        private async Task LoadVideoAsync(MediaPlayer player, Label nameLabel, Label infoLabel, string title, int slot)
        {
            using var dialog = new OpenFileDialog
            {
                Title = title,
                Filter = "Video Files|*.mp4;*.avi;*.mkv;*.mov;*.wmv;*.flv;*.webm;*.m4v;*.ts;*.mts;*.mpg;*.mpeg|All Files|*.*"
            };
            if (dialog.ShowDialog() != DialogResult.OK) return;

            player.Media?.Dispose();
            player.Media = new Media(_libVLC, dialog.FileName, FromType.FromPath);
            nameLabel.Text = $"Video {slot} — {Path.GetFileName(dialog.FileName)}";
            await ShowFirstFrameAsync(player);
            await DisplayMediaInfoAsync(player, infoLabel, dialog.FileName);
        }

        private async void btnLoad1_Click(object sender, EventArgs e) =>
            await LoadVideoAsync(_player1, _label1, _infoLabel1, "Load Video 1 (left)", 1);

        private async void btnLoad2_Click(object sender, EventArgs e) =>
            await LoadVideoAsync(_player2, _label2, _infoLabel2, "Load Video 2 (right)", 2);

        private void OnDragEnter(object? sender, DragEventArgs e)
        {
            if (e.Data?.GetDataPresent(DataFormats.FileDrop) == true)
                e.Effect = DragDropEffects.Copy;
        }

        private async void videoView1_DragDrop(object? sender, DragEventArgs e) =>
            await LoadVideoFromDropAsync(_player1, _label1, _infoLabel1, 1, e);

        private async void videoView2_DragDrop(object? sender, DragEventArgs e) =>
            await LoadVideoFromDropAsync(_player2, _label2, _infoLabel2, 2, e);

        private async Task LoadVideoFromDropAsync(MediaPlayer player, Label nameLabel, Label infoLabel, int slot, DragEventArgs e)
        {
            var files = e.Data?.GetData(DataFormats.FileDrop) as string[];
            if (files == null || files.Length == 0) return;

            player.Media?.Dispose();
            player.Media = new Media(_libVLC, files[0], FromType.FromPath);
            nameLabel.Text = $"Video {slot} — {Path.GetFileName(files[0])}";
            await ShowFirstFrameAsync(player);
            await DisplayMediaInfoAsync(player, infoLabel, files[0]);
        }

        // ── Media info ──────────────────────────────────────────────

        private static async Task DisplayMediaInfoAsync(MediaPlayer player, Label infoLabel, string filePath)
        {
            var media = player.Media;
            if (media == null) { infoLabel.Text = string.Empty; return; }

            await ParseMediaAsync(media);

            var videoTrack = media.Tracks.FirstOrDefault(t => t.TrackType == TrackType.Video);
            var audioTrack = media.Tracks.FirstOrDefault(t => t.TrackType == TrackType.Audio);

            var sb = new StringBuilder();

            // Line 1 — resolution, aspect ratio, fps, duration
            if (videoTrack.TrackType == TrackType.Video)
            {
                uint w = videoTrack.Data.Video.Width;
                uint h = videoTrack.Data.Video.Height;
                uint frNum = videoTrack.Data.Video.FrameRateNum;
                uint frDen = videoTrack.Data.Video.FrameRateDen;
                double fps = frDen > 0 ? (double)frNum / frDen : 0;

                sb.Append($"{w} × {h}");
                sb.Append($"  ·  {AspectRatio(w, h)}");
                if (fps > 0) sb.Append($"  ·  {fps:F2} fps");
            }
            long duration = media.Duration;
            if (duration > 0)
                sb.Append($"  ·  {FormatDuration(duration)}");
            sb.AppendLine();

            // Line 2 — codecs, audio details, bitrate
            if (videoTrack.TrackType == TrackType.Video)
                sb.Append($"Video: {FourCCToString(videoTrack.Codec)}");

            if (audioTrack.TrackType == TrackType.Audio)
            {
                uint rate = audioTrack.Data.Audio.Rate;
                uint ch = audioTrack.Data.Audio.Channels;
                string chStr = ch == 1 ? "Mono" : ch == 2 ? "Stereo" : $"{ch}ch";
                sb.Append($"  ·  Audio: {FourCCToString(audioTrack.Codec)} {rate / 1000.0:F1} kHz {chStr}");
            }
            sb.AppendLine();

            // Line 3 — file size and dates
            if (File.Exists(filePath))
            {
                var fi = new FileInfo(filePath);
                string size = fi.Length >= 1_073_741_824
                    ? $"{fi.Length / 1_073_741_824.0:F2} GB"
                    : $"{fi.Length / 1_048_576.0:F1} MB";
                string modified = fi.LastWriteTime.ToString("yyyy-MM-dd HH:mm");
                string created = fi.CreationTime.ToString("yyyy-MM-dd HH:mm");
                sb.Append($"{size}  ·  Modified: {modified}  ·  Created: {created}");

                // VLC metadata date (e.g. year of production embedded in file)
                string? metaDate = media.Meta(MetadataType.Date);
                if (!string.IsNullOrWhiteSpace(metaDate))
                    sb.Append($"  ·  Media date: {metaDate}");
            }

            infoLabel.Text = sb.ToString();
        }

        private static async Task ParseMediaAsync(Media media)
        {
            if (media.IsParsed) return;
            media.Parse(MediaParseOptions.ParseLocal);
            // Poll until VLC signals parsing is complete (up to 5 seconds)
            for (int i = 0; i < 100 && !media.IsParsed; i++)
                await Task.Delay(50);
        }

        private static string AspectRatio(uint w, uint h)
        {
            if (w == 0 || h == 0) return "?";
            uint g = Gcd(w, h);
            return $"{w / g}:{h / g}";
        }

        private static uint Gcd(uint a, uint b) => b == 0 ? a : Gcd(b, a % b);

        private static string FourCCToString(uint codec)
        {
            if (codec == 0) return "?";
            var chars = new char[4];
            for (int i = 0; i < 4; i++)
                chars[i] = (char)((codec >> (i * 8)) & 0xFF);
            return new string(chars).TrimEnd('\0').Trim();
        }

        // ── Playback controls ───────────────────────────────────────

        private void btnPlay_Click(object sender, EventArgs e)
        {
            _player1.Play();
            _player2.Play();
        }

        private void btnPause_Click(object sender, EventArgs e)
        {
            _player1.SetPause(true);
            _player2.SetPause(true);
        }

        private void btnStop_Click(object sender, EventArgs e)
        {
            _player1.Stop();
            _player2.Stop();
        }

        private async void btnReset_Click(object sender, EventArgs e)
        {
            await Task.WhenAll(ShowFirstFrameAsync(_player1), ShowFirstFrameAsync(_player2));
            UpdateTimeLabel(_timeLabel1, _player1);
            UpdateTimeLabel(_timeLabel2, _player2);
        }

        private async void btnStepBack_Click(object sender, EventArgs e)
        {
            await PrepareForSeekAsync(_player1);
            await PrepareForSeekAsync(_player2);
            SeekBackOneFrame(_player1);
            SeekBackOneFrame(_player2);
            await Task.Delay(30); // give VLC time to update player.Time after seek
            UpdateTimeLabel(_timeLabel1, _player1);
            UpdateTimeLabel(_timeLabel2, _player2);
        }

        private async void btnStepForward_Click(object sender, EventArgs e)
        {
            await PrepareForSeekAsync(_player1);
            await PrepareForSeekAsync(_player2);
            _player1.NextFrame();
            _player2.NextFrame();
            await Task.Delay(30); // give VLC time to advance player.Time after NextFrame
            UpdateTimeLabel(_timeLabel1, _player1);
            UpdateTimeLabel(_timeLabel2, _player2);
        }

        private static async Task ShowFirstFrameAsync(MediaPlayer player)
        {
            if (player.Media == null) return;

            // Ended state: Play() is a no-op — must Stop first to reset the pipeline
            if (player.State == VLCState.Ended)
            {
                player.Stop();
                await WaitForStateAsync(player, VLCState.Stopped);
            }

            player.Play();
            for (int i = 0; i < 50 && player.State != VLCState.Playing; i++)
                await Task.Delay(20);
            // Wait for player.Time to advance — guarantees the video output is live
            // and at least one frame has been decoded and rendered
            for (int i = 0; i < 100 && player.Time <= 0; i++)
                await Task.Delay(20);
            player.SetPause(true);
            for (int i = 0; i < 25 && player.State != VLCState.Paused; i++)
                await Task.Delay(20);
            player.Time = 0;
        }

        private static async Task WaitForStateAsync(MediaPlayer player, VLCState state, int timeoutMs = 1000)
        {
            for (int i = 0; i < timeoutMs / 20 && player.State != state; i++)
                await Task.Delay(20);
        }

        // Ensures the player is in Paused state and ready to seek/step.
        // If the video has ended we restart it and immediately pause so seeking works.
        private static async Task PrepareForSeekAsync(MediaPlayer player)
        {
            if (player.State is VLCState.Ended or VLCState.Stopped)
            {
                if (player.Media == null) return;
                player.Play();
                for (int i = 0; i < 50 && player.State != VLCState.Playing; i++)
                    await Task.Delay(20);
                player.SetPause(true);
                for (int i = 0; i < 25 && player.State != VLCState.Paused; i++)
                    await Task.Delay(20);
            }
            else
            {
                player.SetPause(true);
            }
        }

        private static void SeekBackOneFrame(MediaPlayer player)
        {
            if (player.Media == null) return;
            float fps = player.Fps;
            long frameDurationMs = fps > 0f ? (long)Math.Ceiling(1000.0 / fps) : 40;
            player.Time = Math.Max(0, player.Time - frameDurationMs);
        }

        // ── Timer / time display ────────────────────────────────────

        private void Timer_Tick(object? sender, EventArgs e)
        {
            UpdateTimeLabel(_timeLabel1, _player1);
            UpdateTimeLabel(_timeLabel2, _player2);
        }

        private static void UpdateTimeLabel(Label label, MediaPlayer player)
        {
            if (player.Media == null)
            {
                label.Text = "—";
                return;
            }

            long len = player.Length;
            float fps = player.Fps;

            // player.Time lags behind the actual last frame when the video ends,
            // so use the total length as the display position when ended.
            long ms = player.State == VLCState.Ended ? len : player.Time;

            string current = ms >= 0 ? FormatTime(ms) : "0:00.0";
            string total = len > 0 ? FormatTime(len) : "?";
            string frame = fps > 0 && ms >= 0
                ? $"  ·  Frame {(long)Math.Round(ms / 1000.0 * fps)}"
                : "";

            label.Text = $"{current} / {total}{frame}";
        }

        private static string FormatTime(long ms)
        {
            var t = TimeSpan.FromMilliseconds(ms);
            string tenths = (t.Milliseconds / 100).ToString();
            return t.Hours > 0
                ? $"{t.Hours}:{t.Minutes:D2}:{t.Seconds:D2}.{tenths}"
                : $"{t.Minutes}:{t.Seconds:D2}.{tenths}";
        }

        private static string FormatDuration(long ms)
        {
            var t = TimeSpan.FromMilliseconds(ms);
            return t.Hours > 0
                ? $"{t.Hours}:{t.Minutes:D2}:{t.Seconds:D2}"
                : $"{t.Minutes}:{t.Seconds:D2}";
        }

        private void btnHelp_Click(object sender, EventArgs e)
        {
            MessageBox.Show(
                "BUTTONS\n" +
                "──────────────────────────────\n" +
                "Load Video 1 / 2   Open a video file (or drag & drop onto the player)\n" +
                "▶ Play             Start both videos simultaneously\n" +
                "⏸ Pause            Pause both videos\n" +
                "⏹ Stop             Stop both videos\n" +
                "↺ Reset            Return both videos to the first frame\n" +
                "◀ Frame            Step both videos back one frame\n" +
                "Frame ▶            Step both videos forward one frame\n" +
                "\n" +
                "KEYBOARD SHORTCUTS\n" +
                "──────────────────────────────\n" +
                "Enter              Play (when stopped/paused)  /  Stop (when playing)\n" +
                "Space              Pause\n" +
                "← Left Arrow       Step back one frame\n" +
                "→ Right Arrow      Step forward one frame\n" +
                "R  or  Home        Reset to first frame\n" +
                "Escape             Stop\n" +
                "\n" +
                "TIPS\n" +
                "──────────────────────────────\n" +
                "• Drag a video file directly onto either player window to load it\n" +
                "• Frame stepping works best while paused\n" +
                "• Reset works from any state, including after the video has ended",
                "Dual VLC Player — Help",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            switch (keyData)
            {
                case Keys.Enter:
                    if (_player1.IsPlaying || _player2.IsPlaying)
                        btnStop_Click(this, EventArgs.Empty);
                    else
                        btnPlay_Click(this, EventArgs.Empty);
                    return true;

                case Keys.Space:
                    btnPause_Click(this, EventArgs.Empty);
                    return true;

                case Keys.Left:
                    btnStepBack_Click(this, EventArgs.Empty);
                    return true;

                case Keys.Right:
                    btnStepForward_Click(this, EventArgs.Empty);
                    return true;

                case Keys.R:
                case Keys.Home:
                    btnReset_Click(this, EventArgs.Empty);
                    return true;

                case Keys.Escape:
                    btnStop_Click(this, EventArgs.Empty);
                    return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            _timer.Stop();
            _player1.Stop();
            _player2.Stop();
            _player1.Dispose();
            _player2.Dispose();
            _libVLC.Dispose();
            base.OnFormClosing(e);
        }
    }
}
