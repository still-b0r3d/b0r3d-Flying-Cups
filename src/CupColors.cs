using System;

namespace FlyingCups
{
    // The colors of the cups when they're mixed. Each one is the green cup with its colors turned
    // around the color wheel, so light and shadow stay as they are in the picture.
    static class CupColors
    {
        public const int Count = 6;

        // How far each one is turned, in degrees, and how strong its color is
        static readonly double[] Turn = { 0, 95, 165, 225, 275, 0 }; // green, blue, purple, pink, orange, grey
        static readonly double[] Strength = { 1, 1.15, 1.15, 1.25, 1.35, 0 };

        // Changes green pixels to one of the colors. They are 0xAARRGGBB, with the colors already times the alpha.
        public static void Paint(int[] pixels, int color)
        {
            // How much red, green and blue count for the brightness that the eye sees
            double[] light = { 0.213, 0.715, 0.072 };

            // The usual matrix that turns colors and keeps their brightness, as in CSS and SVG
            double cos = Math.Cos(Turn[color] * Math.PI / 180.0);
            double sin = Math.Sin(Turn[color] * Math.PI / 180.0);
            double[] bySin = { -light[0], -light[1], 1 - light[2], 0.143, 0.140, -0.283, light[0] - 1, light[1], light[2] };
            var matrix = new int[9]; // in 1/65536
            for (int i = 0; i < 9; i++)
            {
                double grey = light[i % 3];
                double own = i % 4 == 0 ? 1 : 0;
                double turned = grey + cos * (own - grey) + sin * bySin[i];
                matrix[i] = (int)Math.Round((grey + (turned - grey) * Strength[color]) * 65536.0);
            }

            for (int i = 0; i < pixels.Length; i++)
            {
                int alpha = pixels[i] >> 24 & 255;
                if (alpha == 0) continue;
                int r = pixels[i] >> 16 & 255;
                int g = pixels[i] >> 8 & 255;
                int b = pixels[i] & 255;
                pixels[i] = alpha << 24 |
                    Mix(matrix, 0, r, g, b, alpha) << 16 |
                    Mix(matrix, 3, r, g, b, alpha) << 8 |
                    Mix(matrix, 6, r, g, b, alpha);
            }
        }

        static int Mix(int[] matrix, int row, int r, int g, int b, int alpha)
        {
            int mixed = matrix[row] * r + matrix[row + 1] * g + matrix[row + 2] * b + 32768 >> 16;
            return Math.Max(0, Math.Min(alpha, mixed));
        }
    }
}
