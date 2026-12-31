using System.Buffers.Binary;
using System.Text;
using Vex.Modules.Appearance.Services;
using Xunit;

namespace Vex.Tests.Services;

[Collection("VexSequential")]
public sealed class SystemFontCatalogTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "vex-font-catalog-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void GetFamilies_DeduplicatesSkipsCorruptAndSorts()
    {
        Directory.CreateDirectory(_root);
        var zeta = Path.Combine(_root, "zeta.ttf");
        var zetaBold = Path.Combine(_root, "zeta-bold.ttf");
        var alpha = Path.Combine(_root, "alpha.ttf");
        var corrupt = Path.Combine(_root, "corrupt.ttf");
        var ignored = Path.Combine(_root, "notes.txt");
        File.WriteAllBytes(zeta, SingleFace("Zeta 测试"));
        File.WriteAllBytes(zetaBold, SingleFace("Zeta 测试"));
        File.WriteAllBytes(alpha, SingleFace("Alpha 阿尔法"));
        File.WriteAllBytes(corrupt, [0x13, 0x37, 0x00, 0x42]);
        File.WriteAllText(ignored, "not a font");
        var catalog = new SystemFontCatalog(() => [zeta, zetaBold, corrupt, alpha, ignored]);
        var families = catalog.GetFamilies();
        Assert.Equal(2, families.Count);
        Assert.Equal("Alpha 阿尔法", families[0].Name);
        Assert.Equal("Zeta 测试", families[1].Name);
        Assert.EndsWith("zeta.ttf", families[1].FilePath, StringComparison.Ordinal);
        Assert.Equal("Zeta 测试", families[1].EnglishName);
        Assert.Empty(new NullSystemFontCatalog().GetFamilies());
    }

    [Fact]
    public void GetFamilies_CachesUntilInvalidated()
    {
        Directory.CreateDirectory(_root);
        var first = Path.Combine(_root, "one.ttf");
        File.WriteAllBytes(first, SingleFace("One 壹"));
        var files = new List<string> { first };
        var catalog = new SystemFontCatalog(() => files);
        Assert.Single(catalog.GetFamilies());
        var second = Path.Combine(_root, "two.ttf");
        File.WriteAllBytes(second, SingleFace("Two 贰"));
        files.Add(second);
        Assert.Single(catalog.GetFamilies());
        catalog.Invalidate();
        Assert.Equal(2, catalog.GetFamilies().Count);
    }

    [Fact]
    public void SharedCatalog_RealSystemEnumerationIsStableAndSorted()
    {
        var families = SystemFontCatalogFactory.Shared.GetFamilies();
        Assert.Equal(families, SystemFontCatalogFactory.Shared.GetFamilies());
        Assert.Equal(families.Select(family => family.Name), families.Select(family => family.Name).OrderBy(name => name, StringComparer.CurrentCulture));
        Assert.All(families, family =>
        {
            Assert.NotEmpty(family.Name);
            Assert.NotEmpty(family.FilePath);
            Assert.True(File.Exists(family.FilePath), family.FilePath);
        });
    }

    private static byte[] SingleFace(string familyName)
    {
        var value = Encoding.BigEndianUnicode.GetBytes(familyName);
        var stringOffset = 18;
        var table = new byte[stringOffset + value.Length];
        BinaryPrimitives.WriteUInt16BigEndian(table.AsSpan(2, 2), 1);
        BinaryPrimitives.WriteUInt16BigEndian(table.AsSpan(4, 2), (ushort)stringOffset);
        BinaryPrimitives.WriteUInt16BigEndian(table.AsSpan(6, 2), 3);
        BinaryPrimitives.WriteUInt16BigEndian(table.AsSpan(8, 2), 1);
        BinaryPrimitives.WriteUInt16BigEndian(table.AsSpan(10, 2), 0x0409);
        BinaryPrimitives.WriteUInt16BigEndian(table.AsSpan(12, 2), 1);
        BinaryPrimitives.WriteUInt16BigEndian(table.AsSpan(14, 2), (ushort)value.Length);
        BinaryPrimitives.WriteUInt16BigEndian(table.AsSpan(16, 2), 0);
        value.CopyTo(table, stringOffset);
        var font = new byte[28 + table.Length];
        BinaryPrimitives.WriteUInt32BigEndian(font.AsSpan(0, 4), 0x00010000);
        BinaryPrimitives.WriteUInt16BigEndian(font.AsSpan(4, 2), 1);
        BinaryPrimitives.WriteUInt16BigEndian(font.AsSpan(6, 2), 16);
        "name"u8.CopyTo(font.AsSpan(12));
        BinaryPrimitives.WriteUInt32BigEndian(font.AsSpan(20, 4), 28);
        BinaryPrimitives.WriteUInt32BigEndian(font.AsSpan(24, 4), (uint)table.Length);
        table.CopyTo(font, 28);
        return font;
    }
}
