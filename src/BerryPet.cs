using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("莓鈴桌面寵物")]
[assembly: AssemblyProduct("莓鈴")]
[assembly: AssemblyDescription("會說日語、揮手、跳舞和散步的草莓少女")]
[assembly: AssemblyVersion("1.2.0.0")]

namespace BerryPet
{
    internal static class Program
    {
        internal const string Title = "莓鈴桌面寵物";

        [STAThread]
        private static void Main()
        {
            bool first;
            using (var singleInstance = new Mutex(false, @"Local\Meilin.BerryPet.0F8D6A98", out first))
            {
                bool ownsMutex = false;
                try
                {
                    try { ownsMutex = singleInstance.WaitOne(0); }
                    catch (AbandonedMutexException) { ownsMutex = true; }
                    if (!ownsMutex)
                    {
                        IntPtr running = FindExisting();
                        if (CloseOlderInstance(running))
                        {
                            try { ownsMutex = singleInstance.WaitOne(5000); }
                            catch (AbandonedMutexException) { ownsMutex = true; }
                        }
                        if (!ownsMutex)
                        {
                            if (running != IntPtr.Zero)
                                Native.PostMessage(running, Native.RecallPet, IntPtr.Zero, IntPtr.Zero);
                            return;
                        }
                    }
                    if (!first)
                    {
                        IntPtr running = FindExisting();
                        if (running != IntPtr.Zero && !CloseOlderInstance(running))
                        {
                            Native.PostMessage(running, Native.RecallPet, IntPtr.Zero, IntPtr.Zero);
                            return;
                        }
                    }
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    try
                    {
                        using (var pet = new PetWindow())
                            Application.Run(pet);
                    }
                    catch (Exception error)
                    {
                        MessageBox.Show("莓鈴暫時無法開啟。\n" + error.Message, Title,
                                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
                finally
                {
                    if (ownsMutex) singleInstance.ReleaseMutex();
                }
            }
        }

        private static IntPtr FindExisting()
        {
            IntPtr window = IntPtr.Zero;
            for (int attempt = 0; attempt < 20 && window == IntPtr.Zero; attempt++)
            {
                window = Native.FindWindow(null, Title);
                if (window == IntPtr.Zero) Thread.Sleep(50);
            }
            return window;
        }

        private static bool CloseOlderInstance(IntPtr window)
        {
            if (window == IntPtr.Zero) return false;
            try
            {
                uint processId;
                Native.GetWindowThreadProcessId(window, out processId);
                using (Process running = Process.GetProcessById((int)processId))
                {
                    FileVersionInfo info = running.MainModule.FileVersionInfo;
                    Version oldVersion;
                    Version currentVersion = Assembly.GetExecutingAssembly().GetName().Version;
                    if (info.ProductName != "莓鈴" || !Version.TryParse(info.FileVersion, out oldVersion) ||
                        oldVersion >= currentVersion)
                        return false;
                    return Native.PostMessage(window, 0x0010, IntPtr.Zero, IntPtr.Zero) && running.WaitForExit(5000);
                }
            }
            catch (ArgumentException) { return false; }
            catch (InvalidOperationException) { return false; }
            catch (Win32Exception) { return false; }
        }

        internal static Stream Resource(string name)
        {
            Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
            if (stream == null)
                throw new InvalidDataException("找不到內建素材 " + name);
            return stream;
        }
    }

    internal sealed class GifClip : IDisposable
    {
        private readonly Stream source;
        private readonly Image image;
        private readonly int[] ends;
        private int selected = -1;

        internal GifClip(string name)
        {
            source = Program.Resource(name);
            image = Image.FromStream(source);
            int count = image.GetFrameCount(FrameDimension.Time);
            byte[] delays = image.GetPropertyItem(0x5100).Value;
            ends = new int[count];
            int total = 0;
            for (int i = 0; i < count; i++)
            {
                total += Math.Max(20, BitConverter.ToInt32(delays, 4 * i) * 10);
                ends[i] = total;
            }
        }

        internal int Duration { get { return ends[ends.Length - 1]; } }
        internal Size CanvasSize { get { return image.Size; } }

        internal int FrameAt(int time, out int remaining)
        {
            int index = Array.BinarySearch(ends, time + 1);
            if (index < 0) index = ~index;
            remaining = ends[index] - time;
            return index;
        }

        internal Image Select(int index)
        {
            if (selected != index)
            {
                image.SelectActiveFrame(FrameDimension.Time, index);
                selected = index;
            }
            return image;
        }

        public void Dispose()
        {
            image.Dispose();
            source.Dispose();
        }
    }

    internal sealed class PetWindow : Form
    {
        private readonly GifClip idle = new GifClip("idle.gif");
        private readonly GifClip hello = new GifClip("hello.gif");
        private readonly GifClip sleep = new GifClip("sleep.gif");
        private readonly GifClip love = new GifClip("love.gif");
        private readonly GifClip dance = new GifClip("dance.gif");
        private readonly GifClip lift = new GifClip("lift.gif");
        private readonly GifClip walk = new GifClip("walk.gif");
        private readonly Stopwatch clock = new Stopwatch();
        private readonly Stopwatch lifetime = Stopwatch.StartNew();
        private readonly Random random = new Random();
        private readonly PetAudio audio = new PetAudio();
        private readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        private readonly ContextMenuStrip menu = new ContextMenuStrip();
        private readonly NotifyIcon tray = new NotifyIcon();
        private readonly ToolStripMenuItem napItem = new ToolStripMenuItem();
        private readonly ToolStripMenuItem pinItem = new ToolStripMenuItem("保持置頂");
        private readonly ToolStripMenuItem sizeMenu = new ToolStripMenuItem("寵物大小");
        private readonly ToolStripMenuItem autoItem = new ToolStripMenuItem("自由活動");
        private readonly ToolStripMenuItem voiceItem = new ToolStripMenuItem("日語語音");
        private readonly ToolStripMenuItem effectsItem = new ToolStripMenuItem("互動音效");
        private readonly ToolStripMenuItem autoVoiceItem = new ToolStripMenuItem("自動說話");
        private readonly ToolStripMenuItem volumeMenu = new ToolStripMenuItem("音量");
        private readonly Icon petIcon;
        private readonly Font menuFont = new Font("Microsoft JhengHei UI", 10f);
        private readonly int[] logicalHeights = { 190, 258, 338 };
        private LayerSurface surface;
        private GifClip active;
        private int painted = -1;
        private int sizeChoice = 1;
        private int dpi;
        private bool ready;
        private bool pressed;
        private bool dragging;
        private bool disposed;
        private bool autoActivities = true;
        private bool hasLastClick;
        private int lastClickTime;
        private Point lastClickPosition;
        private long nextActivity;
        private long nextAutomaticSpeech;
        private long lastInteraction;
        private int walkStart, walkEnd, walkDuration;
        private Point pressScreen, pressWindow;

        internal PetWindow()
        {
            Text = Program.Title;
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            MaximizeBox = false;
            MinimizeBox = false;
            Cursor = Cursors.Hand;
            using (Stream art = Program.Resource("berry.ico"))
            using (var loaded = new Icon(art, 32, 32))
                petIcon = (Icon)loaded.Clone();
            Icon = petIcon;
            BuildMenu();
            tray.Icon = petIcon;
            tray.Text = "莓鈴｜點一下揮手，按住拖動";
            tray.ContextMenuStrip = menu;
            tray.MouseDoubleClick += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) Recall();
            };
            timer.Tick += delegate { RenderFrame(); };
            ScheduleAutomaticSpeech(false);
            DockAtCorner(Screen.FromPoint(Cursor.Position));
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams p = base.CreateParams;
                p.ExStyle |= Native.Layered | Native.ToolWindow | Native.NoActivate;
                return p;
            }
        }

