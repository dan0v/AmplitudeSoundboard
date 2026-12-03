/*
    AmplitudeSoundboard
    Copyright (C) 2021-2026 dan0v
    https://git.dan0v.com/AmplitudeSoundboard

    This file is part of AmplitudeSoundboard.

    AmplitudeSoundboard is free software: you can redistribute it and/or modify
    it under the terms of the GNU General Public License as published by
    the Free Software Foundation, either version 3 of the License, or
    (at your option) any later version.

    AmplitudeSoundboard is distributed in the hope that it will be useful,
    but WITHOUT ANY WARRANTY; without even the implied warranty of
    MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
    GNU General Public License for more details.

    You should have received a copy of the GNU General Public License
    along with AmplitudeSoundboard.  If not, see <https://www.gnu.org/licenses/>.
*/

using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using System;
using System.IO;
using System.Runtime.InteropServices;

namespace Amplitude.Helpers
{
    class ImageOrientation
    {
        private static readonly byte[] ExifHeader = [0x45, 0x78, 0x69, 0x66, 0x00, 0x00]; // "Exif\0\0"

        // Reads the EXIF orientation (tag 0x0112) of a JPEG file, 1 if absent or unreadable
        private static int ReadExifOrientation(string filePath)
        {
            try
            {
                using FileStream stream = File.OpenRead(filePath);

                if (stream.ReadByte() != 0xFF || stream.ReadByte() != 0xD8) // Not a JPEG
                {
                    return 1;
                }

                while (stream.Position + 4 <= stream.Length)
                {
                    // Marker segments are preceded by 0xFF, optionally followed by fill bytes
                    if (stream.ReadByte() != 0xFF)
                    {
                        return 1;
                    }
                    int marker;
                    do
                    {
                        marker = stream.ReadByte();
                    }
                    while (marker == 0xFF || marker == 0x01 || (marker >= 0xD0 && marker <= 0xD9));

                    if (marker == 0xDA) // Start of scan, the EXIF data always precedes it
                    {
                        return 1;
                    }

                    // Segment lengths are stored big-endian
                    ushort segmentLength = (ushort)(stream.ReadByte() << 8 | stream.ReadByte());
                    if (segmentLength < 2)
                    {
                        return 1;
                    }

                    if (marker == 0xE1) // APP1, which holds the EXIF data
                    {
                        byte[] header = new byte[6];
                        int read = stream.Read(header, 0, 6);
                        if (read == 6 && header.AsSpan().SequenceEqual(ExifHeader))
                        {
                            return ReadOrientationFromExifTiffHeader(stream);
                        }
                        // Some other APP1 payload, e.g. XMP; continue past this segment
                        stream.Position += segmentLength - 2 - read;
                    }
                    else
                    {
                        // Skip the rest of the segment
                        stream.Position += segmentLength - 2;
                    }
                }
            }
            catch (Exception) { }
            return 1;
        }

        private static int ReadOrientationFromExifTiffHeader(FileStream stream)
        {
            long tiffStart = stream.Position;
            byte[] header = new byte[8];
            if (stream.Read(header, 0, 8) < 8)
            {
                return 1;
            }

            bool littleEndian = header[0] == 0x49 && header[1] == 0x49; // "II"
            if (!littleEndian && !(header[0] == 0x4D && header[1] == 0x4D)) // "MM"
            {
                return 1;
            }

            ushort ReadUInt16(byte[] bytes, int index) => littleEndian
                ? (ushort)(bytes[index] | bytes[index + 1] << 8)
                : (ushort)(bytes[index] << 8 | bytes[index + 1]);

            long ReadUInt32(byte[] bytes, int index) => littleEndian
                ? (uint)(bytes[index] | bytes[index + 1] << 8 | bytes[index + 2] << 16 | bytes[index + 3] << 24)
                : (uint)(bytes[index] << 24 | bytes[index + 1] << 16 | bytes[index + 2] << 8 | bytes[index + 3]);

            // The first image file directory follows the TIFF header, at the offset stored in it
            long directoryOffset = tiffStart + ReadUInt32(header, 4);
            byte[] entryCount = new byte[2];
            if (directoryOffset + 2 > stream.Length || stream.Seek(directoryOffset, SeekOrigin.Begin) != directoryOffset || stream.Read(entryCount, 0, 2) < 2)
            {
                return 1;
            }

            byte[] entry = new byte[12];
            for (int i = 0; i < ReadUInt16(entryCount, 0); i++)
            {
                if (stream.Read(entry, 0, 12) < 12)
                {
                    return 1;
                }
                if (ReadUInt16(entry, 0) == 0x0112) // Orientation
                {
                    // SHORT values fit inside the entry itself; only the values 1 to 8 are defined
                    int orientation = ReadUInt16(entry, 8);
                    return orientation >= 1 && orientation <= 8 ? orientation : 1;
                }
            }
            return 1;
        }

