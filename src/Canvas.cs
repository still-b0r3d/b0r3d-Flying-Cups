using System;
using System.Collections.Generic;
using System.Drawing;

namespace FlyingCups
{
    // One screen's picture in memory, made once and kept from frame to frame. It notes where
    // something was painted, so only those parts are wiped for the next frame and copied to the
    // window: on a 4K screen that is about an eighth of the picture.
    sealed unsafe class Canvas : IDisposable
    {
        const uint Black = 0xFF000000;
        const ulong TwoBlack = 0xFF000000FF000000;

        // The parts to copy are kept in tiles; this is what a tile's number says.
        const int TileSize = 32;
        const byte PaintedNow = 1;
        const byte PaintedBefore = 2;

        public readonly int Width;
        public readonly int Height;

        // 0xAARRGGBB, left to right, top row first, with no gap between the rows
        public readonly uint* Pixels;

        readonly int tilesAcross;
        readonly int tilesDown;
        readonly byte[] tiles;
        readonly int[] regionData;
        readonly List<Rectangle> painted = new List<Rectangle>(1024);
        readonly IntPtr previousBitmap;
        IntPtr dc;
        IntPtr bitmap;

        public Canvas(int width, int height)
        {
            Width = width;
            Height = height;

            var info = new NativeMethods.BITMAPINFOHEADER();
            info.Size = 40;
            info.Width = width;
            info.Height = -height; // minus: the top row comes first
            info.Planes = 1;
            info.BitCount = 32;

            IntPtr bits;
            dc = NativeMethods.CreateCompatibleDC(IntPtr.Zero);
            bitmap = NativeMethods.CreateDIBSection(dc, ref info, 0, out bits, IntPtr.Zero, 0);
            if (bitmap == IntPtr.Zero)
            {
                NativeMethods.DeleteDC(dc);
                throw new OutOfMemoryException("No memory for a picture of " + width + "x" + height + ".");
            }
            previousBitmap = NativeMethods.SelectObject(dc, bitmap);
            Pixels = (uint*)bits;

            tilesAcross = (width + TileSize - 1) / TileSize;
            tilesDown = (height + TileSize - 1) / TileSize;
            tiles = new byte[tilesAcross * tilesDown];
            regionData = new int[8 + 4 * ((tilesAcross + 1) / 2) * tilesDown];

            // A new picture has to be wiped and shown as a whole once.
            MarkPainted(0, 0, width, height);
        }

        // Wipes what the last frame painted. Everything is black again after this.
        public void StartFrame()
        {
            for (int i = 0; i < painted.Count; i++)
            {
                Rectangle r = painted[i];
                for (int y = r.Top; y < r.Bottom; y++)
                {
                    uint* row = Pixels + y * Width;
                    for (int x = r.Left; x < r.Right; x++)
                        row[x] = Black;
                }
            }
            painted.Clear();

            for (int i = 0; i < tiles.Length; i++)
                tiles[i] = (tiles[i] & PaintedNow) != 0 ? PaintedBefore : (byte)0;
        }

        // Notes that something is painted here. The edges must lie inside the picture
        // (right and bottom are the first column and row that stay free).
        public void MarkPainted(int left, int top, int right, int bottom)
        {
            painted.Add(Rectangle.FromLTRB(left, top, right, bottom));
            for (int ty = top / TileSize; ty * TileSize < bottom; ty++)
            {
                for (int tx = left / TileSize; tx * TileSize < right; tx++)
                    tiles[ty * tilesAcross + tx] |= PaintedNow;
            }
        }

        // Dims the rows of what was painted in this frame. Each row keeps its share of 256, and the shares
        // repeat down the screen. A tile is dimmed once, however many cups overlap on it.
        public void DimRows(int[] shares)
        {
            for (int ty = 0; ty < tilesDown; ty++)
            {
                int bottom = Math.Min(Height, (ty + 1) * TileSize);
                for (int tx = 0; tx < tilesAcross; tx++)
                {
                    if ((tiles[ty * tilesAcross + tx] & PaintedNow) == 0) continue;
                    int left = tx * TileSize;
                    int right = Math.Min(Width, left + TileSize);
                    for (int y = ty * TileSize; y < bottom; y++)
                    {
                        uint share = (uint)shares[y % shares.Length];
                        if (share >= 256) continue;
                        uint* row = Pixels + y * Width;
                        int x = left;

                        // Two pixels at a time, and at once past the many black ones
                        for (; x + 1 < right; x += 2)
                        {
                            ulong two = *(ulong*)(row + x);
                            if (two == TwoBlack) continue;
                            ulong rb = (two & 0x00FF00FF00FF00FF) * share >> 8 & 0x00FF00FF00FF00FF;
                            ulong g = (two >> 8 & 0x000000FF000000FF) * share & 0x0000FF000000FF00;
                            *(ulong*)(row + x) = TwoBlack | rb | g;
                        }
                        if (x < right)
                        {
                            uint rb = (row[x] & 0xFF00FF) * share >> 8 & 0xFF00FF;
                            uint g = (row[x] >> 8 & 0xFF) * share & 0xFF00;
                            row[x] = Black | rb | g;
                        }
                    }
                }
            }
        }

        // The parts that can differ from the frame before, as a Windows region. The caller deletes it.
        public IntPtr CreateChangedRegion()
        {
            int count = 0;
            for (int ty = 0; ty < tilesDown; ty++)
            {
                int tx = 0;
                while (tx < tilesAcross)
                {
                    int first = tx;
                    while (tx < tilesAcross && tiles[ty * tilesAcross + tx] != 0) tx++;
                    if (tx > first)
                    {
                        int at = 8 + 4 * count++;
                        regionData[at] = first * TileSize;
                        regionData[at + 1] = ty * TileSize;
                        regionData[at + 2] = Math.Min(Width, tx * TileSize);
                        regionData[at + 3] = Math.Min(Height, (ty + 1) * TileSize);
                    }
                    else
                    {
                        tx++;
                    }
                }
            }

            // The RGNDATA header: its own size, "rectangles", how many, their size, and the area they lie in
            regionData[0] = 32;
            regionData[1] = 1;
            regionData[2] = count;
            regionData[3] = count * 16;
            regionData[4] = 0;
            regionData[5] = 0;
            regionData[6] = Width;
            regionData[7] = Height;
            fixed (int* data = regionData)
                return NativeMethods.ExtCreateRegion(IntPtr.Zero, 32 + count * 16, data);
        }

        public void CopyTo(IntPtr targetDc)
        {
            NativeMethods.BitBlt(targetDc, 0, 0, Width, Height, dc, 0, 0, NativeMethods.SRCCOPY);
        }

        public void Dispose()
        {
            if (dc == IntPtr.Zero) return;
            NativeMethods.SelectObject(dc, previousBitmap);
            NativeMethods.DeleteObject(bitmap);
            NativeMethods.DeleteDC(dc);
            bitmap = IntPtr.Zero;
            dc = IntPtr.Zero;
        }
    }
}
