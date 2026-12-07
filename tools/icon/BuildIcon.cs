// Builds the icon files from the master SVG. Run by hand after the master changes: dotnet run tools/icon/BuildIcon.cs
#:package Svg@3.4.8
#:property TargetFramework=net10.0-windows
#:property PublishAot=false

using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.CompilerServices;
using Svg;

var app = Path.GetFullPath(Path.Combine(ScriptFolder(), "..", "..", "src", "BookTranslator.App"));
var master = Path.Combine(app, "Icon", "app-icon.svg");

var images = new[] { 16, 20, 24, 32, 48, 256 }
    .Select(size => (Size: size, Data: size == 256 ? Png(size) : Bmp(size)))
    .ToList();

var ico = Path.Combine(app, "Icon", "app.ico");
using (var writer = new BinaryWriter(File.Create(ico)))
{
    writer.Write((short)0); // reserved
    writer.Write((short)1); // type: icon
    writer.Write((short)images.Count);
    var offset = 6 + 16 * images.Count;
    foreach (var (size, data) in images)
    {
        writer.Write((byte)(size % 256)); // 0 means 256
        writer.Write((byte)(size % 256));
        writer.Write((byte)0); // no palette
        writer.Write((byte)0); // reserved
        writer.Write((short)1); // planes
        writer.Write((short)32); // bits per pixel
        writer.Write(data.Length);
        writer.Write(offset);
        offset += data.Length;
    }
    foreach (var (_, data) in images) writer.Write(data);
}

File.Copy(ico, Path.Combine(app, "wwwroot", "favicon.ico"), overwrite: true);
File.Copy(master, Path.Combine(app, "wwwroot", "favicon.svg"), overwrite: true);
Console.WriteLine($"Written: {ico}, wwwroot/favicon.ico, wwwroot/favicon.svg");

Bitmap Render(int size)
{
    var document = SvgDocument.Open(master);
    var detail = document.GetElementById("detail")
                 ?? throw new InvalidOperationException("The master has no element with id \"detail\".");
    if (size < 32) detail.Parent.Children.Remove(detail);
    return document.Draw(size, size);
}

byte[] Png(int size)
{
    using var bitmap = Render(size);
    using var stream = new MemoryStream();
    bitmap.Save(stream, ImageFormat.Png);
    return stream.ToArray();
}

// A DIB as an ICO holds it: header with doubled height, BGRA rows bottom-up, then the 1-bit AND mask.
byte[] Bmp(int size)
{
    using var bitmap = Render(size);
    var maskStride = (size + 31) / 32 * 4;
    var mask = new byte[maskStride * size];
    using var stream = new MemoryStream();
    using var writer = new BinaryWriter(stream);
    writer.Write(40); // header size
    writer.Write(size);
    writer.Write(size * 2);
    writer.Write((short)1);
    writer.Write((short)32);
    writer.Write(0); // no compression
    writer.Write(size * size * 4 + mask.Length);
    writer.Write(0L); // resolution
    writer.Write(0L); // palette
    for (var row = 0; row < size; row++)
    {
        for (var x = 0; x < size; x++)
        {
            var pixel = bitmap.GetPixel(x, size - 1 - row);
            writer.Write(pixel.B);
            writer.Write(pixel.G);
            writer.Write(pixel.R);
            writer.Write(pixel.A);
            if (pixel.A == 0) mask[row * maskStride + x / 8] |= (byte)(0x80 >> (x % 8));
        }
    }
    writer.Write(mask);
    writer.Flush();
    return stream.ToArray();
}

static string ScriptFolder([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;
