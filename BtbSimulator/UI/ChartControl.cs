using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace BtbSimulator.UI
{
    public enum ChartKind { Bars, Lines }

    /// <summary>Grafic simplu (bare grupate sau linii) desenat cu GDI+, fara biblioteci externe.</summary>
    public sealed class ChartControl : Control
    {
        public string Title = "";
        public string XLabel = "";
        public string YLabel = "Ap [%]";
        public ChartKind Kind = ChartKind.Bars;
        public bool YFromZero = false;
        public List<string> Categories = new();
        public List<(string Name, double[] Values)> Series = new();

        private static readonly Color[] Palette =
        {
            Color.FromArgb(31, 119, 180), Color.FromArgb(255, 127, 14), Color.FromArgb(44, 160, 44),
            Color.FromArgb(214, 39, 40), Color.FromArgb(148, 103, 189), Color.FromArgb(140, 86, 75),
            Color.FromArgb(227, 119, 194), Color.FromArgb(127, 127, 127)
        };

        public ChartControl()
        {
            DoubleBuffered = true;
            BackColor = Color.White;
            SetStyle(ControlStyles.ResizeRedraw, true);
        }

        public void SetData(string title, string xLabel, ChartKind kind, List<string> cats,
                            List<(string, double[])> series)
        {
            Title = title; XLabel = xLabel; Kind = kind; Categories = cats; Series = series;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Render(e.Graphics, ClientRectangle);
        }

        public Bitmap ToBitmap(int w = 1200, int h = 700)
        {
            var bmp = new Bitmap(w, h);
            using var g = Graphics.FromImage(bmp);
            g.Clear(Color.White);
            Render(g, new Rectangle(0, 0, w, h));
            return bmp;
        }

        private void Render(Graphics g, Rectangle bounds)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            using var titleFont = new Font("Segoe UI", 12f, FontStyle.Bold);
            using var font = new Font("Segoe UI", 9f);
            using var small = new Font("Segoe UI", 7.5f);

            if (Categories.Count == 0 || Series.Count == 0)
            {
                TextRenderer.DrawText(g, "Alegeti un grafic din butoanele de mai sus.", font, bounds, Color.Gray,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                return;
            }

            // ---- scala Y
            var all = Series.SelectMany(s => s.Values).Where(v => !double.IsNaN(v)).ToList();
            double lo = all.Count > 0 ? all.Min() : 0, hi = all.Count > 0 ? all.Max() : 100;
            double yMin = YFromZero ? 0 : Math.Max(0, Math.Floor((lo - 5) / 10) * 10);
            double yMax = Math.Min(100, Math.Ceiling((hi + 2) / 10) * 10);
            if (yMax <= yMin) yMax = yMin + 10;

            // ---- zone
            var titleSize = g.MeasureString(Title, titleFont, bounds.Width - 20);
            int top = bounds.Top + 12 + (int)titleSize.Height + 8;
            int legendH = 22;
            int left = bounds.Left + 62, right = bounds.Right - 20;
            int bottom = bounds.Bottom - 62 - legendH;
            if (right - left < 50 || bottom - top < 50) return;
            var plot = Rectangle.FromLTRB(left, top, right, bottom);

            g.DrawString(Title, titleFont, Brushes.Black,
                new RectangleF(bounds.Left + 10, bounds.Top + 10, bounds.Width - 20, titleSize.Height),
                new StringFormat { Alignment = StringAlignment.Center });

            float Y(double v) => (float)(plot.Bottom - (v - yMin) / (yMax - yMin) * plot.Height);

            // ---- grila + axa Y
            using var gridPen = new Pen(Color.FromArgb(225, 225, 225));
            double step = (yMax - yMin) <= 30 ? 2 : (yMax - yMin) <= 60 ? 5 : 10;
            for (double v = yMin; v <= yMax + 1e-9; v += step)
            {
                float y = Y(v);
                g.DrawLine(gridPen, plot.Left, y, plot.Right, y);
                var s = v.ToString("0");
                var sz = g.MeasureString(s, font);
                g.DrawString(s, font, Brushes.DimGray, plot.Left - sz.Width - 4, y - sz.Height / 2);
            }
            g.DrawLine(Pens.Gray, plot.Left, plot.Top, plot.Left, plot.Bottom);
            g.DrawLine(Pens.Gray, plot.Left, plot.Bottom, plot.Right, plot.Bottom);

            // eticheta Y (verticala)
            var st = g.Save();
            g.TranslateTransform(bounds.Left + 14, (plot.Top + plot.Bottom) / 2f);
            g.RotateTransform(-90);
            var ylSz = g.MeasureString(YLabel, font);
            g.DrawString(YLabel, font, Brushes.Black, -ylSz.Width / 2, -ylSz.Height / 2);
            g.Restore(st);

            // ---- date
            int nc = Categories.Count, ns = Series.Count;
            float groupW = plot.Width / (float)nc;
            for (int c = 0; c < nc; c++)
            {
                float cx = plot.Left + groupW * (c + 0.5f);
                var lbl = Categories[c];
                var lsz = g.MeasureString(lbl, font);
                if (lsz.Width > groupW - 2)
                    g.DrawString(lbl, small, Brushes.Black, new RectangleF(cx - groupW / 2, plot.Bottom + 4, groupW, 30),
                        new StringFormat { Alignment = StringAlignment.Center });
                else
                    g.DrawString(lbl, font, Brushes.Black, cx - lsz.Width / 2, plot.Bottom + 4);
            }
            var xlSz = g.MeasureString(XLabel, font);
            g.DrawString(XLabel, font, Brushes.Black, (plot.Left + plot.Right - xlSz.Width) / 2, plot.Bottom + 30);

            if (Kind == ChartKind.Bars)
            {
                float inner = groupW * 0.8f;
                float bw = inner / ns;
                for (int si = 0; si < ns; si++)
                {
                    using var br = new SolidBrush(Palette[si % Palette.Length]);
                    for (int c = 0; c < nc; c++)
                    {
                        double v = Series[si].Values[c];
                        if (double.IsNaN(v)) continue;
                        float x = plot.Left + groupW * c + (groupW - inner) / 2 + bw * si;
                        float y = Y(Math.Max(v, yMin));
                        g.FillRectangle(br, x + 1, y, Math.Max(1, bw - 2), plot.Bottom - y);
                        if (bw >= 26)
                        {
                            var s = v.ToString("0.0");
                            var sz = g.MeasureString(s, small);
                            g.DrawString(s, small, Brushes.Black, x + bw / 2 - sz.Width / 2, y - sz.Height);
                        }
                    }
                }
            }
            else
            {
                for (int si = 0; si < ns; si++)
                {
                    var col = Palette[si % Palette.Length];
                    using var pen = new Pen(col, 2.2f);
                    using var br = new SolidBrush(col);
                    PointF? prev = null;
                    for (int c = 0; c < nc; c++)
                    {
                        double v = Series[si].Values[c];
                        if (double.IsNaN(v)) { prev = null; continue; }
                        var p = new PointF(plot.Left + groupW * (c + 0.5f), Y(v));
                        if (prev.HasValue) g.DrawLine(pen, prev.Value, p);
                        g.FillEllipse(br, p.X - 3.5f, p.Y - 3.5f, 7, 7);
                        if (ns <= 3)
                        {
                            var s = v.ToString("0.0");
                            var sz = g.MeasureString(s, small);
                            float ty = si % 2 == 0 ? p.Y - sz.Height - 4 : p.Y + 5;
                            g.DrawString(s, small, Brushes.Black, p.X - sz.Width / 2, ty);
                        }
                        prev = p;
                    }
                }
            }

            // ---- legenda
            float lx = plot.Left, ly = bounds.Bottom - legendH - 4;
            for (int si = 0; si < ns; si++)
            {
                using var br = new SolidBrush(Palette[si % Palette.Length]);
                var name = Series[si].Name;
                var sz = g.MeasureString(name, font);
                if (lx + 18 + sz.Width > bounds.Right - 10) { lx = plot.Left; ly -= 18; }
                g.FillRectangle(br, lx, ly + 4, 12, 12);
                g.DrawString(name, font, Brushes.Black, lx + 16, ly + 1);
                lx += 16 + sz.Width + 18;
            }
        }
    }
}