        protected override bool ShowWithoutActivation { get { return true; } }
        protected override void OnPaintBackground(PaintEventArgs e) { }
        protected override void OnPaint(PaintEventArgs e) { }

        private void BuildMenu()
        {
            menu.Font = menuFont;
            menu.ShowImageMargin = false;
            menu.ShowCheckMargin = true;
            var greet = new ToolStripMenuItem("揮揮手");
            greet.Click += delegate { Respond(hello, "hello"); };
            var petHead = new ToolStripMenuItem("摸摸頭");
            petHead.Click += delegate { Respond(love, "love"); };
            var doDance = new ToolStripMenuItem("跳跳舞");
            doDance.Click += delegate { Respond(dance, "dance"); };
            var takeWalk = new ToolStripMenuItem("散散步");
            takeWalk.Click += delegate { StartWalk(false); };
            napItem.Click += delegate
            {
                if (active == sleep) Respond(hello, "wake");
                else Respond(sleep, "sleep");
            };
            autoItem.Click += delegate
            {
                autoActivities = !autoActivities;
                ScheduleActivity();
                if (!autoActivities && active == walk) Play(idle);
            };
            string[] labels = { "小巧", "標準", "放大" };
            for (int i = 0; i < labels.Length; i++)
            {
                int choice = i;
                var item = new ToolStripMenuItem(labels[i]);
                item.Click += delegate { ResizePet(choice); };
                sizeMenu.DropDownItems.Add(item);
            }
            voiceItem.Click += delegate { audio.ToggleVoice(); };
            effectsItem.Click += delegate { audio.ToggleEffects(); };
            autoVoiceItem.Click += delegate { audio.ToggleAutomaticSpeech(); };
            int[] volumes = { 35, 65, 100 };
            string[] volumeLabels = { "小聲", "適中", "大聲" };
            for (int i = 0; i < volumes.Length; i++)
            {
                int volume = volumes[i];
                var item = new ToolStripMenuItem(volumeLabels[i]);
                item.Click += delegate { audio.SetVolume(volume); };
                volumeMenu.DropDownItems.Add(item);
            }
            var soundMenu = new ToolStripMenuItem("聲音設定");
            soundMenu.DropDownItems.AddRange(new ToolStripItem[] {
                voiceItem, effectsItem, autoVoiceItem, new ToolStripSeparator(), volumeMenu });
            pinItem.Click += delegate { TopMost = !TopMost; };
            var home = new ToolStripMenuItem("回到螢幕右下角");
            home.Click += delegate { Recall(); };
            var exit = new ToolStripMenuItem("離開");
            exit.Click += delegate { Close(); };
            menu.Items.AddRange(new ToolStripItem[] { greet, petHead, doDance, takeWalk, napItem,
                new ToolStripSeparator(), autoItem, soundMenu, sizeMenu, pinItem, home, new ToolStripSeparator(), exit });
            menu.Opening += delegate
            {
                RememberInteraction();
                if (active == walk) Play(idle);
                napItem.Text = active == sleep ? "叫醒莓鈴" : "小睡一下";
                pinItem.Checked = TopMost;
                autoItem.Checked = autoActivities;
                voiceItem.Checked = audio.VoiceEnabled;
                effectsItem.Checked = audio.EffectsEnabled;
                autoVoiceItem.Checked = audio.AutomaticSpeech;
                for (int i = 0; i < sizeMenu.DropDownItems.Count; i++)
                    ((ToolStripMenuItem)sizeMenu.DropDownItems[i]).Checked = (i == sizeChoice);
                for (int i = 0; i < volumes.Length; i++)
                    ((ToolStripMenuItem)volumeMenu.DropDownItems[i]).Checked = (volumes[i] == audio.Volume);
            };
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            ready = true;
            tray.Visible = true;
            Respond(hello, "hello");
        }

