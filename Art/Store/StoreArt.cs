using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

/// <summary>Small picture helpers for make_store_pictures.ps1. Nothing here belongs to the game.</summary>
public static class StoreArt
{
    public static Bitmap Load(string path)
    {
        using (var file = Image.FromFile(path))
        {
            var copy = new Bitmap(file.Width, file.Height, PixelFormat.Format32bppArgb);
            copy.SetResolution(96, 96);
            using (var g = Graphics.FromImage(copy)) g.DrawImage(file, new Rectangle(0, 0, file.Width, file.Height));
            return copy;
        }
    }

    static int[] Read(Bitmap b)
    {
        var data = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        var px = new int[b.Width * b.Height];
        Marshal.Copy(data.Scan0, px, 0, px.Length);
        b.UnlockBits(data);
        return px;
    }

    static Bitmap Write(int[] px, int w, int h)
    {
        var b = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        b.SetResolution(96, 96);
        var data = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        Marshal.Copy(px, 0, data.Scan0, px.Length);
        b.UnlockBits(data);
        return b;
    }

    /// <summary>Cuts away the empty border.</summary>
    public static Bitmap Trim(Bitmap b)
    {
        var px = Read(b); int w = b.Width, h = b.Height, x0 = w, y0 = h, x1 = 0, y1 = 0;
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            if (((px[y * w + x] >> 24) & 255) > 24) { x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); }
        return b.Clone(new Rectangle(x0, y0, x1 - x0 + 1, y1 - y0 + 1), PixelFormat.Format32bppArgb);
    }

    /// <summary>Only the letters of the real logo with their dark edge: the same pixels, without the fire, logs and leaves.</summary>
    public static Bitmap Letters(Bitmap logo, int edge)
    {
        var px = Read(logo); int w = logo.Width, h = logo.Height;
        var letter = new bool[px.Length];
        for (int y = 660; y < 925 && y < h; y++) for (int x = 80; x < w - 80; x++)
        {
            if (y < 677 && x > 310 && x < 1300) continue; // the logs end here
            int p = px[y * w + x], r = (p >> 16) & 255, g = (p >> 8) & 255, b = p & 255;
            if (((p >> 24) & 255) > 128 && r > 48 && (r > g + 18 && r > b + 18 || r > 120 && r >= g && g >= b)) letter[y * w + x] = true;
        }
        // Single pixels of another tone inside a letter belong to it.
        for (int round = 0; round < 3; round++)
        {
            var before = (bool[])letter.Clone();
            for (int y = 662; y < 925; y++) for (int x = 80; x < w - 80; x++)
            {
                if (before[y * w + x]) continue;
                int near = 0;
                for (int dy = -2; dy <= 2; dy++) for (int dx = -2; dx <= 2; dx++) if (before[(y + dy) * w + x + dx]) near++;
                if (near >= 14) letter[y * w + x] = true;
            }
        }
        // Drop specks: keep only large connected parts.
        var seen = new bool[px.Length]; var stack = new Stack<int>(); var part = new List<int>();
        for (int i = 0; i < px.Length; i++)
        {
            if (!letter[i] || seen[i]) continue;
            part.Clear(); stack.Push(i); seen[i] = true;
            while (stack.Count > 0)
            {
                int c = stack.Pop(), cx = c % w, cy = c / w; part.Add(c);
                for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++)
                {
                    int nx = cx + dx, ny = cy + dy; if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                    int n = ny * w + nx; if (letter[n] && !seen[n]) { seen[n] = true; stack.Push(n); }
                }
            }
            if (part.Count < 3000) foreach (int c in part) letter[c] = false;
        }
        var result = new int[px.Length];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
        {
            int i = y * w + x;
            if (letter[i]) { result[i] = px[i]; continue; }
            double best = 1e9;
            for (int dy = -edge; dy <= edge; dy++) for (int dx = -edge; dx <= edge; dx++)
            {
                int nx = x + dx, ny = y + dy; if (nx < 0 || ny < 0 || nx >= w || ny >= h || !letter[ny * w + nx]) continue;
                best = Math.Min(best, Math.Sqrt(dx * dx + dy * dy));
            }
            if (best > edge) continue;
            int a = (int)(255 * Math.Min(1, edge - best + .5));
            result[i] = (a << 24) | 0x060c0f;
        }
        return Trim(Write(result, w, h));
    }

    static ImageAttributes Clean() { var a = new ImageAttributes(); a.SetWrapMode(WrapMode.TileFlipXY); return a; }

    static void Smooth(Graphics g)
    {
        g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.CompositingQuality = CompositingQuality.HighQuality; g.SmoothingMode = SmoothingMode.HighQuality;
    }

    /// <summary>A part of a picture, at an exact size. The part is given by its middle and its width, as shares of the picture.</summary>
    public static Bitmap Cut(Bitmap source, int width, int height, double middleX, double middleY, double share)
    {
        double w = source.Width * share, h = w * height / width;
        if (h > source.Height) { h = source.Height; w = h * width / height; }
        double x = Math.Max(0, Math.Min(source.Width - w, source.Width * middleX - w / 2));
        double y = Math.Max(0, Math.Min(source.Height - h, source.Height * middleY - h / 2));
        var b = new Bitmap(width, height, PixelFormat.Format32bppArgb); b.SetResolution(96, 96);
        using (var g = Graphics.FromImage(b)) using (var a = Clean())
        { Smooth(g); g.DrawImage(source, new Rectangle(0, 0, width, height), (float)x, (float)y, (float)w, (float)h, GraphicsUnit.Pixel, a); }
        return b;
    }

    /// <summary>Darkens softly around a place, so the logo stands out. strength 0 to 1.</summary>
    public static void Shade(Bitmap b, double middleX, double middleY, double radiusX, double radiusY, double strength)
    {
        var px = Read(b); int w = b.Width, h = b.Height;
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
        {
            double dx = (x / (double)w - middleX) / radiusX, dy = (y / (double)h - middleY) / radiusY, d = dx * dx + dy * dy;
            if (d >= 1) continue;
            double keep = 1 - strength * (1 - d) * (1 - d); int p = px[y * w + x];
            px[y * w + x] = (p & unchecked((int)0xff000000)) | ((int)(((p >> 16) & 255) * keep) << 16) | ((int)(((p >> 8) & 255) * keep) << 8) | (int)((p & 255) * keep);
        }
        using (var dark = Write(px, w, h)) using (var g = Graphics.FromImage(b)) { g.CompositingMode = CompositingMode.SourceCopy; g.DrawImageUnscaled(dark, 0, 0); }
    }

    /// <summary>Puts a see-through picture on another, centered, at a width in pixels.</summary>
    public static void Put(Bitmap on, Bitmap what, double middleX, double middleY, int width)
    {
        int height = (int)Math.Round(width * what.Height / (double)what.Width);
        using (var g = Graphics.FromImage(on)) using (var a = Clean())
        {
            Smooth(g);
            var to = new Rectangle((int)Math.Round(on.Width * middleX - width / 2.0), (int)Math.Round(on.Height * middleY - height / 2.0), width, height);
            g.DrawImage(what, to, 0, 0, what.Width, what.Height, GraphicsUnit.Pixel, a);
        }
    }

    public static void SavePng(Bitmap b, string path, bool seeThrough)
    {
        if (seeThrough) { b.Save(path, ImageFormat.Png); return; }
        using (var flat = b.Clone(new Rectangle(0, 0, b.Width, b.Height), PixelFormat.Format24bppRgb)) flat.Save(path, ImageFormat.Png);
    }

    public static void SaveJpg(Bitmap b, string path)
    {
        ImageCodecInfo jpg = null; foreach (var c in ImageCodecInfo.GetImageEncoders()) if (c.MimeType == "image/jpeg") jpg = c;
        using (var flat = b.Clone(new Rectangle(0, 0, b.Width, b.Height), PixelFormat.Format24bppRgb)) using (var p = new EncoderParameters(1))
        { p.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 95L); flat.Save(path, jpg, p); }
    }
}
