using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Vex.Core.Fonts;

public sealed record SfntFaceFamily(string Name, string EnglishName);

public static class SfntFamilyNameReader
{
    private const int FamilyNameId = 1;
    private const int TypographicFamilyNameId = 16;
    private const int ChineseLanguageId = 0x0804;
    private const int EnglishLanguageId = 0x0409;
    private const int MaxTables = 512;
    private const int MaxFaces = 64;
    private const int MaxNameTableLength = 1 << 20;

    public static IReadOnlyList<SfntFaceFamily> Read(Stream stream)
    {
        var header = ReadBytes(stream, 0, 12);
        if (header is null || header.Length < 12) return [];
        if (Encoding.ASCII.GetString(header, 0, 4) == "ttcf")
        {
            var faces = new List<SfntFaceFamily>();
            var count = BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(8, 4));
            if (count is < 0 or > MaxFaces) return [];
            for (var i = 0; i < count; i++)
            {
                var slot = ReadBytes(stream, 12 + i * 4, 4);
                if (slot is null || slot.Length < 4) break;
                var offset = BinaryPrimitives.ReadInt32BigEndian(slot);
                if (offset <= 0) continue;
                var face = ReadFace(stream, offset);
                if (face is not null) faces.Add(face);
            }
            return faces;
        }
        var single = ReadFace(stream, 0);
        return single is null ? [] : [single];
    }

    private static SfntFaceFamily? ReadFace(Stream stream, long faceOffset)
    {
        var header = ReadBytes(stream, faceOffset, 12);
        if (header is null || header.Length < 12) return null;
        var numTables = BinaryPrimitives.ReadUInt16BigEndian(header.AsSpan(4, 2));
        if (numTables is 0 or > MaxTables) return null;
        var directoryLength = 12 + numTables * 16;
        var directory = ReadBytes(stream, faceOffset, directoryLength);
        if (directory is null || directory.Length < directoryLength) return null;
        for (var i = 0; i < numTables; i++)
        {
            var record = 12 + i * 16;
            if (Encoding.ASCII.GetString(directory, record, 4) != "name") continue;
            var tableOffset = (int)BinaryPrimitives.ReadUInt32BigEndian(directory.AsSpan(record + 8, 4));
            var tableLength = (int)BinaryPrimitives.ReadUInt32BigEndian(directory.AsSpan(record + 12, 4));
            if (tableOffset < 0 || tableLength <= 0 || tableLength > MaxNameTableLength) return null;
            var table = ReadBytes(stream, faceOffset + tableOffset, tableLength);
            return table is null ? null : ParseNameTable(table);
        }
        return null;
    }

    private static SfntFaceFamily? ParseNameTable(byte[] table)
    {
        if (table.Length < 6 || BinaryPrimitives.ReadUInt16BigEndian(table) != 0) return null;
        var count = BinaryPrimitives.ReadUInt16BigEndian(table.AsSpan(2, 2));
        var stringOffset = BinaryPrimitives.ReadUInt16BigEndian(table.AsSpan(4, 2));
        if (count == 0 || 6 + count * 12 > table.Length) return null;
        string? familyZh = null, familyEn = null, familyAny = null;
        string? typographicZh = null, typographicEn = null, typographicAny = null;
        for (var i = 0; i < count; i++)
        {
            var record = 6 + i * 12;
            var platformId = BinaryPrimitives.ReadUInt16BigEndian(table.AsSpan(record, 2));
            var encodingId = BinaryPrimitives.ReadUInt16BigEndian(table.AsSpan(record + 2, 2));
            var languageId = BinaryPrimitives.ReadUInt16BigEndian(table.AsSpan(record + 4, 2));
            var nameId = BinaryPrimitives.ReadUInt16BigEndian(table.AsSpan(record + 6, 2));
            var length = BinaryPrimitives.ReadUInt16BigEndian(table.AsSpan(record + 8, 2));
            var offset = BinaryPrimitives.ReadUInt16BigEndian(table.AsSpan(record + 10, 2));
            if (nameId is not (FamilyNameId or TypographicFamilyNameId)) continue;
            if (offset > table.Length || length > table.Length - offset) continue;
            var value = Decode(table, stringOffset + offset, length, platformId, encodingId);
            if (string.IsNullOrEmpty(value)) continue;
            if (nameId == TypographicFamilyNameId)
            {
                typographicAny ??= value;
                if (languageId == EnglishLanguageId) typographicEn ??= value;
                if (languageId == ChineseLanguageId) typographicZh ??= value;
            }
            else
            {
                familyAny ??= value;
                if (languageId == EnglishLanguageId) familyEn ??= value;
                if (languageId == ChineseLanguageId) familyZh ??= value;
            }
        }
        string display;
        string english;
        if (typographicAny is not null)
        {
            display = typographicZh ?? familyZh ?? typographicEn ?? familyEn ?? typographicAny ?? familyAny ?? string.Empty;
            english = typographicEn ?? familyEn ?? display;
        }
        else
        {
            display = familyZh ?? familyEn ?? familyAny ?? string.Empty;
            english = familyEn ?? display;
        }
        return display.Length == 0 ? null : new SfntFaceFamily(display, english);
    }

    private static string? Decode(byte[] table, int start, int length, int platformId, int encodingId)
    {
        if (platformId is 0 or 3) return Encoding.BigEndianUnicode.GetString(table, start, length).TrimEnd('\0');
        if (platformId == 1 && encodingId == 0) return Encoding.Latin1.GetString(table, start, length).TrimEnd('\0');
        return null;
    }

    private static byte[]? ReadBytes(Stream stream, long position, int count)
    {
        if (count <= 0) return null;
        var buffer = new byte[count];
        stream.Seek(position, SeekOrigin.Begin);
        var read = 0;
        while (read < count)
        {
            var chunk = stream.Read(buffer, read, count - read);
            if (chunk <= 0) return null;
            read += chunk;
        }
        return buffer;
    }
}