        private void Respond(GifClip clip, string message)
        {
            Play(clip);
            audio.React(message, false);
        }

        private void Play(GifClip clip)
        {
            active = clip;
            painted = -1;
            clock.Restart();
            if (clip == idle) ScheduleActivity();
            if (ready) RenderFrame();
        }

        private void ScheduleActivity()
        {
            nextActivity = lifetime.ElapsedMilliseconds + random.Next(11000, 19001);
        }

        private void ScheduleAutomaticSpeech(bool afterSpeech)
        {
            nextAutomaticSpeech = lifetime.ElapsedMilliseconds +
                (afterSpeech ? random.Next(60000, 100001) : random.Next(30000, 45001));
        }

        private void RememberInteraction()
        {
            lastInteraction = lifetime.ElapsedMilliseconds;
            ScheduleAutomaticSpeech(false);
        }

        private void MaybeSpeakAutomatically(string message)
        {
            long now = lifetime.ElapsedMilliseconds;
            if (!audio.AutomaticSpeech || !audio.VoiceEnabled || pressed || menu.Visible ||
                now < nextAutomaticSpeech || now - lastInteraction < 15000) return;
            if (message == "idle" && now - lastInteraction >= 90000) message = "idle_long";
            audio.React(message, true);
            ScheduleAutomaticSpeech(true);
        }

