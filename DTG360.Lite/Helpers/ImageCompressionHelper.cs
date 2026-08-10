using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace DTG360.Lite.Helpers
{
    public static class ImageCompressionHelper
    {
        private const long MaxFileSizeBytes = 490 * 1024; // 490 KB target

        public static byte[] CompressImage(Bitmap originalBitmap)
        {
            float scale = 1.0f;
            long quality = 75;
            byte[] lastBytes = Array.Empty<byte>();

            while (true)
            {
                int targetWidth = (int)(originalBitmap.Width * scale);
                int targetHeight = (int)(originalBitmap.Height * scale);

                if (targetWidth <= 0) targetWidth = 1;
                if (targetHeight <= 0) targetHeight = 1;

                Bitmap? resized = null;
                try
                {
                    if (scale < 1.0f)
                    {
                        resized = ResizeBitmap(originalBitmap, targetWidth, targetHeight);
                    }

                    Bitmap currentBitmap = resized ?? originalBitmap;

                    using (var ms = new MemoryStream())
                    {
                        ImageCodecInfo? jpegCodec = GetEncoder(ImageFormat.Jpeg);
                        if (jpegCodec == null)
                        {
                            currentBitmap.Save(ms, ImageFormat.Jpeg);
                        }
                        else
                        {
                            using (var encoderParameters = new EncoderParameters(1))
                            {
                                encoderParameters.Param[0] = new EncoderParameter(Encoder.Quality, quality);
                                currentBitmap.Save(ms, jpegCodec, encoderParameters);
                            }
                        }

                        byte[] bytes = ms.ToArray();
                        if (bytes.Length <= MaxFileSizeBytes)
                        {
                            return bytes;
                        }

                        lastBytes = bytes;
                    }
                }
                finally
                {
                    resized?.Dispose();
                }

                if (quality > 40)
                {
                    quality -= 10;
                }
                else
                {
                    scale *= 0.85f;
                    quality = 70;
                }

                if (scale < 0.15f || (scale < 0.25f && quality < 30))
                {
                    break;
                }
            }

            return lastBytes;
        }

        private static Bitmap ResizeBitmap(Bitmap source, int width, int height)
        {
            var result = new Bitmap(width, height);
            using (var g = Graphics.FromImage(result))
            {
                g.CompositingQuality = CompositingQuality.HighQuality;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(source, 0, 0, width, height);
            }
            return result;
        }

        private static ImageCodecInfo? GetEncoder(ImageFormat format)
        {
            ImageCodecInfo[] codecs = ImageCodecInfo.GetImageEncoders();
            foreach (ImageCodecInfo codec in codecs)
            {
                if (codec.FormatID == format.Guid)
                {
                    return codec;
                }
            }
            return null;
        }
    }
}
