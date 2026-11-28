using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

[assembly: AssemblyTitle("Sakura Drift Wallpaper")]
[assembly: AssemblyDescription("A gently swaying sakura branch and falling glyph petals")]
[assembly: AssemblyVersion("1.0.5.0")]

internal static class Program
{
    [DllImport("user32.dll")]
    private static extern bool SetProcessDPIAware();

    [STAThread]
    private static void Main(string[] args)
    {
        SetProcessDPIAware();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        if (args.Length == 1 && args[0] == "--desktop") { DesktopTheme.Run(); return; }
        if (args.Length >= 4 && args[0] == "--snapshot")
        {
            int width = int.Parse(args[1], CultureInfo.InvariantCulture);
            int height = int.Parse(args[2], CultureInfo.InvariantCulture);
            using (var scene = new Scene())
            using (var image = new Bitmap(width, height, PixelFormat.Format32bppPArgb))
            using (var graphics = Graphics.FromImage(image))
            {
                for (int i = 3; i + 1 < args.Length; i += 2)
                {
                    double time = double.Parse(args[i], CultureInfo.InvariantCulture);
                    scene.Draw(graphics, width, height, time);
                    image.Save(args[i + 1], ImageFormat.Png);
                }
            }
            return;
        }
        Application.Run(new AnimationWindow());
    }
}

internal sealed class AnimationWindow : Form
{
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    private readonly Scene scene = new Scene();
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly Timer timer = new Timer();
    private bool fullscreen, paused;
    private double pausedAt, timeOffset;
    private Rectangle previousBounds;
    private FormWindowState previousState;

    public AnimationWindow()
    {
        Text = "Sakura Drift Wallpaper";
        BackColor = Color.Black;
        MinimumSize = new Size(590, 350);
        DoubleBuffered = true;
        ResizeRedraw = true;
        KeyPreview = true;
        StartPosition = FormStartPosition.CenterScreen;
        Screen screen = Screen.FromPoint(Cursor.Position);
        Rectangle usable = screen.WorkingArea;
        Rectangle display = screen.Bounds;
        double windowScale = Math.Min(1460.0 / display.Width,
            Math.Min(.88 * usable.Width / display.Width, .89 * usable.Height / display.Height));
        int width = Math.Max(590, (int)(display.Width * windowScale));
        int height = Math.Max(315, (int)(display.Height * windowScale));
        ClientSize = new Size(width, height);
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        timer.Interval = 40;
        timer.Tick += delegate { if (!paused && WindowState != FormWindowState.Minimized) Invalidate(); };
        timer.Start();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int enabled = 1;
        if (DwmSetWindowAttribute(Handle, 20, ref enabled, sizeof(int)) != 0)
            DwmSetWindowAttribute(Handle, 19, ref enabled, sizeof(int));
    }

    private double CurrentTime { get { return paused ? pausedAt : clock.Elapsed.TotalSeconds - timeOffset; } }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (ClientSize.Width > 1 && ClientSize.Height > 1)
            scene.Draw(e.Graphics, ClientSize.Width, ClientSize.Height, CurrentTime);
    }

    protected override void OnPaintBackground(PaintEventArgs e) { }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        switch (e.KeyCode)
        {
            case Keys.F11:
                ToggleFullscreen();
                break;
            case Keys.Escape:
                if (fullscreen) ToggleFullscreen();
                else Close();
                break;
            case Keys.Space:
                if (paused) timeOffset = clock.Elapsed.TotalSeconds - pausedAt;
                else pausedAt = CurrentTime;
                paused = !paused;
                Invalidate();
                break;
            default:
                base.OnKeyDown(e);
                return;
        }
        e.Handled = true;
        e.SuppressKeyPress = true;
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left) ToggleFullscreen();
        base.OnMouseDoubleClick(e);
    }

    private void ToggleFullscreen()
    {
        SuspendLayout();
        if (!fullscreen)
        {
            Rectangle screen = Screen.FromHandle(Handle).Bounds;
            previousState = WindowState;
            previousBounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
            WindowState = FormWindowState.Normal;
            FormBorderStyle = FormBorderStyle.None;
            Bounds = screen;
        }
        else
        {
            FormBorderStyle = FormBorderStyle.Sizable;
            Bounds = previousBounds;
            WindowState = previousState;
        }
        fullscreen = !fullscreen;
        ResumeLayout();
        Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            timer.Dispose();
            scene.Dispose();
        }
        base.Dispose(disposing);
    }
}

internal struct GlyphShimmer
{
    private readonly double phase, speed, depth;