        private void StartWalk(bool automatic)
        {
            Rectangle work = Screen.FromRectangle(Bounds).WorkingArea;
            int minX = work.Left;
            int maxX = Math.Max(minX, work.Right - Width);
            int distance = (int)Math.Round(random.Next(85, 151) * dpi / 96.0);
            int direction = random.Next(2) == 0 ? -1 : 1;
            int available = direction < 0 ? Left-minX : maxX-Left;
            if (available < distance / 2) direction = -direction;
            walkStart = Left;
            walkEnd = Math.Max(minX, Math.Min(maxX, walkStart + direction * distance));
            if (Math.Abs(walkEnd-walkStart) < 10)
            {
                if (automatic) { Play(dance); MaybeSpeakAutomatically("dance"); }
                else Respond(dance, "dance");
                return;
            }
            walkDuration = Math.Max(900, (int)(1000.0 * Math.Abs(walkEnd-walkStart) / (55.0 * dpi / 96.0)));
            Play(walk);
            if (automatic) MaybeSpeakAutomatically("walk");
            else audio.React("walk", false);
        }

        private void RenderFrame()
        {
            if (!ready || disposed || !IsHandleCreated || active == null) return;
            long elapsed = clock.ElapsedMilliseconds;
            if (active == walk)
            {
                double progress = Math.Min(1.0, (double)elapsed / walkDuration);
                int x = walkStart + (int)Math.Round((walkEnd-walkStart) * progress);
                if (Left != x) Location = new Point(x, Top);
                if (elapsed >= walkDuration)
                {
                    Play(idle);
                    return;
                }
            }
            else if ((active == hello || active == love || active == dance) && elapsed >= active.Duration)
            {
                Play(idle);
                return;
            }
            else if (active == idle && autoActivities && !pressed && !menu.Visible &&
                     lifetime.ElapsedMilliseconds >= nextActivity)
            {
                int activity = random.Next(3);
                if (activity == 0) StartWalk(true);
                else
                {
                    Play(activity == 1 ? dance : love);
                    MaybeSpeakAutomatically(activity == 1 ? "dance" : "love");
                }
                return;
            }
            if (active == idle) MaybeSpeakAutomatically("idle");
            int remaining;
            int index = active.FrameAt((int)(elapsed % active.Duration), out remaining);
            if (surface == null || surface.Size != ClientSize)
            {
                if (surface != null) surface.Dispose();
                surface = new LayerSurface(ClientSize);
                painted = -1;
            }
            if (painted != index)
            {
                surface.Present(Handle, Location, active.Select(index), active == walk && walkEnd < walkStart);
                painted = index;
            }
            timer.Interval = Math.Max(16, remaining - (int)(clock.ElapsedMilliseconds - elapsed));
            timer.Start();
        }

        private Size ScaledSize(int atDpi)
        {
            int height = (int)Math.Round(logicalHeights[sizeChoice] * atDpi / 96.0);
            Size source = idle.CanvasSize;
            return new Size((int)Math.Round(source.Width * (double)height / source.Height), height);
        }

        private static Point Constrain(Point location, Size size, Rectangle work)
        {
            return new Point(Math.Max(work.Left, Math.Min(location.X, work.Right - size.Width)),
                             Math.Max(work.Top, Math.Min(location.Y, work.Bottom - size.Height)));
        }

        private void DockAtCorner(Screen screen)
        {
            Rectangle work = screen.WorkingArea;
            dpi = Native.DpiAt(new Point(work.Left + work.Width/2, work.Top + work.Height/2));
            Size desired = ScaledSize(dpi);
            int gap = (int)Math.Round(6 * dpi / 96.0);
            Point pos = Constrain(new Point(work.Right - desired.Width - gap, work.Bottom - desired.Height - gap),
                                  desired, work);
            Bounds = new Rectangle(pos, desired);
        }

        private void Recall()
        {
            DockAtCorner(Screen.FromPoint(Cursor.Position));
            RememberInteraction();
            Respond(hello, "hello");
        }

