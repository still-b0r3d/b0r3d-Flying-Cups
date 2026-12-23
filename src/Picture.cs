namespace FlyingCups
{
    // A picture that is ready to be drawn, with a clear border of one pixel around it.
    sealed class Picture
    {
        // The size without the border
        public readonly int Width;
        public readonly int Height;

        // (Width + 2) * (Height + 2) pixels, 0xAARRGGBB with the colors already times the alpha
        public readonly int[] Pixels;

        public Picture(int width, int height)
        {
            Width = width;
            Height = height;
            Pixels = new int[(width + 2) * (height + 2)];
        }
    }
}