    public GlyphShimmer(uint seed, double minimumDepth, double maximumDepth)
    {
        uint value = Mix(seed);
        phase = (value & 65535) * (2 * Math.PI / 65536);
        speed = (3 + ((value >> 16) & 7)) * (2 * Math.PI / 20);
        depth = minimumDepth + (maximumDepth - minimumDepth) * ((value >> 24) / 255.0);
    }

    public double At(double seconds)
    {
        // Different phases, depths and whole harmonics of a shared 20-second loop.
        return 1 - depth * (.5 - .5 * Math.Cos(phase + speed * seconds));
    }

    private static uint Mix(uint value)
    {
        unchecked
        {
            value = (value ^ (value >> 16)) * 0x7feb352du;
            value = (value ^ (value >> 15)) * 0x846ca68bu;
            return value ^ (value >> 16);
        }
    }
}

internal sealed class Scene : IDisposable
{
    public const double LoopSeconds = 20;
    private const double Turn = 2 * Math.PI;
    private const int DesignWidth = 736, DesignHeight = 414;
    private static readonly PointF[] Blossoms = {
        new PointF(615, 80), new PointF(522, 156), new PointF(617, 213),
        new PointF(471, 277), new PointF(286, 262), new PointF(463, 67),
        new PointF(251, 271), new PointF(696, 34), new PointF(465, 164)
    };
    private readonly GlyphAtlas branchGlyphs = new GlyphAtlas(FontStyle.Regular, .95);
    private readonly GlyphAtlas petalGlyphs = new GlyphAtlas(FontStyle.Bold, .68);
    private readonly BranchPoint[] branch;
    private readonly Petal[] petals;
    private Bitmap buffer;

    private struct BranchPoint
    {
        public ushort X, Y;
        public byte R, G, B, Glyph;
        public GlyphShimmer Shimmer;
    }

    private struct Petal
    {
        public PointF Flower;
        public double Birth, Life, Fall, Drift, Flutter, Phase, Size, Light;
        public GlyphShimmer Center, Left, Right;
    }

    public Scene()
    {
        using (var reader = new BinaryReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("branch.bin")))
        {
            int width = reader.ReadInt32(), height = reader.ReadInt32(), count = reader.ReadInt32();
            if (width != DesignWidth || height != DesignHeight || count < 1
                || reader.BaseStream.Length != 12L + count * 8L)
                throw new InvalidDataException("Invalid sakura point data.");

            branch = new BranchPoint[count];
            for (int i = 0; i < count; i++)
            {
                var dot = new BranchPoint {
                    X = reader.ReadUInt16(), Y = reader.ReadUInt16(), R = reader.ReadByte(),
                    G = reader.ReadByte(), B = reader.ReadByte(), Glyph = reader.ReadByte()
                };
                if (dot.X >= width || dot.Y >= height || dot.Glyph >= GlyphAtlas.Characters.Length)
                    throw new InvalidDataException("A sakura point is outside the scene.");
                dot.Shimmer = new GlyphShimmer((uint)(i + 21001), .43, .65);
                branch[i] = dot;
            }
        }

