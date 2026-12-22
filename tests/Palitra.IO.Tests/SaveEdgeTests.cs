using System.Buffers.Binary;
using Palitra.Core;
using Xunit;

namespace Palitra.IO.Tests;

public sealed class SaveEdgeTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("palitra-io-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string In(string name) => Path.Combine(_folder, name);

    private static void Save(Document d, string path) => ImageFile.Save(d, path, new SaveOptions());

    [Theory]
    [InlineData(UnixFileMode.UserRead)]
    [InlineData(UnixFileMode.UserRead | UnixFileMode.GroupRead | UnixFileMode.OtherRead)]
    public void A_read_only_file_is_not_replaced(UnixFileMode mode)
    {
        if (OperatingSystem.IsWindows()) return;
        Save(new Document(2, 2), In("a.png"));
        File.SetUnixFileMode(In("a.png"), mode);
        var before = File.ReadAllBytes(In("a.png"));
        var d = new Document(3, 3);
        d.AddLayer();

        var error = Assert.Throws<UnauthorizedAccessException>(() => Save(d, In("a.png")));

        Assert.Contains("a.png is read-only", error.Message);
        Assert.Equal(before, File.ReadAllBytes(In("a.png")));
        Assert.Single(Directory.GetFileSystemEntries(_folder));
        Assert.True(d.IsDirty);
    }

    [Fact]
    public void A_file_with_the_read_only_attribute_is_not_replaced_through_a_link()
    {
        Save(new Document(2, 2), In("a.png"));
        File.CreateSymbolicLink(In("link.png"), In("a.png"));
        File.SetAttributes(In("a.png"), FileAttributes.ReadOnly);

        Assert.Throws<UnauthorizedAccessException>(() => Save(new Document(3, 3), In("link.png")));

        Assert.Equal(2, ImageFile.Load(In("a.png")).Width);
        File.SetAttributes(In("a.png"), FileAttributes.Normal);
    }

    [Fact]
    public void A_file_name_of_the_longest_usual_length_can_be_saved_twice()
    {
        var path = In(new string('n', 251) + ".png");
        Save(new Document(2, 2), path);
        Save(new Document(3, 3), path);
        Assert.Equal(3, ImageFile.Load(path).Width);
        Assert.Single(Directory.GetFileSystemEntries(_folder));
    }

    [Theory]
    [InlineData(1, 0, 0)]
    [InlineData(3, 2, 1)]
    [InlineData(6, 1, 0)]
    public void Png_orientation_is_applied(int orientation, int x, int y)
    {
        var red = new Bgra(0, 0, 255, 255);
        var d = new Document(3, 2);
        d.Layers[0].Surface[0, 0] = red;
        Save(d, In("a.png"));
        var png = File.ReadAllBytes(In("a.png"));

        // An eXIf chunk right after the header: big-endian TIFF with the orientation tag.
        byte[] exif =
        [
            (byte)'M', (byte)'M', 0, 42, 0, 0, 0, 8,
            0, 1, 0x01, 0x12, 0, 3, 0, 0, 0, 1, 0, (byte)orientation, 0, 0, 0, 0, 0, 0,
        ];
        byte[] typed = [.. "eXIf"u8, .. exif];
        var chunk = new byte[typed.Length + 8];
        BinaryPrimitives.WriteInt32BigEndian(chunk, exif.Length);
        typed.CopyTo(chunk, 4);
        BinaryPrimitives.WriteUInt32BigEndian(chunk.AsSpan(chunk.Length - 4), Crc(typed));
        const int afterHeader = 8 + 25;
        File.WriteAllBytes(In("a.png"), [.. png[..afterHeader], .. chunk, .. png[afterHeader..]]);

        var loaded = ImageFile.Load(In("a.png"));

        Assert.Equal(orientation >= 5 ? (2, 3) : (3, 2), (loaded.Width, loaded.Height));
        Assert.Equal(red, loaded.Layers[0].Surface[x, y]);
    }

    private static uint Crc(byte[] data)
    {
        uint crc = uint.MaxValue;
        foreach (var value in data)
        {
            crc ^= value;
            for (int i = 0; i < 8; i++) crc = (crc & 1) != 0 ? 0xEDB88320 ^ (crc >> 1) : crc >> 1;
        }
        return ~crc;
    }
}
