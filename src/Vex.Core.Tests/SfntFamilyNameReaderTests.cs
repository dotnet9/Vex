using System.Buffers.Binary;
using System.IO;
using System.Text;
using Vex.Core.Fonts;
using Xunit;

namespace Vex.Core.Tests;

[Collection("VexSequential")]
public sealed class SfntFamilyNameReaderTests
{
    [Fact]
    public void Read_SingleFacePrefersChineseDisplayAndTypographicEnglish()
    {
        var font = Sfnt(NameTable(
        [
            (3, 1, 0x0409, 1, "Arial Two"),
            (3, 1, 0x0804, 1, "宋体二"),
            (3, 1, 0x0409, 16, "Arial Prime")
        ]));
        using var stream = new MemoryStream(font);
        var faces = SfntFamilyNameReader.Read(stream);
        var face = Assert.Single(faces);
        Assert.Equal("宋体二", face.Name);
        Assert.Equal("Arial Prime", face.EnglishName);
    }

    [Fact]
    public void Read_FallsBackToFamilyNamesWithoutTypographicRecord()
    {
        var font = Sfnt(NameTable([(3, 1, 0x0409, 1, "Consolas Test")]));
        using var stream = new MemoryStream(font);
        var face = Assert.Single(SfntFamilyNameReader.Read(stream));
        Assert.Equal("Consolas Test", face.Name);
        Assert.Equal("Consolas Test", face.EnglishName);
    }

    [Fact]
    public void Read_TtcReturnsEachFace()
    {
        var first = Sfnt(NameTable([(3, 1, 0x0409, 1, "Face One")]));
        var second = Sfnt(NameTable([(3, 1, 0x0409, 1, "Face Two")]));
        var ttc = Ttc(first, second);
        using var stream = new MemoryStream(ttc);
        var faces = SfntFamilyNameReader.Read(stream);
        Assert.Equal(2, faces.Count);
        Assert.Equal("Face One", faces[0].Name);
        Assert.Equal("Face Two", faces[1].Name);
    }

    [Fact]
    public void Read_GarbageBytesReturnEmpty()
    {
        using var empty = new MemoryStream([]);
        Assert.Empty(SfntFamilyNameReader.Read(empty));
        using var garbage = new MemoryStream([0x13, 0x37, 0x00, 0x42, 0x01, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07, 0x08]);
        Assert.Empty(SfntFamilyNameReader.Read(garbage));
    }

    [Fact]
    public void Read_NameRecordOutOfRangeIsSkipped()
    {
        var table = NameTable([(3, 1, 0x0409, 1, "Real Face")]);
        var bloated = new byte[table.Length + 4];
        table.CopyTo(bloated, 0);
        BinaryPrimitives.WriteUInt16BigEndian(bloated.AsSpan(6 + 8, 2), ushort.MaxValue);
        var font = Sfnt(bloated);
        using var stream = new MemoryStream(font);
        Assert.Empty(SfntFamilyNameReader.Read(stream));
    }

    private static byte[] NameTable((int Platform, int Encoding, int Language, int NameId, string Value)[] entries)
    {
        var blobs = entries.Select(entry => entry.Encoding == 1
            ? Encoding.BigEndianUnicode.GetBytes(entry.Value)
            : Encoding.Latin1.GetBytes(entry.Value)).ToList();
        var stringOffset = 6 + entries.Length * 12;
        var table = new byte[stringOffset + blobs.Sum(blob => blob.Length)];
        BinaryPrimitives.WriteUInt16BigEndian(table.AsSpan(0, 2), 0);
        BinaryPrimitives.WriteUInt16BigEndian(table.AsSpan(2, 2), (ushort)entries.Length);
        BinaryPrimitives.WriteUInt16BigEndian(table.AsSpan(4, 2), (ushort)stringOffset);
        var cursor = stringOffset;
        for (var i = 0; i < entries.Length; i++)
        {
            var record = 6 + i * 12;
            BinaryPrimitives.WriteUInt16BigEndian(table.AsSpan(record, 2), (ushort)entries[i].Platform);
            BinaryPrimitives.WriteUInt16BigEndian(table.AsSpan(record + 2, 2), (ushort)entries[i].Encoding);
            BinaryPrimitives.WriteUInt16BigEndian(table.AsSpan(record + 4, 2), (ushort)entries[i].Language);
            BinaryPrimitives.WriteUInt16BigEndian(table.AsSpan(record + 6, 2), (ushort)entries[i].NameId);
            BinaryPrimitives.WriteUInt16BigEndian(table.AsSpan(record + 8, 2), (ushort)blobs[i].Length);
            BinaryPrimitives.WriteUInt16BigEndian(table.AsSpan(record + 10, 2), (ushort)(cursor - stringOffset));
            blobs[i].CopyTo(table, cursor);
            cursor += blobs[i].Length;
        }
        return table;
    }

    private static byte[] Sfnt(byte[] nameTable)
    {
        var font = new byte[28 + nameTable.Length];
        BinaryPrimitives.WriteUInt32BigEndian(font.AsSpan(0, 4), 0x00010000);
        BinaryPrimitives.WriteUInt16BigEndian(font.AsSpan(4, 2), 1);
        BinaryPrimitives.WriteUInt16BigEndian(font.AsSpan(6, 2), 16);
        "name"u8.CopyTo(font.AsSpan(12));
        BinaryPrimitives.WriteUInt32BigEndian(font.AsSpan(20, 4), 28);
        BinaryPrimitives.WriteUInt32BigEndian(font.AsSpan(24, 4), (uint)nameTable.Length);
        nameTable.CopyTo(font, 28);
        return font;
    }

    private static byte[] Ttc(params byte[][] fonts)
    {
        var headerLength = 12 + fonts.Length * 4;
        var total = headerLength + fonts.Sum(font => font.Length);
        var ttc = new byte[total];
        "ttcf"u8.CopyTo(ttc);
        BinaryPrimitives.WriteUInt16BigEndian(ttc.AsSpan(4, 2), 1);
        BinaryPrimitives.WriteUInt16BigEndian(ttc.AsSpan(6, 2), 0);
        BinaryPrimitives.WriteUInt32BigEndian(ttc.AsSpan(8, 4), (uint)fonts.Length);
        var cursor = headerLength;
        for (var i = 0; i < fonts.Length; i++)
        {
            BinaryPrimitives.WriteUInt32BigEndian(ttc.AsSpan(12 + i * 4, 4), (uint)cursor);
            fonts[i].CopyTo(ttc, cursor);
            cursor += fonts[i].Length;
        }
        return ttc;
    }
}
