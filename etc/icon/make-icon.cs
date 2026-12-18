#:package SkiaSharp@3.119.4
// Draws the app icon and writes FinishImageExporter.ico and FinishImageExporter.icns into FinishImageExporter.App/Assets.
// Run from the repository root: dotnet run etc/icon/make-icon.cs  (macOS: iconutil makes the .icns.)
using System.Diagnostics;
using SkiaSharp;

var assets = Path.GetFullPath("FinishImageExporter.App/Assets");
var work = Directory.CreateTempSubdirectory("fie-icon-").FullName;

byte[] Draw(int size)
{
    using var surface = SKSurface.Create(new SKImageInfo(size, size, SKColorType.Rgba8888, SKAlphaType.Premul));
    var c = surface.Canvas;
    c.Clear(SKColors.Transparent);
    var s = size / 256f;
    // Navy rounded square with the accent blue at the top.
    using var bg = new SKPaint { IsAntialias = true, Shader = SKShader.CreateLinearGradient(new SKPoint(0, 0), new SKPoint(0, size), [new SKColor(0x17, 0x77, 0xB0), new SKColor(0x13, 0x20, 0x2E)], SKShaderTileMode.Clamp) };
    c.DrawRoundRect(new SKRect(8 * s, 8 * s, 248 * s, 248 * s), 44 * s, 44 * s, bg);
    // The finish image: a light strip with skater-like columns.
    using var ice = new SKPaint { IsAntialias = true, Color = new SKColor(0xE6, 0xF1, 0xF9) };
    c.DrawRoundRect(new SKRect(36 * s, 64 * s, 220 * s, 192 * s), 10 * s, 10 * s, ice);
    using var body = new SKPaint { IsAntialias = true, Color = new SKColor(0x3D, 0x48, 0x54) };
    foreach (var (x, w, top) in new[] { (60f, 22f, 92f), (104f, 26f, 84f), (160f, 22f, 98f) })
    {
        c.DrawRoundRect(new SKRect(x * s, top * s, (x + w) * s, 180 * s), 8 * s, 8 * s, body);
        c.DrawOval(new SKRect((x + 2) * s, (top - 20) * s, (x + w - 2) * s, (top - 2) * s), body);
    }
    // The yellow finish line with a dark outline.
    using var outline = new SKPaint { IsAntialias = true, Color = new SKColor(0x10, 0x10, 0x10) };
    using var line = new SKPaint { IsAntialias = true, Color = new SKColor(0xFF, 0xE0, 0x00) };
    c.DrawRect(new SKRect(141 * s, 44 * s, 153 * s, 212 * s), outline);
    c.DrawRect(new SKRect(144 * s, 44 * s, 150 * s, 212 * s), line);
    using var img = surface.Snapshot();
    using var data = img.Encode(SKEncodedImageFormat.Png, 100);
    return data.ToArray();
}

// .ico with PNG entries (Windows Vista and later read them).
int[] icoSizes = [16, 24, 32, 48, 64, 128, 256];
var pngs = icoSizes.Select(Draw).ToList();
using (var ico = new BinaryWriter(File.Create(Path.Combine(assets, "FinishImageExporter.ico"))))
{
    ico.Write((short)0); ico.Write((short)1); ico.Write((short)icoSizes.Length);
    var offset = 6 + 16 * icoSizes.Length;
    for (var i = 0; i < icoSizes.Length; i++)
    {
        var size = icoSizes[i];
        ico.Write((byte)(size >= 256 ? 0 : size)); ico.Write((byte)(size >= 256 ? 0 : size));
        ico.Write((byte)0); ico.Write((byte)0); ico.Write((short)1); ico.Write((short)32);
        ico.Write(pngs[i].Length); ico.Write(offset);
        offset += pngs[i].Length;
    }
    foreach (var png in pngs) ico.Write(png);
}

// .icns with iconutil (macOS only).
var iconset = Path.Combine(work, "FinishImageExporter.iconset");
Directory.CreateDirectory(iconset);
foreach (var size in new[] { 16, 32, 128, 256, 512 })
{
    File.WriteAllBytes(Path.Combine(iconset, $"icon_{size}x{size}.png"), Draw(size));
    File.WriteAllBytes(Path.Combine(iconset, $"icon_{size}x{size}@2x.png"), Draw(size * 2));
}
File.WriteAllBytes(Path.Combine(assets, "icon-256.png"), Draw(256));
if (OperatingSystem.IsMacOS())
{
    Process.Start("iconutil", ["-c", "icns", iconset, "-o", Path.Combine(assets, "FinishImageExporter.icns")])!.WaitForExit();
}
Directory.Delete(work, true);
Console.WriteLine("Wrote the icons to " + assets);
