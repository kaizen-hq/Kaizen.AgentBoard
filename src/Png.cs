using System.IO.Compression;

internal static class Png
{
    public static (byte[] Rgba, int Width, int Height) DecodeRgba(byte[] png)
    {
        if (png.Length < 8 || png[0] != 137 || png[1] != 80 || png[2] != 78 || png[3] != 71)
            throw new InvalidOperationException("Not a PNG.");

        var offset = 8;
        var width = 0;
        var height = 0;
        using var idat = new MemoryStream();
        while (offset + 8 <= png.Length)
        {
            var length = ReadInt(png, offset);
            var type = System.Text.Encoding.ASCII.GetString(png, offset + 4, 4);
            var data = offset + 8;
            if (data + length + 4 > png.Length)
                throw new InvalidOperationException("Truncated PNG.");
            if (type == "IHDR")
            {
                width = ReadInt(png, data);
                height = ReadInt(png, data + 4);
                if (png[data + 8] != 8 || png[data + 9] != 6 || png[data + 12] != 0)
                    throw new InvalidOperationException("PNG must be 8-bit RGBA and non-interlaced.");
            }
            else if (type == "IDAT")
            {
                idat.Write(png, data, length);
            }
            else if (type == "IEND")
            {
                break;
            }

            offset = data + length + 4;
        }

        if (width <= 0 || height <= 0)
            throw new InvalidOperationException("PNG is missing IHDR.");

        var compressed = idat.ToArray();
        if (compressed.Length < 6)
            throw new InvalidOperationException("PNG is missing image data.");

        using var input = new MemoryStream(compressed, 2, compressed.Length - 6);
        using var inflate = new DeflateStream(input, CompressionMode.Decompress);
        using var raw = new MemoryStream();
        inflate.CopyTo(raw);
        var filtered = raw.ToArray();
        var stride = width * 4;
        var expected = height * (stride + 1);
        if (filtered.Length < expected)
            throw new InvalidOperationException("PNG image data is incomplete.");

        var rgba = new byte[height * stride];
        var prior = new byte[stride];
        for (var y = 0; y < height; y++)
        {
            var row = y * (stride + 1);
            var filter = filtered[row];
            var dest = y * stride;
            for (var x = 0; x < stride; x++)
            {
                var value = filtered[row + 1 + x];
                var left = x >= 4 ? rgba[dest + x - 4] : (byte)0;
                var up = prior[x];
                var upLeft = x >= 4 ? prior[x - 4] : (byte)0;
                rgba[dest + x] = filter switch
                {
                    0 => value,
                    1 => (byte)(value + left),
                    2 => (byte)(value + up),
                    3 => (byte)(value + ((left + up) / 2)),
                    4 => (byte)(value + Paeth(left, up, upLeft)),
                    _ => throw new InvalidOperationException("Unsupported PNG filter.")
                };
            }

            Buffer.BlockCopy(rgba, dest, prior, 0, stride);
        }

        return (rgba, width, height);
    }

    static int ReadInt(byte[] data, int offset) =>
        (data[offset] << 24) | (data[offset + 1] << 16) | (data[offset + 2] << 8) | data[offset + 3];

    static byte Paeth(byte left, byte up, byte upLeft)
    {
        var p = left + up - upLeft;
        var pa = Math.Abs(p - left);
        var pb = Math.Abs(p - up);
        var pc = Math.Abs(p - upLeft);
        if (pa <= pb && pa <= pc)
            return left;
        return pb <= pc ? up : upLeft;
    }
}