        // Loads a bitmap scaled to the intended size, upright according to the EXIF orientation of the file
        public static Bitmap LoadScaledBitmap(string filePath, double intendedWidth, double intendedHeight, double desktopScaling)
        {
            using var source = new Bitmap(filePath);
            int orientation = ReadExifOrientation(filePath);

            PixelSize imageSize = source.PixelSize;
            if (orientation >= 5 && orientation <= 8)
            {
                // The stored image is rotated sideways, so its dimensions are swapped
                imageSize = new PixelSize(imageSize.Height, imageSize.Width);
            }

            // Scale the image to match the larger dimension of the intended size, in device pixels
            double scaleFactor = intendedWidth > intendedHeight ? imageSize.Width / intendedWidth : imageSize.Height / intendedHeight;
            scaleFactor /= desktopScaling;
            var destinationSize = new PixelSize((int)(imageSize.Width / scaleFactor), (int)(imageSize.Height / scaleFactor));

            return CreateScaledBitmap(source, orientation, destinationSize);
        }

        // Returns the bitmap scaled to the given size, upright according to its EXIF orientation,
        // rendering the rotation and the scaling in a single pass
        private static Bitmap CreateScaledBitmap(Bitmap source, int orientation, PixelSize destinationSize)
        {
            if (orientation <= 1 || orientation > 8)
            {
                return source.CreateScaledBitmap(destinationSize, BitmapInterpolationMode.HighQuality);
            }

            int width = source.PixelSize.Width;
            int height = source.PixelSize.Height;

            // Rotation needed to display each EXIF orientation upright
            Matrix rotation = orientation switch
            {
                2 => new Matrix(-1, 0, 0, 1, width, 0), // Flipped horizontally
                3 => new Matrix(-1, 0, 0, -1, width, height), // Rotated 180°
                4 => new Matrix(1, 0, 0, -1, 0, height), // Flipped vertically
                5 => new Matrix(0, 1, 1, 0, 0, 0), // Transposed
                6 => new Matrix(0, 1, -1, 0, height, 0), // Rotated 90°
                7 => new Matrix(0, -1, -1, 0, height, width), // Transverse
                _ => new Matrix(0, -1, 1, 0, 0, width), // Rotated 270°
            };

            // Scale the rotated image onto the destination; the innermost transform applies first
            var rotatedSize = orientation >= 5 ? new PixelSize(height, width) : new PixelSize(width, height);
            double scaleX = (double)destinationSize.Width / rotatedSize.Width;
            double scaleY = (double)destinationSize.Height / rotatedSize.Height;

            using var scaled = new RenderTargetBitmap(destinationSize, source.Dpi);
            using (DrawingContext context = scaled.CreateDrawingContext())
            {
                using (context.PushTransform(new Matrix(scaleX, 0, 0, scaleY, 0, 0)))
                {
                    using (context.PushTransform(rotation))
                    {
                        context.DrawImage(source, new Rect(0, 0, width, height));
                    }
                }
            }

            // Copy the rendered pixels into an immutable bitmap, which is safe to hand to the UI thread
            PixelFormat format = scaled.Format ?? PixelFormats.Bgra8888;
            AlphaFormat alphaFormat = scaled.AlphaFormat ?? AlphaFormat.Premul;
            int stride = (destinationSize.Width * format.BitsPerPixel + 7) / 8;
            byte[] pixels = new byte[stride * destinationSize.Height];
            GCHandle pixelsHandle = GCHandle.Alloc(pixels, GCHandleType.Pinned);
            try
            {
                scaled.CopyPixels(new PixelRect(destinationSize), pixelsHandle.AddrOfPinnedObject(), pixels.Length, stride);
                return new Bitmap(format, alphaFormat, pixelsHandle.AddrOfPinnedObject(), destinationSize, source.Dpi, stride);
            }
            finally
            {
                pixelsHandle.Free();
            }
        }
    }
}
