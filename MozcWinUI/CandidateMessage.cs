using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Windows.Graphics;

namespace MozcWinUI;

internal sealed record CandidateMessage(RectInt32 Bounds, uint Receiver, IReadOnlyList<CandidateRow> Rows, int Total, int Focused, string UsageTitle, string UsageDescription)
{
    internal static CandidateMessage Parse(byte[] bytes)
    {
        using MemoryStream stream = new(bytes, false);
        using BinaryReader reader = new(stream, new UTF8Encoding(false, true));
        int x = reader.ReadInt32();
        int y = reader.ReadInt32();
        int width = reader.ReadInt32();
        int height = reader.ReadInt32();
        uint receiver = reader.ReadUInt32();
        int count = reader.ReadInt32();
        if (width is < 1 or > 8192 || height is < 1 or > 8192 || count is < 1 or > 100)
            throw new InvalidDataException("Invalid candidate dimensions or count.");
        List<CandidateRow> rows = new(count);
        for (int i = 0; i < count; i++)
        {
            int id = reader.ReadInt32();
            bool selected = reader.ReadInt32() != 0;
            string value = ReadText(reader);
            string shortcut = ReadText(reader);
            string description = ReadText(reader);
            rows.Add(new CandidateRow(id, value, shortcut, description, selected));
        }
        int total = 0;
        int focused = -1;
        if (stream.Length - stream.Position >= 8)
        {
            total = reader.ReadInt32();
            focused = reader.ReadInt32();
            if (total < 0 || focused < -1 || (focused >= total && focused != -1))
                throw new InvalidDataException("Invalid candidate position.");
        }
        string usageTitle = "";
        string usageDescription = "";
        if (stream.Position < stream.Length)
        {
            usageTitle = ReadText(reader);
            usageDescription = ReadText(reader);
        }
        if (stream.Position != stream.Length) throw new InvalidDataException("Unexpected candidate data.");
        return new CandidateMessage(new RectInt32(x, y, width, height), receiver, rows, total, focused, usageTitle, usageDescription);
    }

    static string ReadText(BinaryReader reader)
    {
        int length = reader.ReadInt32();
        if (length < 0 || length > 65536 || length > reader.BaseStream.Length - reader.BaseStream.Position)
            throw new InvalidDataException("Invalid candidate text length.");
        return new UTF8Encoding(false, true).GetString(reader.ReadBytes(length));
    }
}
