namespace SproutlingTrek.Core.Graphics;

/// <summary>A simple 32-bit ARGB pixel buffer with a few drawing primitives.</summary>
public sealed class Canvas
{
    public Canvas(int width, int height)
    {
        Width = width;
        Height = height;
        Pixels = new int[width * height];
    }

    public int Width { get; }
    public int Height { get; }
    public int[] Pixels { get; }

    public static int Rgb(int r, int g, int b) => unchecked((int)0xFF000000) | (r << 16) | (g << 8) | b;

    public static int Hex(uint rgb) => unchecked((int)(0xFF000000 | rgb));

    public static int Mix(int a, int b, double t)
    {
        t = Math.Clamp(t, 0, 1);
        int ar = (a >> 16) & 255, ag = (a >> 8) & 255, ab = a & 255;
        int br = (b >> 16) & 255, bg = (b >> 8) & 255, bb = b & 255;
        return Rgb((int)(ar + (br - ar) * t), (int)(ag + (bg - ag) * t), (int)(ab + (bb - ab) * t));
    }

    public static int Shade(int c, double f)
    {
        int r = (int)Math.Clamp(((c >> 16) & 255) * f, 0, 255);
        int g = (int)Math.Clamp(((c >> 8) & 255) * f, 0, 255);
        int b = (int)Math.Clamp((c & 255) * f, 0, 255);
        return Rgb(r, g, b);
    }

    public void Clear(int c) => Array.Fill(Pixels, c);

    public void Set(int x, int y, int c)
    {
        if ((uint)x < (uint)Width && (uint)y < (uint)Height) Pixels[y * Width + x] = c;
    }

    public int Get(int x, int y) => (uint)x < (uint)Width && (uint)y < (uint)Height ? Pixels[y * Width + x] : 0;

    public void Blend(int x, int y, int c, double alpha)
    {
        if ((uint)x < (uint)Width && (uint)y < (uint)Height)
            Pixels[y * Width + x] = Mix(Pixels[y * Width + x], c, alpha);
    }

    public void FillRect(int x, int y, int w, int h, int c)
    {
        int x0 = Math.Max(0, x), y0 = Math.Max(0, y);
        int x1 = Math.Min(Width, x + w), y1 = Math.Min(Height, y + h);
        for (int yy = y0; yy < y1; yy++)
            Array.Fill(Pixels, c, yy * Width + x0, Math.Max(0, x1 - x0));
    }

    public void BlendRect(int x, int y, int w, int h, int c, double alpha)
    {
        for (int yy = y; yy < y + h; yy++)
            for (int xx = x; xx < x + w; xx++)
                Blend(xx, yy, c, alpha);
    }

    public void Rect(int x, int y, int w, int h, int c)
    {
        FillRect(x, y, w, 1, c);
        FillRect(x, y + h - 1, w, 1, c);
        FillRect(x, y, 1, h, c);
        FillRect(x + w - 1, y, 1, h, c);
    }

    public void FillCircle(int cx, int cy, int r, int c)
    {
        for (int y = -r; y <= r; y++)
            for (int x = -r; x <= r; x++)
                if (x * x + y * y <= r * r + r / 2) Set(cx + x, cy + y, c);
    }

    public void Line(int x0, int y0, int x1, int y1, int c)
    {
        int dx = Math.Abs(x1 - x0), sx = x0 < x1 ? 1 : -1;
        int dy = -Math.Abs(y1 - y0), sy = y0 < y1 ? 1 : -1;
        int err = dx + dy;
        while (true)
        {
            Set(x0, y0, c);
            if (x0 == x1 && y0 == y1) break;
            int e2 = 2 * err;
            if (e2 >= dy) { err += dy; x0 += sx; }
            if (e2 <= dx) { err += dx; y0 += sy; }
        }
    }

    /// <summary>
    /// Draws a small pixel-art picture given as rows of characters, using a palette lookup.
    /// '.' and ' ' are transparent. Mirrors horizontally when flip is true.
    /// </summary>
    public void Sprite(int x, int y, string[] rows, Func<char, int> palette, bool flip = false, int scale = 1)
    {
        for (int r = 0; r < rows.Length; r++)
        {
            string row = rows[r];
            for (int i = 0; i < row.Length; i++)
            {
                char ch = row[flip ? row.Length - 1 - i : i];
                if (ch is '.' or ' ') continue;
                int c = palette(ch);
                if (scale == 1) Set(x + i, y + r, c);
                else FillRect(x + i * scale, y + r * scale, scale, scale, c);
            }
        }
    }

    public void CopyTo(int[] dest) => Array.Copy(Pixels, dest, Pixels.Length);
}