        var random = new Random(84);
        petals = new Petal[20];
        for (int i = 0; i < petals.Length; i++)
        {
            petals[i] = new Petal {
                Flower = Blossoms[(i * 5 + i / Blossoms.Length) % Blossoms.Length],
                Birth = i + .20 + random.NextDouble() * .59,
                Life = 4.9 + random.NextDouble() * 2.5,
                Fall = 107 + random.NextDouble() * 107,
                Drift = 21 + random.NextDouble() * 83,
                Flutter = 4 + random.NextDouble() * 9,
                Phase = random.NextDouble() * Turn,
                Size = .84 + random.NextDouble() * .65,
                Light = .67 + random.NextDouble() * .29,
                Center = new GlyphShimmer((uint)(3 * i + 701), .29, .46),
                Left = new GlyphShimmer((uint)(3 * i + 702), .29, .46),
                Right = new GlyphShimmer((uint)(3 * i + 703), .29, .46)
            };
        }
    }

    public void Draw(Graphics output, int width, int height, double time)
    {
        Draw(output, new Rectangle(0, 0, width, height), time);
    }

    public void Draw(Graphics output, Rectangle target, double time)
    {
        if (buffer == null || buffer.Size != target.Size)
        {
            if (buffer != null) buffer.Dispose();
            buffer = new Bitmap(target.Width, target.Height, PixelFormat.Format32bppPArgb);
        }

        float scale = .96f * Math.Min(target.Width / (float)DesignWidth, target.Height / (float)DesignHeight);
        float left = (target.Width - DesignWidth * scale) / 2;
        float top = (target.Height - DesignHeight * scale) / 2;
        double t = Cycle(time);
        double sway = Turn * t / LoopSeconds;
        float bend = (float)(.78 * Math.Sin(2 * sway) + .22 * Math.Sin(3 * sway + .6));
        float drift = (float)(.80 * Math.Sin(2 * sway + .86) + .20 * Math.Sin(3 * sway));
        branchGlyphs.Prepare(Math.Max(2, (int)Math.Round(4.65 * scale)));
        petalGlyphs.Prepare(Math.Max(2, (int)Math.Round(4.0 * scale)));

        using (var canvas = Graphics.FromImage(buffer)) canvas.Clear(Color.Black);
        BitmapData pixels = buffer.LockBits(new Rectangle(Point.Empty, target.Size), ImageLockMode.ReadWrite, buffer.PixelFormat);
        try
        {
            foreach (BranchPoint dot in branch)
            {
                PointF p = Bend(dot.X, dot.Y, bend, drift);
                double light = dot.Shimmer.At(t);
                branchGlyphs.Draw(pixels, left + p.X * scale, top + p.Y * scale, dot.Glyph,
                    (int)Math.Round(dot.R * light), (int)Math.Round(dot.G * light), (int)Math.Round(dot.B * light));
            }
            foreach (Petal petal in petals)
                DrawPetal(pixels, petal, t, left, top, scale);
        }
        finally { buffer.UnlockBits(pixels); }
        output.DrawImage(buffer, target, 0, 0, target.Width, target.Height, GraphicsUnit.Pixel);
    }

    private void DrawPetal(BitmapData pixels, Petal petal, double time, float left, float top, float scale)
    {
        double age = Cycle(time - petal.Birth);
        if (age >= petal.Life) return;

        double startPhase = Turn * petal.Birth / LoopSeconds;
        PointF release = Bend(petal.Flower.X, petal.Flower.Y,
            (float)(.78 * Math.Sin(2 * startPhase) + .22 * Math.Sin(3 * startPhase + .6)),
            (float)(.80 * Math.Sin(2 * startPhase + .86) + .20 * Math.Sin(3 * startPhase)));
        double f = age / petal.Life;
        double flutter = Math.Sin(petal.Phase + age * 2.25);
        double x = release.X - petal.Drift * f + petal.Flutter * (flutter - Math.Sin(petal.Phase)) * (.3 + .7 * f);
        double y = release.Y + petal.Fall * (.52 * f + .48 * f * f) + 3 * f * Math.Sin(petal.Phase + age * 1.65);
        double edgeFade = Smooth((DesignHeight - y) / 22) * Smooth(x / 18);
        double light = petal.Light * Smooth(f / .13) * Smooth((1 - f) / .24) * edgeFade;
        if (light <= 0) return;

        double angle = .5 * petal.Phase + .68 * age;
        double lean = Math.Cos(petal.Phase + age * 1.8);
        double dx = Math.Cos(angle) * petal.Size * (1.5 + 1.1 * Math.Abs(lean));
        double dy = Math.Sin(angle) * petal.Size * (1.5 + 1.1 * Math.Abs(lean));
        DrawPetalGlyph(pixels, left + (float)x * scale, top + (float)y * scale, 4, light * petal.Center.At(time));
        DrawPetalGlyph(pixels, left + (float)(x - dx) * scale, top + (float)(y - dy) * scale, 0, light * petal.Left.At(time));
        DrawPetalGlyph(pixels, left + (float)(x + dx) * scale, top + (float)(y + dy) * scale, 0, light * petal.Right.At(time));
    }

    private void DrawPetalGlyph(BitmapData pixels, float x, float y, int glyph, double light)
    {
        petalGlyphs.Draw(pixels, x, y, glyph, (int)Math.Round(255 * light),
            (int)Math.Round(174 * light), (int)Math.Round(202 * light));
    }

    private static PointF Bend(float x, float y, float bend, float drift)
    {
        float distance = Math.Min(1, (DesignWidth - x) / 520);
        float edge = Math.Min(1, y / 29);
        return new PointF(x + 3.5f * distance * drift, y + 6.2f * distance * distance * edge * bend);
    }

    private static double Cycle(double time)
    {
        return time - LoopSeconds * Math.Floor(time / LoopSeconds);
    }

    private static double Smooth(double value)
    {
        double x = Math.Max(0, Math.Min(1, value));
        return x * x * (3 - 2 * x);
    }

    public void Dispose()
    {
        if (buffer != null) buffer.Dispose();
    }
}

internal sealed class GlyphAtlas
{
    public const string Characters = ".:+*o0#%@,;'\"-_/|=~^!ilrtfjcvxyzsuknLTFJ2741aebdghpqwOCDUXYVNZ35RPSABEGHKMQW869&$";
    private readonly FontStyle style;
    private readonly double inkGamma;
    private byte[][] glyphs;
    private int glyphSize, stampSize;