        private void ResizePet(int choice)
        {
            sizeChoice = choice;
            Rectangle old = Bounds;
            Screen screen = Screen.FromRectangle(old);
            Size desired = ScaledSize(dpi);
            Point anchored = new Point(old.Left + (old.Width-desired.Width)/2, old.Bottom-desired.Height);
            Bounds = new Rectangle(Constrain(anchored, desired, screen.WorkingArea), desired);
            painted = -1;
            RenderFrame();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            RememberInteraction();
            if (active == walk) Play(idle);
            pressScreen = PointToScreen(e.Location);
            pressWindow = Location;
            pressed = true;
            dragging = false;
            Capture = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!pressed) return;
            Point screen = PointToScreen(e.Location);
            int dx = screen.X-pressScreen.X, dy = screen.Y-pressScreen.Y;
            if (!dragging && Math.Abs(dx) < Math.Max(2, SystemInformation.DragSize.Width/2) &&
                Math.Abs(dy) < Math.Max(2, SystemInformation.DragSize.Height/2)) return;
            if (!dragging)
            {
                dragging = true;
                hasLastClick = false;
                Play(lift);
                audio.React("lift", false);
            }
            Location = new Point(pressWindow.X + dx, pressWindow.Y + dy);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Right)
            {
                menu.Show(this, e.Location);
                return;
            }
            if (e.Button != MouseButtons.Left || !pressed) return;
            bool moved = dragging;
            Point screenPoint = PointToScreen(e.Location);
            pressed = false;
            dragging = false;
            Capture = false;
            if (moved)
            {
                Location = Constrain(Location, Size, Screen.FromPoint(screenPoint).WorkingArea);
                Respond(love, "land");
            }
            else
            {
                int now = Environment.TickCount;
                int sinceLast = unchecked(now-lastClickTime);
                Size threshold = SystemInformation.DoubleClickSize;
                bool doubleClick = hasLastClick && sinceLast >= 0 && sinceLast <= SystemInformation.DoubleClickTime &&
                    Math.Abs(screenPoint.X-lastClickPosition.X) <= threshold.Width/2 &&
                    Math.Abs(screenPoint.Y-lastClickPosition.Y) <= threshold.Height/2;
                if (doubleClick)
                {
                    hasLastClick = false;
                    Respond(dance, "dance");
                }
                else
                {
                    hasLastClick = true;
                    lastClickTime = now;
                    lastClickPosition = screenPoint;
                    if (active == sleep) Respond(hello, "wake");
                    else if (e.Y >= ClientSize.Height * 0.55) Respond(hello, "hello");
                    else Respond(love, "love");
                }
            }
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (!Capture)
            {
                pressed = false;
                if (dragging)
                {
                    dragging = false;
                    if (active == lift) Play(idle);
                }
            }
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == Native.RecallPet && ready)
            {
                Recall();
                return;
            }
            if (message.Msg == Native.DpiChanged && ready)
            {
                dpi = (int)(message.WParam.ToInt64() & 0xffff);
                var rect = (Native.Rect)Marshal.PtrToStructure(message.LParam, typeof(Native.Rect));
                Size size = ScaledSize(dpi);
                Bounds = new Rectangle(new Point(rect.Left, rect.Top), size);
                painted = -1;
                RenderFrame();
                return;
            }
            base.WndProc(ref message);
            if ((message.Msg == Native.DisplayChange || message.Msg == Native.SettingChange) && ready && !pressed)
            {
                Rectangle work = Screen.FromRectangle(Bounds).WorkingArea;
                Location = Constrain(Location, Size, work);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && !disposed)
            {
                disposed = true;
                ready = false;
                timer.Stop();
                timer.Dispose();
                tray.Visible = false;
                tray.Dispose();
                menu.Dispose();
                menuFont.Dispose();
                if (surface != null) surface.Dispose();
                idle.Dispose();
                hello.Dispose();
                sleep.Dispose();
                love.Dispose();
                dance.Dispose();
                lift.Dispose();
                walk.Dispose();
                audio.Dispose();
                petIcon.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    // A 32-bit premultiplied DIB gives Windows the real alpha silhouette.
    // Pixels outside it pass mouse input directly to the underlying window.
    internal sealed class LayerSurface : IDisposable
    {
        private IntPtr dc, dib, oldObject;
        private Bitmap bitmap;
        private Graphics graphics;
        internal Size Size { get; private set; }

        internal LayerSurface(Size size)
        {
            Size = size;
            try
            {
                dc = Native.CreateCompatibleDC(IntPtr.Zero);
                if (dc == IntPtr.Zero) throw new Win32Exception();
                var header = new Native.BitmapHeader();
                header.HeaderSize = (uint)Marshal.SizeOf(typeof(Native.BitmapHeader));
                header.Width = size.Width;
                header.Height = -size.Height;
                header.Planes = 1;
                header.Bits = 32;
                IntPtr pixels;
                dib = Native.CreateDIBSection(dc, ref header, 0, out pixels, IntPtr.Zero, 0);
                if (dib == IntPtr.Zero || pixels == IntPtr.Zero) throw new Win32Exception();
                oldObject = Native.SelectObject(dc, dib);
                if (oldObject == IntPtr.Zero || oldObject == new IntPtr(-1)) throw new Win32Exception();
                bitmap = new Bitmap(size.Width, size.Height, size.Width*4, PixelFormat.Format32bppPArgb, pixels);
                graphics = Graphics.FromImage(bitmap);
                graphics.CompositingMode = CompositingMode.SourceCopy;
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                graphics.PixelOffsetMode = PixelOffsetMode.Half;
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        internal void Present(IntPtr window, Point position, Image frame, bool mirror)
        {
            GraphicsState state = graphics.Save();
            if (mirror)
            {
                graphics.TranslateTransform(Size.Width, 0);
                graphics.ScaleTransform(-1, 1);
            }
            graphics.DrawImage(frame, new Rectangle(Point.Empty, Size), 0, 0, frame.Width, frame.Height, GraphicsUnit.Pixel);
            graphics.Restore(state);
            graphics.Flush(FlushIntention.Sync);
            var origin = new Point();
            var size = Size;
            var alpha = new Native.Blend { SourceConstantAlpha = 255, AlphaFormat = 1 };
            if (!Native.UpdateLayeredWindow(window, IntPtr.Zero, ref position, ref size, dc, ref origin, 0, ref alpha, 2))
                throw new Win32Exception();
        }

        public void Dispose()
        {
            if (graphics != null) { graphics.Dispose(); graphics = null; }
            if (bitmap != null) { bitmap.Dispose(); bitmap = null; }
            if (dc != IntPtr.Zero && oldObject != IntPtr.Zero && oldObject != new IntPtr(-1))
                Native.SelectObject(dc, oldObject);
            if (dib != IntPtr.Zero) { Native.DeleteObject(dib); dib = IntPtr.Zero; }
            if (dc != IntPtr.Zero) { Native.DeleteDC(dc); dc = IntPtr.Zero; }
        }
    }

    internal static class Native
    {
        internal const int Layered = 0x80000, ToolWindow = 0x80, NoActivate = 0x08000000;
        internal const int RecallPet = 0x8000 + 179, DpiChanged = 0x2E0, DisplayChange = 0x7E, SettingChange = 0x1A;
        [StructLayout(LayoutKind.Sequential)]
        internal struct Rect { internal int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential, Pack=1)]
        internal struct Blend { internal byte BlendOp, Flags, SourceConstantAlpha, AlphaFormat; }
        [StructLayout(LayoutKind.Sequential)]
        internal struct BitmapHeader
        {
            internal uint HeaderSize;
            internal int Width, Height;
            internal ushort Planes, Bits;
            internal uint Compression, ImageSize;
            internal int XPelsPerMeter, YPelsPerMeter;
            internal uint ColorsUsed, ColorsImportant;
        }

        [DllImport("user32.dll", CharSet=CharSet.Unicode)] internal static extern IntPtr FindWindow(string cls, string title);
        [DllImport("user32.dll")] internal static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
        [DllImport("user32.dll", CharSet=CharSet.Unicode)] internal static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);
        [DllImport("user32.dll", SetLastError=true)] internal static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dstDc, ref Point dst, ref Size size, IntPtr srcDc, ref Point src, uint key, ref Blend blend, uint flags);
        [DllImport("gdi32.dll", SetLastError=true)] internal static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll", SetLastError=true)] internal static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapHeader info, uint colors, out IntPtr bits, IntPtr section, uint offset);
        [DllImport("gdi32.dll", SetLastError=true)] internal static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
        [DllImport("gdi32.dll")] internal static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")] internal static extern bool DeleteDC(IntPtr dc);
        [DllImport("user32.dll")] private static extern IntPtr MonitorFromPoint(Point pt, uint flags);
        [DllImport("shcore.dll")] private static extern int GetDpiForMonitor(IntPtr monitor, int kind, out uint x, out uint y);

        internal static int DpiAt(Point point)
        {
            try
            {
                uint x, y;
                if (GetDpiForMonitor(MonitorFromPoint(point, 2), 0, out x, out y) == 0 && x > 0)
                    return (int)x;
            }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
            using (Graphics screen = Graphics.FromHwnd(IntPtr.Zero))
                return (int)Math.Round(screen.DpiX);
        }
    }
}
