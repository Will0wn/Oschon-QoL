using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Buffers.Binary;
using System.Numerics;

namespace OschonQoL.Navigation;

/// <summary>
/// Triangles of one collision file (.pcb). Read here, not with the library's
/// reader: terrain files store 6 bytes per triangle and object files 12, and
/// the library only knows the second.
/// </summary>
public sealed class PcbMesh
{
    private const int FileHeaderSize = 16;
    private const int NodeHeaderSize = 48;
    private const int FloatVertexSize = 12;
    private const int PackedVertexSize = 6;
    // Files are padded to a multiple of 16 bytes.
    private const int MaxTrailingPadding = 16;
    private static readonly int[] TriangleSizes = [12, 6];

    public List<Vector3> Vertices { get; } = new();
    public List<int> Indices { get; } = new();
    public int TriangleSize { get; private set; }

    // Whether the triangle block starts on a 4-byte boundary after the packed vertices.
    private bool alignTriangles;

    /// <summary>Parses a file, or returns null when its layout is not understood.</summary>
    public static PcbMesh? Parse(byte[] raw)
    {
        if (raw.Length < FileHeaderSize + NodeHeaderSize)
            return null;
        var expectedTriangles = BinaryPrimitives.ReadUInt32LittleEndian(raw.AsSpan(12));
        foreach (var size in TriangleSizes)
        foreach (var alignTriangles in new[] { false, true })
        {
            var mesh = new PcbMesh { TriangleSize = size, alignTriangles = alignTriangles };
            var end = FileHeaderSize;
            if (mesh.ReadNode(raw, FileHeaderSize, size, ref end, 0)
                && mesh.Indices.Count / 3 == expectedTriangles
                && raw.Length - end is >= 0 and < MaxTrailingPadding)
                return mesh;
        }

        return null;
    }

    private bool ReadNode(byte[] raw, int offset, int triangleSize, ref int end, int depth)
    {
        if (depth > 64 || offset < 0 || offset + NodeHeaderSize > raw.Length)
            return false;
        var span = raw.AsSpan(offset);
        var firstChild = (int)BinaryPrimitives.ReadUInt32LittleEndian(span[8..]);
        var secondChild = (int)BinaryPrimitives.ReadUInt32LittleEndian(span[12..]);
        var min = new Vector3(BinaryPrimitives.ReadSingleLittleEndian(span[16..]), BinaryPrimitives.ReadSingleLittleEndian(span[20..]), BinaryPrimitives.ReadSingleLittleEndian(span[24..]));
        var max = new Vector3(BinaryPrimitives.ReadSingleLittleEndian(span[28..]), BinaryPrimitives.ReadSingleLittleEndian(span[32..]), BinaryPrimitives.ReadSingleLittleEndian(span[36..]));
        int packed = BinaryPrimitives.ReadUInt16LittleEndian(span[40..]);
        int triangles = BinaryPrimitives.ReadUInt16LittleEndian(span[42..]);
        int floats = BinaryPrimitives.ReadUInt16LittleEndian(span[44..]);

        if (packed + floats + triangles == 0)
        {
            end = Math.Max(end, offset + NodeHeaderSize);
            if (firstChild != 0 && !this.ReadNode(raw, offset + firstChild, triangleSize, ref end, depth + 1))
                return false;
            if (secondChild != 0 && !this.ReadNode(raw, offset + secondChild, triangleSize, ref end, depth + 1))
                return false;
            return true;
        }

        var cursor = offset + NodeHeaderSize;
        var triangleStart = cursor + (floats * FloatVertexSize) + (packed * PackedVertexSize);
        if (this.alignTriangles)
            triangleStart = (triangleStart + 3) & ~3;
        var nodeEnd = triangleStart + (triangles * triangleSize);
        if (nodeEnd > raw.Length)
            return false;

        var first = this.Vertices.Count;
        for (var i = 0; i < floats; i++, cursor += FloatVertexSize)
        {
            var v = raw.AsSpan(cursor);
            this.Vertices.Add(new Vector3(BinaryPrimitives.ReadSingleLittleEndian(v), BinaryPrimitives.ReadSingleLittleEndian(v[4..]), BinaryPrimitives.ReadSingleLittleEndian(v[8..])));
        }

        var extent = max - min;
        for (var i = 0; i < packed; i++, cursor += PackedVertexSize)
        {
            var v = raw.AsSpan(cursor);
            var unit = new Vector3(BinaryPrimitives.ReadUInt16LittleEndian(v), BinaryPrimitives.ReadUInt16LittleEndian(v[2..]), BinaryPrimitives.ReadUInt16LittleEndian(v[4..])) / ushort.MaxValue;
            this.Vertices.Add(min + (unit * extent));
        }

        var vertexCount = floats + packed;
        cursor = triangleStart;
        for (var i = 0; i < triangles; i++, cursor += triangleSize)
        {
            // The byte after the three corners is always zero; anything else means a wrong layout guess.
            if (raw[cursor + 3] != 0)
                return false;
            for (var corner = 0; corner < 3; corner++)
            {
                int index = raw[cursor + corner];
                if (index >= vertexCount)
                    return false;
                this.Indices.Add(first + index);
            }
        }

        end = Math.Max(end, nodeEnd);
        return true;
    }
}
