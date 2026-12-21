using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace ShipbreakerVR.Launcher
{
    // A flat button in the launcher's colours, its text in capitals and Rajdhani. Primary buttons are yellow.
    internal sealed class FlatButton : Button
    {
        private bool hover, pressed;
        private const float Spacing = 1.2f;

        public bool Primary { get; set; }

        // A yellow frame and yellow text on the dark button: stands out without being an action like the yellow ones.
        public bool Outlined { get; set; }

        // Draws a small page with lines in front of the text (the licenses button).
        public bool DocumentIcon { get; set; }

        // Shows a circular arrow instead of its text (the text stays as the accessible name).
        public bool RefreshIcon { get; set; }

        public FlatButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Cursor = Cursors.Hand;
            Font = Theme.Display(10.5f);
            Margin = new Padding(0, 0, 8, 0);
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
        }

        public override Size GetPreferredSize(Size proposed)
        {
            if (RefreshIcon) return new Size(40, 34);
            using (var g = CreateGraphics())
                return new Size((int)Math.Ceiling(Theme.MeasureSpaced(g, Text.ToUpperInvariant(), Font, Spacing)) + 36 + (DocumentIcon ? 22 : 0), 34);
        }

        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            Parent?.PerformLayout();
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { pressed = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.Clear(Parent?.BackColor ?? Theme.Panel);

            Color fill, border, text;
            if (!Enabled) { fill = Theme.Panel; border = Theme.PanelBorder; text = Color.FromArgb(90, 96, 104); }
            else if (Primary) { fill = hover ? Theme.AccentHover : Theme.Accent; border = fill; text = Theme.AccentText; }
            else if (Outlined) { fill = hover ? Theme.ButtonHover : Theme.Button; border = Theme.Accent; text = hover ? Theme.AccentHover : Theme.Accent; }
            else { fill = hover ? Theme.ButtonHover : Theme.Button; border = hover ? Theme.Accent : Theme.ButtonBorder; text = Theme.Text; }
            if (pressed && Enabled) fill = ControlPaint.Dark(fill, 0.05f);

            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = Rounded(rect, 3))
            using (var brush = new SolidBrush(fill))
            using (var pen = new Pen(border))
            {
                g.FillPath(brush, path);
                g.DrawPath(pen, path);
            }
            if (Focused && ShowFocusCues)
                using (var pen = new Pen(Primary ? Theme.AccentText : Theme.Accent) { DashStyle = DashStyle.Dot })
                    g.DrawRectangle(pen, 3, 3, Width - 7, Height - 7);

            if (RefreshIcon)
            {
                DrawRefresh(g, text);
                return;
            }

            var label = Text.ToUpperInvariant();
            var width = Theme.MeasureSpaced(g, label, Font, Spacing);
            var height = g.MeasureString(label, Font, PointF.Empty, StringFormat.GenericTypographic).Height;
            var icon = DocumentIcon ? 22f : 0f;
            var x = (Width - width - icon) / 2f;
            if (DocumentIcon) DrawDocument(g, text, x, Height / 2f);
            Theme.DrawSpaced(g, label, Font, text, x + icon, (Height - height) / 2f + 1, Spacing);
        }

        // A page with a folded corner and three lines, 12 x 15 px, its left edge at x.
        private static void DrawDocument(Graphics g, Color color, float x, float cy)
        {
            var top = cy - 7.5f;
            using (var pen = new Pen(color, 1.5f) { LineJoin = LineJoin.Round })
            {
                g.DrawLines(pen, new[]
                {
                    new PointF(x + 8, top), new PointF(x, top), new PointF(x, top + 15), new PointF(x + 12, top + 15),
                    new PointF(x + 12, top + 4), new PointF(x + 8, top), new PointF(x + 8, top + 4), new PointF(x + 12, top + 4),
                });
                for (var i = 0; i < 3; i++) g.DrawLine(pen, x + 3, top + 7 + i * 2.6f, x + 9, top + 7 + i * 2.6f);
            }
        }

        // A circular arrow turning clockwise, like a browser's refresh button.
        private void DrawRefresh(Graphics g, Color color)
        {
            var cx = Width / 2f;
            var cy = Height / 2f;
            const float radius = 7.5f;
            const float start = 40f, sweep = 285f;
            using (var pen = new Pen(color, 2f) { StartCap = LineCap.Round })
                g.DrawArc(pen, cx - radius, cy - radius, radius * 2, radius * 2, start, sweep);
            var angle = (start + sweep) * Math.PI / 180;
            var end = new PointF(cx + radius * (float)Math.Cos(angle), cy + radius * (float)Math.Sin(angle));
            var tangent = new PointF(-(float)Math.Sin(angle), (float)Math.Cos(angle));
            var normal = new PointF((float)Math.Cos(angle), (float)Math.Sin(angle));
            var head = new[]
            {
                new PointF(end.X + tangent.X * 5f, end.Y + tangent.Y * 5f),
                new PointF(end.X + normal.X * 4f - tangent.X * 1f, end.Y + normal.Y * 4f - tangent.Y * 1f),
                new PointF(end.X - normal.X * 4f - tangent.X * 1f, end.Y - normal.Y * 4f - tangent.Y * 1f),
            };
            using (var brush = new SolidBrush(color)) g.FillPolygon(brush, head);
        }

        internal static GraphicsPath Rounded(Rectangle r, int radius)
        {
            var path = new GraphicsPath();
            var d = radius * 2;
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    // A panel with a title in capitals and a yellow mark, holding one section of the window.
    internal sealed class Section : Panel
    {
        public string Title { get; }
        private readonly Font titleFont = Theme.Display(12.5f);

        public Section(string title)
        {
            Title = title;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Panel;
            ForeColor = Theme.Text;
            Padding = new Padding(18, 42, 18, 16);
            Margin = new Padding(0, 0, 0, 12);
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Dock = DockStyle.Fill;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            using (var pen = new Pen(Theme.PanelBorder)) g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            using (var brush = new SolidBrush(Theme.Accent)) g.FillRectangle(brush, 0, 14, 3, 18);
            Theme.DrawSpaced(g, Title.ToUpperInvariant(), titleFont, Theme.Text, 18, 12, 1.8f);
        }
    }

    // A notice above the sections: a new version is out. A tag, a message, a yellow button and a link to the release notes.
    internal sealed class NoticeBar : Panel
    {
        private readonly Font tagFont = Theme.Display(11f, heavy: true);
        public string Label { get; }
        public Label Message { get; } = new Label();
        public FlatButton Action { get; } = new FlatButton { Primary = true };
        public LinkLabel Notes { get; } = new LinkLabel();

        public NoticeBar(string tag)
        {
            Label = tag;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.FromArgb(38, 33, 18);
            Padding = new Padding(18, 12, 14, 12);
            Margin = new Padding(0, 0, 0, 12);
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Dock = DockStyle.Fill;
            Visible = false;

            int tagWidth;
            using (var bitmap = new Bitmap(1, 1))
            using (var g = Graphics.FromImage(bitmap))
                tagWidth = Math.Max(180, (int)Math.Ceiling(Theme.MeasureSpaced(g, tag.ToUpperInvariant(), tagFont, 1.8f)) + 24);
            Message.AutoSize = true;
            Message.MaximumSize = new Size(440, 0);
            Message.ForeColor = Theme.Text;
            Message.Font = Theme.BodyBold;
            Message.Margin = new Padding(tagWidth, 8, 16, 0);
            Action.Margin = new Padding(0, 0, 14, 0);
            Notes.Text = Loc.T("Was ist neu?", "What's new?");
            Notes.AutoSize = true;
            Notes.LinkColor = Notes.ActiveLinkColor = Notes.VisitedLinkColor = Theme.Accent;
            Notes.LinkBehavior = LinkBehavior.HoverUnderline;
            Notes.Margin = new Padding(0, 8, 0, 0);
            var row = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, WrapContents = false, AutoSize = true, Dock = DockStyle.Fill, BackColor = Color.Transparent, Margin = new Padding(0) };
            row.Controls.AddRange(new Control[] { Message, Action, Notes });
            Controls.Add(row);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            using (var pen = new Pen(Color.FromArgb(120, Theme.Accent))) g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            using (var brush = new SolidBrush(Theme.Accent)) g.FillRectangle(brush, 0, 0, 4, Height);
            Theme.DrawSpaced(g, Label.ToUpperInvariant(), tagFont, Theme.Accent, Padding.Left, Padding.Top + 8, 1.8f);
        }
    }

    // A thin yellow progress line; Marquee runs a short bar back and forth.
    internal sealed class ThinProgress : Control
    {
        private readonly Timer timer = new Timer { Interval = 30 };
        private int value;
        private ProgressBarStyle style = ProgressBarStyle.Continuous;
        private float phase;

        public ThinProgress()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Height = 4;
            timer.Tick += (s, e) => { phase = (phase + 0.015f) % 1f; Invalidate(); };
        }

        public int Value
        {
            get => value;
            set { this.value = Math.Max(0, Math.Min(100, value)); Invalidate(); }
        }

        public ProgressBarStyle Style
        {
            get => style;
            set { style = value; timer.Enabled = value == ProgressBarStyle.Marquee; Invalidate(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            using (var back = new SolidBrush(Theme.PanelBorder)) g.FillRectangle(back, ClientRectangle);
            using (var bar = new SolidBrush(Theme.Accent))
            {
                if (style == ProgressBarStyle.Marquee)
                {
                    var w = Width / 4f;
                    var x = (float)((Math.Sin(phase * Math.PI * 2) + 1) / 2 * (Width - w));
                    g.FillRectangle(bar, x, 0, w, Height);
                }
                else g.FillRectangle(bar, 0, 0, Width * value / 100f, Height);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) timer.Dispose();
            base.Dispose(disposing);
        }
    }

    // The top of the window: a picture with the title "HARDSPACE SHIPBREAKER VR / MOD LAUNCHER" over it.
    // The picture is header.jpg or header.png next to the launcher or in its data folder, if there is one; otherwise a
    // space scene drawn here (made for the launcher, no game assets).
    internal sealed class HeaderBanner : Control
    {
        private readonly Image picture;
        private readonly Font titleFont = Theme.Display(30f, heavy: true);
        private readonly Font subFont = Theme.Display(15f);
        private readonly Font versionFont = Theme.Display(10f);
        private readonly Font languageFont = Theme.Display(10.5f);
        private bool languageHover;
        public const int FlagWidth = 34, FlagHeight = 20;

        // The language switch at the top right: the flag of the language in use, a click opens the language menu.
        public Language Language { get; set; }
        public Rectangle LanguageBounds => LanguageArea();
        public bool LanguageEnabled { get; set; } = true;
        public event EventHandler LanguageClicked;

        public string Version { get; set; }

        public HeaderBanner()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Height = 220;
            Dock = DockStyle.Fill;
            Margin = new Padding(0);
            picture = LoadPicture();
        }

        internal static string PictureFile()
        {
            var folders = new[] { Path.GetDirectoryName(typeof(HeaderBanner).Assembly.Location), LauncherConfig.DataFolder };
            return folders.SelectMany(f => new[] { Path.Combine(f, "header.jpg"), Path.Combine(f, "header.png") }).FirstOrDefault(File.Exists);
        }

        private static Image LoadPicture()
        {
            try
            {
                var file = PictureFile();
                if (file == null) return null;
                using (var stream = new MemoryStream(File.ReadAllBytes(file))) return new Bitmap(stream);
            }
            catch (Exception) { return null; }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            var r = ClientRectangle;
            if (r.Width <= 0 || r.Height <= 0) return;

            if (picture != null) DrawCover(g, picture, r);
            else DrawSpace(g, r);

            // Darker on the left for the title, and fading into the window at the bottom.
            using (var side = new LinearGradientBrush(r, Color.FromArgb(225, Theme.Background), Color.FromArgb(0, Theme.Background), 0f))
            {
                side.InterpolationColors = new ColorBlend
                {
                    Colors = new[] { Color.FromArgb(225, Theme.Background), Color.FromArgb(150, Theme.Background), Color.FromArgb(10, Theme.Background) },
                    Positions = new[] { 0f, 0.45f, 1f },
                };
                g.FillRectangle(side, r);
            }
            var fade = new Rectangle(0, r.Height - 40, r.Width, 40);
            using (var bottom = new LinearGradientBrush(new Rectangle(fade.X, fade.Y - 1, fade.Width, fade.Height + 2), Color.FromArgb(0, Theme.Background), Theme.Background, 90f))
                g.FillRectangle(bottom, fade);

            // Title
            var x = 40f;
            var titleY = r.Height / 2f - 52;
            const float titleSpacing = 2.5f;
            Theme.DrawSpaced(g, "HARDSPACE SHIPBREAKER", titleFont, Color.White, x, titleY, titleSpacing);
            var after = x + Theme.MeasureSpaced(g, "HARDSPACE SHIPBREAKER", titleFont, titleSpacing) + 16;
            Theme.DrawSpaced(g, "VR", titleFont, Theme.Accent, after, titleY, titleSpacing);
            Theme.DrawSpaced(g, "MOD LAUNCHER", subFont, Theme.Accent, x + 2, titleY + 52, 9f);

            if (!string.IsNullOrEmpty(Version))
            {
                var text = "V" + Version;
                var w = Theme.MeasureSpaced(g, text, versionFont, 1.5f);
                Theme.DrawSpaced(g, text, versionFont, Theme.Muted, r.Width - w - 24, r.Height - 30, 1.5f);
            }

            DrawLanguage(g);

            // Warning stripes along the bottom edge.
            var stripe = new Rectangle(0, r.Height - 5, r.Width, 5);
            using (var hatch = new HatchBrush(HatchStyle.WideUpwardDiagonal, Theme.Accent, Color.FromArgb(30, 26, 10)))
            {
                g.RenderingOrigin = new Point(0, stripe.Y);
                g.FillRectangle(hatch, stripe);
            }
        }

        private string LanguageName => Loc.Of(Language).Name.ToUpperInvariant();

        private Rectangle LanguageArea()
        {
            using (var g = CreateGraphics())
            {
                var textWidth = (int)Math.Ceiling(Theme.MeasureSpaced(g, LanguageName, languageFont, 1.5f));
                var width = 10 + textWidth + 10 + FlagWidth + 8 + 14;
                return new Rectangle(ClientSize.Width - 18 - width, 14, width, FlagHeight + 12);
            }
        }

        private void DrawLanguage(Graphics g)
        {
            var area = LanguageArea();
            using (var back = new SolidBrush(Color.FromArgb(languageHover && LanguageEnabled ? 200 : 140, Theme.Background))) g.FillRectangle(back, area);
            using (var pen = new Pen(languageHover && LanguageEnabled ? Theme.Accent : Color.FromArgb(90, 255, 255, 255))) g.DrawRectangle(pen, area.X, area.Y, area.Width - 1, area.Height - 1);
            Theme.DrawSpaced(g, LanguageName, languageFont, LanguageEnabled ? Theme.Text : Theme.Muted, area.X + 10, area.Y + 7, 1.5f);
            var flag = new Rectangle(area.Right - 8 - 14 - FlagWidth, area.Y + 6, FlagWidth, FlagHeight);
            DrawFlag(g, flag, Language);
            // A small arrow: the click opens a menu.
            var cx = area.Right - 13f;
            var cy = area.Y + area.Height / 2f + 1;
            using (var arrow = new SolidBrush(LanguageEnabled ? Theme.Text : Theme.Muted))
                g.FillPolygon(arrow, new[] { new PointF(cx - 4, cy - 2), new PointF(cx + 4, cy - 2), new PointF(cx, cy + 3) });
        }

        public static void DrawFlag(Graphics g, Rectangle r, Language language)
        {
            switch (language)
            {
                case Language.German: DrawGermanFlag(g, r); break;
                case Language.Spanish: DrawSpanishFlag(g, r); break;
                case Language.French: DrawTricolore(g, r, Color.FromArgb(0, 35, 149), Color.White, Color.FromArgb(237, 41, 57)); break;
                case Language.Italian: DrawTricolore(g, r, Color.FromArgb(0, 140, 69), Color.FromArgb(244, 245, 240), Color.FromArgb(205, 33, 42)); break;
                case Language.Chinese: DrawChineseFlag(g, r); break;
                case Language.Portuguese: DrawBrazilianFlag(g, r); break;
                default: DrawUnionFlag(g, r); break;
            }
            using (var edge = new Pen(Color.FromArgb(80, 0, 0, 0))) g.DrawRectangle(edge, r);
        }

        public static Bitmap FlagImage(Language language)
        {
            var image = new Bitmap(FlagWidth + 1, FlagHeight + 1);
            using (var g = Graphics.FromImage(image))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                DrawFlag(g, new Rectangle(0, 0, FlagWidth, FlagHeight), language);
            }
            return image;
        }

        // Red, yellow twice as high, red; without the coat of arms, which is too small to show at this size.
        private static void DrawSpanishFlag(Graphics g, Rectangle r)
        {
            var quarter = r.Height / 4f;
            using (var red = new SolidBrush(Color.FromArgb(170, 21, 27))) g.FillRectangle(red, r);
            using (var yellow = new SolidBrush(Color.FromArgb(241, 191, 0))) g.FillRectangle(yellow, r.X, r.Y + quarter, r.Width, 2 * quarter);
        }

        // Green with a yellow rhombus and a blue disc; band and stars are too small to show at this size.
        private static void DrawBrazilianFlag(Graphics g, Rectangle r)
        {
            using (var green = new SolidBrush(Color.FromArgb(0, 148, 64))) g.FillRectangle(green, r);
            var cx = r.X + r.Width / 2f;
            var cy = r.Y + r.Height / 2f;
            var dx = r.Width / 2f - r.Width * 0.085f;
            var dy = r.Height / 2f - r.Height * 0.085f;
            using (var yellow = new SolidBrush(Color.FromArgb(255, 203, 0)))
                g.FillPolygon(yellow, new[] { new PointF(cx - dx, cy), new PointF(cx, cy - dy), new PointF(cx + dx, cy), new PointF(cx, cy + dy) });
            var radius = r.Height * 0.26f;
            using (var blue = new SolidBrush(Color.FromArgb(0, 39, 118))) g.FillEllipse(blue, cx - radius, cy - radius, 2 * radius, 2 * radius);
        }

        // Three upright bands (France, Italy).
        private static void DrawTricolore(Graphics g, Rectangle r, Color left, Color middle, Color right)
        {
            var band = r.Width / 3f;
            using (var a = new SolidBrush(left)) g.FillRectangle(a, r.X, r.Y, band, r.Height);
            using (var b = new SolidBrush(middle)) g.FillRectangle(b, r.X + band, r.Y, band, r.Height);
            using (var c = new SolidBrush(right)) g.FillRectangle(c, r.X + 2 * band, r.Y, r.Width - 2 * band, r.Height);
        }

        // Red with one large and four small yellow stars in the upper left, on the flag's 30 × 20 grid.
        private static void DrawChineseFlag(Graphics g, Rectangle r)
        {
            using (var red = new SolidBrush(Color.FromArgb(238, 28, 37))) g.FillRectangle(red, r);
            var unit = r.Height / 20f;
            using (var yellow = new SolidBrush(Color.FromArgb(255, 255, 0)))
            {
                Star(g, yellow, r.X + 5 * unit, r.Y + 5 * unit, 3 * unit, -90);
                foreach (var (x, y) in new[] { (10f, 2f), (12f, 4f), (12f, 7f), (10f, 9f) })
                {
                    // The small stars point at the large one.
                    var toward = (float)(Math.Atan2(5 - y, 5 - x) * 180 / Math.PI);
                    Star(g, yellow, r.X + x * unit, r.Y + y * unit, 1.1f * unit, toward);
                }
            }
        }

        private static void Star(Graphics g, Brush brush, float cx, float cy, float radius, float pointDegrees)
        {
            var points = new PointF[10];
            for (var i = 0; i < 10; i++)
            {
                var angle = (pointDegrees + i * 36) * Math.PI / 180;
                var length = i % 2 == 0 ? radius : radius * 0.382f;
                points[i] = new PointF(cx + (float)(Math.Cos(angle) * length), cy + (float)(Math.Sin(angle) * length));
            }
            g.FillPolygon(brush, points);
        }

        private static void DrawGermanFlag(Graphics g, Rectangle r)
        {
            var band = r.Height / 3f;
            using (var black = new SolidBrush(Color.FromArgb(20, 20, 20))) g.FillRectangle(black, r.X, r.Y, r.Width, band);
            using (var red = new SolidBrush(Color.FromArgb(221, 0, 0))) g.FillRectangle(red, r.X, r.Y + band, r.Width, band);
            using (var gold = new SolidBrush(Color.FromArgb(255, 206, 0))) g.FillRectangle(gold, r.X, r.Y + 2 * band, r.Width, r.Height - 2 * band);
        }

        // The Union Flag, simplified for its small size (the red diagonals are not offset).
        private static void DrawUnionFlag(Graphics g, Rectangle r)
        {
            var state = g.Save();
            g.SetClip(r);
            var red = Color.FromArgb(200, 16, 46);
            using (var blue = new SolidBrush(Color.FromArgb(1, 33, 105))) g.FillRectangle(blue, r);
            var unit = r.Height / 30f;
            using (var white = new Pen(Color.White, 6 * unit))
            {
                g.DrawLine(white, r.Left, r.Top, r.Right, r.Bottom);
                g.DrawLine(white, r.Left, r.Bottom, r.Right, r.Top);
            }
            using (var thin = new Pen(red, 2 * unit))
            {
                g.DrawLine(thin, r.Left, r.Top, r.Right, r.Bottom);
                g.DrawLine(thin, r.Left, r.Bottom, r.Right, r.Top);
            }
            var cx = r.Left + r.Width / 2f;
            var cy = r.Top + r.Height / 2f;
            using (var white = new SolidBrush(Color.White))
            {
                g.FillRectangle(white, cx - 5 * unit, r.Top, 10 * unit, r.Height);
                g.FillRectangle(white, r.Left, cy - 5 * unit, r.Width, 10 * unit);
            }
            using (var cross = new SolidBrush(red))
            {
                g.FillRectangle(cross, cx - 3 * unit, r.Top, 6 * unit, r.Height);
                g.FillRectangle(cross, r.Left, cy - 3 * unit, r.Width, 6 * unit);
            }
            g.Restore(state);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var over = LanguageArea().Contains(e.Location);
            Cursor = over && LanguageEnabled ? Cursors.Hand : Cursors.Default;
            if (over != languageHover) { languageHover = over; Invalidate(LanguageArea()); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (languageHover) { languageHover = false; Invalidate(); }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button == MouseButtons.Left && LanguageEnabled && LanguageArea().Contains(e.Location)) LanguageClicked?.Invoke(this, EventArgs.Empty);
        }

        private static void DrawCover(Graphics g, Image image, Rectangle r)
        {
            var scale = Math.Max((float)r.Width / image.Width, (float)r.Height / image.Height);
            var w = image.Width * scale;
            var h = image.Height * scale;
            // Centred: a header picture is cut to the header's shape already, so only a wider or narrower window trims it.
            g.DrawImage(image, (r.Width - w) / 2f, (r.Height - h) / 2f, w, h);
        }

        private static void DrawSpace(Graphics g, Rectangle r)
        {
            using (var sky = new LinearGradientBrush(r, Color.FromArgb(5, 7, 11), Color.FromArgb(18, 26, 40), 20f))
                g.FillRectangle(sky, r);
            var random = new Random(1161580);
            for (var i = 0; i < r.Width * r.Height / 900; i++)
            {
                var a = random.Next(40, 230);
                var size = random.NextDouble() < 0.06 ? 2f : 1.2f;
                using (var star = new SolidBrush(Color.FromArgb(a, 220, 230, 255)))
                    g.FillEllipse(star, (float)random.NextDouble() * r.Width, (float)random.NextDouble() * r.Height, size, size);
            }
            // A planet's rim at the lower right, its atmosphere lit in the mod's yellow.
            var radius = r.Height * 2.2f;
            var cx = r.Width * 0.86f;
            var cy = r.Height + radius * 0.62f;
            for (var i = 14; i >= 1; i--)
            {
                var grow = i * 3f;
                using (var glow = new Pen(Color.FromArgb(Math.Max(4, 60 - i * 4), 255, 170, 40), 4f))
                    g.DrawEllipse(glow, cx - radius - grow, cy - radius - grow, (radius + grow) * 2, (radius + grow) * 2);
            }
            using (var body = new SolidBrush(Color.FromArgb(8, 11, 17)))
                g.FillEllipse(body, cx - radius, cy - radius, radius * 2, radius * 2);
            using (var rim = new Pen(Color.FromArgb(200, 255, 196, 80), 1.6f))
                g.DrawEllipse(rim, cx - radius, cy - radius, radius * 2, radius * 2);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) picture?.Dispose();
            base.Dispose(disposing);
        }
    }

    // The dark look for the language menu: the window's colours, a yellow bar and yellow text on the language in use.
    internal sealed class DarkMenuRenderer : ToolStripRenderer
    {
        // The Tag of an item in small grey print under the list (a note, not a choice).
        public const string Note = "note";

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            var y = e.Item.Height / 2;
            using (var pen = new Pen(Theme.PanelBorder)) e.Graphics.DrawLine(pen, 8, y, e.Item.Width - 8, y);
        }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            using (var back = new SolidBrush(Theme.Panel)) e.Graphics.FillRectangle(back, e.AffectedBounds);
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using (var pen = new Pen(Theme.ButtonBorder)) e.Graphics.DrawRectangle(pen, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
        }

        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            var r = new Rectangle(2, 0, e.Item.Width - 4, e.Item.Height);
            if (e.Item.Selected) using (var hover = new SolidBrush(Theme.ButtonHover)) e.Graphics.FillRectangle(hover, r);
            if (e.Item is ToolStripMenuItem item && item.Checked)
                using (var bar = new SolidBrush(Theme.Accent)) e.Graphics.FillRectangle(bar, 2, 3, 3, e.Item.Height - 6);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            // The flag stays visible; the bar on the left marks the language in use.
            if (e.Image != null) e.Graphics.DrawImage(e.Image, e.ImageRectangle);
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            if (Equals(e.Item.Tag, Note)) e.TextColor = Theme.Muted;
            else e.TextColor = e.Item is ToolStripMenuItem item && item.Checked ? Theme.Accent : Theme.Text;
            base.OnRenderItemText(e);
        }
    }
}