    public GlyphAtlas(FontStyle style, double inkGamma = 1)
    {
        this.style = style;
        this.inkGamma = inkGamma;
    }

    public unsafe void Prepare(int size)
    {
        if (glyphSize == size) return;
        glyphSize = size;
        stampSize = size + 4;
        glyphs = new byte[Characters.Length][];
        using (var stamp = new Bitmap(stampSize, stampSize, PixelFormat.Format32bppPArgb))
        using (var font = new Font("Consolas", size, style, GraphicsUnit.Pixel))
        using (var format = new StringFormat(StringFormat.GenericTypographic))
        {
            format.Alignment = StringAlignment.Center;
            format.LineAlignment = StringAlignment.Center;
            for (int i = 0; i < Characters.Length; i++)
            {
                using (Graphics graphic = Graphics.FromImage(stamp))
                {
                    graphic.Clear(Color.Transparent);
                    graphic.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    graphic.DrawString(Characters[i].ToString(), font, Brushes.White,
                        new RectangleF(0, 0, stampSize, stampSize), format);
                }
                var pixels = stamp.LockBits(new Rectangle(0, 0, stampSize, stampSize),
                    ImageLockMode.ReadOnly, stamp.PixelFormat);
                byte[] alpha = new byte[stampSize * stampSize];
                int minX = stampSize, minY = stampSize, maxX = -1, maxY = -1;
                for (int y = 0; y < stampSize; y++)
                {
                    byte* row = (byte*)pixels.Scan0 + y * pixels.Stride;
                    for (int x = 0; x < stampSize; x++)
                    {
                        if (row[x * 4 + 3] <= 12) continue;
                        minX = Math.Min(minX, x); maxX = Math.Max(maxX, x);
                        minY = Math.Min(minY, y); maxY = Math.Max(maxY, y);
                    }
                }
                int shiftX = (stampSize - 1 - minX - maxX) / 2;
                int shiftY = (stampSize - 1 - minY - maxY) / 2;
                for (int y = Math.Max(0, -shiftY); y < Math.Min(stampSize, stampSize - shiftY); y++)
                {
                    byte* row = (byte*)pixels.Scan0 + y * pixels.Stride;
                    for (int x = Math.Max(0, -shiftX); x < Math.Min(stampSize, stampSize - shiftX); x++)
                    {
                        byte coverage = row[x * 4 + 3];
                        if (coverage > 0 && inkGamma != 1)
                            coverage = (byte)Math.Round(255 * Math.Pow(coverage / 255.0, inkGamma));
                        alpha[(y + shiftY) * stampSize + x + shiftX] = coverage;
                    }
                }
                stamp.UnlockBits(pixels);
                if (maxX < 0) alpha[(stampSize / 2) * stampSize + stampSize / 2] = 192;
                glyphs[i] = alpha;
            }
        }
    }

    public unsafe void Draw(BitmapData image, float xCenter, float yCenter, int glyph, int red, int green, int blue)
    {
        int left = (int)Math.Floor(xCenter), top = (int)Math.Floor(yCenter);
        int fractionX = (int)((xCenter - left) * 256), fractionY = (int)((yCenter - top) * 256);
        int ox = left - stampSize / 2, oy = top - stampSize / 2;
        byte[] pixels = glyphs[glyph];
        int x0 = Math.Max(1, -ox), x1 = Math.Min(stampSize, image.Width - ox);
        int y0 = Math.Max(1, -oy), y1 = Math.Min(stampSize, image.Height - oy);
        int nw = fractionX * fractionY, ne = (256 - fractionX) * fractionY;
        int sw = fractionX * (256 - fractionY), se = (256 - fractionX) * (256 - fractionY);
        for (int y = y0; y < y1; y++)
        {
            int* row = (int*)((byte*)image.Scan0 + (oy + y) * image.Stride) + ox;
            for (int x = x0; x < x1; x++)
            {
                int index = y * stampSize + x;
                int alpha = (pixels[index - stampSize - 1] * nw + pixels[index - stampSize] * ne
                    + pixels[index - 1] * sw + pixels[index] * se + 32768) >> 16;
                if (alpha == 0) continue;
                int existing = row[x];
                int r = Math.Max((existing >> 16) & 255, (red * alpha + 127) / 255);
                int g = Math.Max((existing >> 8) & 255, (green * alpha + 127) / 255);
                int b = Math.Max(existing & 255, (blue * alpha + 127) / 255);
                row[x] = unchecked((int)0xff000000) | (r << 16) | (g << 8) | b;
            }
        }
    }
}

