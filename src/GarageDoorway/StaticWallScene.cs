// Copyright (C) 2026 susy_baka
// Licensed under GNU GPL version 3 with the Unity Runtime Linking Exception. See LICENSE.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace GarageDoorway
{
    // The Unity 5 player cannot read vertices from its stock static batches. Read the
    // serialized Mesh records for the two walls once, while loading the doorway.
    internal sealed class StaticWallScene : IDisposable
    {
        private const int MeshClassId = 43;
        private const string MeshTypeHash = "74-87-68-4E-77-CB-D1-97-AA-F3-89-86-4D-A1-D8-C7";
        private const int ObjectRecordSize = 24;
        private const int SubmeshRecordSize = 44;
        private const float CornerTolerance = 0.001f; // One millimetre in world space.
        internal const int FingerprintSize = 32;

        private readonly BinaryReader reader;
        private readonly List<MeshRecord> meshes = new List<MeshRecord>();

        internal StaticWallScene(string scenePath)
        {
            reader = new BinaryReader(File.OpenRead(scenePath));
            try
            {
                ReadObjectTable();
            }
            catch
            {
                reader.Close();
                throw;
            }
        }

        private void ReadObjectTable()
        {
            uint metadataSize = ReadBigEndian();
            uint fileSize = ReadBigEndian();
            uint version = ReadBigEndian();
            uint dataOffset = ReadBigEndian();
            if (version != 14 || reader.ReadByte() != 0 || !BitConverter.IsLittleEndian ||
                fileSize != reader.BaseStream.Length || dataOffset < 20 || dataOffset > fileSize ||
                metadataSize > dataOffset - 20)
                throw new IOException("Unsupported serialized scene header for wall verification.");

            reader.BaseStream.Position = 20;
            int engineVersionLength = 0;
            while (reader.ReadByte() != 0)
                if (++engineVersionLength > 64)
                    throw new IOException("Invalid engine version in the serialized scene.");
            reader.ReadInt32(); // Target platform.
            if (reader.ReadBoolean())
                throw new IOException("Unexpected embedded type tree in the serialized scene.");

            int types = reader.ReadInt32();
            if (types <= 0 || types > (dataOffset - reader.BaseStream.Position) / 20)
                throw new IOException("Invalid serialized scene type table.");
            bool knownMeshLayout = false;
            for (int i = 0; i < types; i++)
            {
                int type = reader.ReadInt32();
                if (type < 0)
                    ReadBytes(16); // Script type ID.
                byte[] layout = ReadBytes(16);
                if (type == MeshClassId)
                    knownMeshLayout = BitConverter.ToString(layout) == MeshTypeHash;
            }
            if (!knownMeshLayout)
                throw new IOException("Unrecognized Unity Mesh record layout for wall verification.");

            int objects = reader.ReadInt32();
            long tableStart = Align4(reader.BaseStream.Position);
            if (objects <= 0 || objects > (dataOffset - tableStart) / ObjectRecordSize)
                throw new IOException("Invalid serialized scene object table.");

            reader.BaseStream.Position = tableStart;
            byte[] table = ReadBytes(objects * ObjectRecordSize);
            for (int row = 0; row < table.Length; row += ObjectRecordSize)
            {
                if (BitConverter.ToUInt16(table, row + 20) != MeshClassId)
                    continue;
                long offset = (long)dataOffset + BitConverter.ToUInt32(table, row + 8);
                long end = offset + BitConverter.ToUInt32(table, row + 12);
                if (end > fileSize)
                    throw new IOException("Invalid Mesh record in the serialized scene.");
                meshes.Add(new MeshRecord { Offset = offset, End = end });
            }
        }

        internal int Verify(Mesh liveMesh, Bounds liveBounds, byte[] expected, Vector3[] reference, string path)
        {
            // Reading MeshFilter.mesh can rename a static batch without changing its surface.
            // Only retry a missing lookup. Ambiguity and failed surface checks remain fatal.
            Submesh selected;
            bool renamed = !FindSubset(liveMesh, liveBounds, path, true, out selected);
            if (renamed && !FindSubset(liveMesh, liveBounds, path, false, out selected))
                throw new IOException("Could not identify the stock static wall subset on " + path +
                    " by batch counts and renderer bounds.");

            reader.BaseStream.Position = selected.SurfaceStart;
            VerifySurface(selected.MeshEnd, selected, liveMesh.vertexCount, expected, reference, path);
            if (renamed)
                Debug.Log("[Garage Doorway] Verified renamed wall batch on " + path +
                    " at subset " + selected.Index + ".");
            return selected.Index;
        }

        private bool FindSubset(Mesh liveMesh, Bounds liveBounds, string path, bool requireName,
            out Submesh selected)
        {
            string meshName = liveMesh.name;
            int nameLength = Encoding.UTF8.GetByteCount(meshName);
            int submeshCount = liveMesh.subMeshCount;
            int vertexCount = liveMesh.vertexCount;
            selected = new Submesh { Index = -1 };
            int matchingBatches = 0;
            int matchingBounds = 0;
            foreach (MeshRecord mesh in meshes)
            {
                reader.BaseStream.Position = mesh.Offset;
                int length = reader.ReadInt32();
                long countOffset = Align4(reader.BaseStream.Position + length);
                if (length < 0 || countOffset + 4 > mesh.End)
                    continue;
                if (requireName && (length != nameLength ||
                    Encoding.UTF8.GetString(ReadBytes(length)) != meshName))
                    continue;

                reader.BaseStream.Position = countOffset;
                int count = reader.ReadInt32();
                if (count != submeshCount || count <= 0 ||
                    count > (mesh.End - reader.BaseStream.Position) / SubmeshRecordSize)
                    continue;

                matchingBatches++;
                long surfaceStart = reader.BaseStream.Position + (long)count * SubmeshRecordSize;
                for (int i = 0; i < count; i++)
                {
                    Submesh subset = new Submesh
                    {
                        IndexOffset = reader.ReadInt32(),
                        IndexCount = reader.ReadInt32(),
                        Topology = reader.ReadInt32(),
                        FirstVertex = reader.ReadInt32(),
                        VertexCount = reader.ReadInt32()
                    };
                    Vector3 center = ReadVector();
                    Vector3 extents = ReadVector();
                    // This batch stores world-space vertices. The live renderer reports
                    // the bounds of its own subset, which must identify it uniquely.
                    if (!((center - liveBounds.center).sqrMagnitude <= 0.000001f &&
                        (extents - liveBounds.extents).sqrMagnitude <= 0.000001f))
                        continue;
                    matchingBounds++;
                    if (!requireName)
                    {
                        // Different batches can have the same number of submeshes.
                        long next = reader.BaseStream.Position;
                        reader.BaseStream.Position = surfaceStart;
                        long indexStart;
                        byte[] mask;
                        int vertices = ReadSurfaceHeader(mesh.End, subset, out indexStart, out mask);
                        reader.BaseStream.Position = next;
                        if (vertices != vertexCount)
                            continue;
                    }
                    if (selected.Index >= 0)
                        throw new IOException("Ambiguous static wall bounds on " + path);
                    selected = subset;
                    selected.Index = i;
                    selected.SurfaceStart = surfaceStart;
                    selected.MeshEnd = mesh.End;
                }
            }

            if (selected.Index < 0)
                Debug.Log("[Garage Doorway] No " + (requireName ? "named" : "name-independent") +
                    " wall match on " + path + ". Live mesh '" + meshName + "', vertices=" + vertexCount +
                    ", submeshes=" + submeshCount + ", center=" + liveBounds.center.ToString("F6") +
                    ", extents=" + liveBounds.extents.ToString("F6") + ", candidate batches=" +
                    matchingBatches + ", matching bounds=" + matchingBounds + ".");
            return selected.Index >= 0;
        }

        private int ReadSurfaceHeader(long meshEnd, Submesh subset, out long indexStart, out byte[] mask)
        {
            // Static walls have no blend shapes, bind poses or bone names.
            for (int i = 0; i < 6; i++)
                if (reader.ReadInt32() != 0)
                    throw new IOException("Unexpected skin or blend shapes in the stock wall mesh.");
            reader.ReadUInt32(); // Root bone hash.
            if (reader.ReadByte() != 0)
                throw new IOException("Unexpected compression in the stock wall mesh.");
            ReadBytes(3); // Readability and vertex/index retention flags.

            int indexSize = reader.ReadInt32();
            indexStart = reader.BaseStream.Position;
            if (subset.Topology != 0 || subset.IndexCount < 3 || subset.IndexCount % 3 != 0 ||
                subset.IndexOffset < 0 || subset.IndexOffset % 2 != 0 || indexSize < subset.IndexOffset ||
                subset.IndexCount > (indexSize - subset.IndexOffset) / 2 || indexStart + indexSize > meshEnd)
                throw new IOException("Unexpected triangle indices in the stock wall mesh.");

            reader.BaseStream.Position = Align4(indexStart + indexSize);
            if (reader.ReadInt32() != 0) // The legacy skin array.
                throw new IOException("Unexpected skin weights in the stock wall mesh.");

            mask = ReadBytes(4);
            return reader.ReadInt32();
        }

        private void VerifySurface(long meshEnd, Submesh subset, int liveVertexCount,
            byte[] expected, Vector3[] reference, string path)
        {
            long indexStart;
            byte[] mask;
            int vertexCount = ReadSurfaceHeader(meshEnd, subset, out indexStart, out mask);
            int channelCount = reader.ReadInt32();
            if (vertexCount != liveVertexCount || vertexCount <= 0 || vertexCount > 65535 ||
                channelCount <= 0 || channelCount > 16 || subset.FirstVertex < 0 ||
                subset.VertexCount <= 0 || subset.VertexCount > vertexCount - subset.FirstVertex)
                throw new IOException("Unexpected vertex counts in the stock wall mesh.");
            byte[] channels = ReadBytes(channelCount * 4);
            for (int i = 0; i < channels.Length; i += 4)
                if (channels[i] != 0 && channels[i + 3] != 0)
                    throw new IOException("Unexpected vertex streams in the stock wall mesh.");

            int vertexSize = reader.ReadInt32();
            long vertexStart = reader.BaseStream.Position;
            int stride = vertexSize / vertexCount;
            if (stride <= 0 || vertexSize % vertexCount != 0 || vertexStart + vertexSize > meshEnd)
                throw new IOException("Unexpected vertex data in the stock wall mesh.");
            // Unity 5 channel zero is position. Only read an interleaved float3.
            int positionOffset = channels[1];
            if ((mask[0] & 1) == 0 || channels[2] != 0 || channels[3] != 3 || positionOffset + 12 > stride)
                throw new IOException("Unsupported stock wall position channel on " + path);
            if (reference != null && subset.IndexCount != reference.Length)
                throw new IOException("Stock wall triangle count changed on " + path);

            reader.BaseStream.Position = vertexStart + (long)subset.FirstVertex * stride;
            byte[] vertices = ReadBytes(subset.VertexCount * stride);
            reader.BaseStream.Position = indexStart + subset.IndexOffset;
            string[] corners = new string[subset.VertexCount];
            string[] triangles = new string[subset.IndexCount / 3];
            for (int i = 0; i < triangles.Length; i++)
            {
                string a = ReadCorner(vertices, corners, subset.FirstVertex, stride);
                string b = ReadCorner(vertices, corners, subset.FirstVertex, stride);
                string c = ReadCorner(vertices, corners, subset.FirstVertex, stride);
                string face = a + b + c;
                string rotated = b + c + a;
                if (StringComparer.Ordinal.Compare(rotated, face) < 0)
                    face = rotated;
                rotated = c + a + b;
                triangles[i] = StringComparer.Ordinal.Compare(rotated, face) < 0 ? rotated : face;
            }
            Array.Sort(triangles, StringComparer.Ordinal);

            byte[] layout = new byte[mask.Length + channels.Length];
            mask.CopyTo(layout, 0);
            channels.CopyTo(layout, mask.Length);
            string surface = Convert.ToBase64String(layout) + string.Concat(triangles);
            using (SHA256 hash = SHA256.Create())
                if (hash.ComputeHash(Encoding.ASCII.GetBytes(surface)).SequenceEqual(expected))
                    return;

            if (reference == null)
                throw new IOException("Stock wall fingerprint changed on " + path + ". Update the mesh pack.");

            // Reuse the validated indices. A different batch may supply different shading
            // attributes even when all the triangles still fit the baked replacement.
            reader.BaseStream.Position = indexStart + subset.IndexOffset;
            Vector3[] actual = new Vector3[subset.IndexCount];
            for (int i = 0; i < actual.Length; i++)
            {
                int offset = (reader.ReadUInt16() - subset.FirstVertex) * stride + positionOffset;
                actual[i] = new Vector3(BitConverter.ToSingle(vertices, offset),
                    BitConverter.ToSingle(vertices, offset + 4), BitConverter.ToSingle(vertices, offset + 8));
            }
            if (!MatchesTriangles(reference, actual))
                throw new IOException("Stock wall geometry changed on " + path);
            Debug.Log("[Garage Doorway] Wall fingerprint changed on " + path +
                ". All triangle positions match within 1 mm. Using the baked wall.");
        }

        private static bool MatchesTriangles(Vector3[] reference, Vector3[] actual)
        {
            // Consume each face once, allowing reordered faces and cyclic rotations,
            // but never accepting a reversed winding or a missing duplicate.
            bool[] used = new bool[reference.Length / 3];
            for (int i = 0; i < actual.Length; i += 3)
            {
                bool found = false;
                for (int j = 0; j < reference.Length && !found; j += 3)
                {
                    if (used[j / 3])
                        continue;
                    for (int k = 0; k < 3; k++)
                    {
                        if (Near(actual[i], reference[j + k]) &&
                            Near(actual[i + 1], reference[j + (k + 1) % 3]) &&
                            Near(actual[i + 2], reference[j + (k + 2) % 3]))
                        {
                            used[j / 3] = found = true;
                            break;
                        }
                    }
                }
                if (!found)
                    return false;
            }
            return true;
        }

        private static bool Near(Vector3 a, Vector3 b)
        {
            return (a - b).sqrMagnitude <= CornerTolerance * CornerTolerance;
        }

        private string ReadCorner(byte[] vertices, string[] corners, int firstVertex, int stride)
        {
            int index = reader.ReadUInt16() - firstVertex;
            if (index < 0 || index >= corners.Length)
                throw new IOException("Stock wall triangle points outside its vertex range.");
            if (corners[index] == null)
                corners[index] = Convert.ToBase64String(vertices, index * stride, stride);
            return corners[index];
        }

        private byte[] ReadBytes(int count)
        {
            byte[] result = reader.ReadBytes(count);
            if (result.Length != count)
                throw new EndOfStreamException("Incomplete serialized scene during wall verification.");
            return result;
        }

        private uint ReadBigEndian()
        {
            byte[] bytes = ReadBytes(4);
            return (uint)bytes[0] << 24 | (uint)bytes[1] << 16 | (uint)bytes[2] << 8 | bytes[3];
        }

        private Vector3 ReadVector()
        {
            return new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
        }

        private static long Align4(long offset)
        {
            return (offset + 3) & ~3L;
        }

        public void Dispose()
        {
            reader.Close();
        }

        private struct MeshRecord
        {
            internal long Offset;
            internal long End;
        }

        private struct Submesh
        {
            internal int Index;
            internal long SurfaceStart;
            internal long MeshEnd;
            internal int IndexOffset;
            internal int IndexCount;
            internal int Topology;
            internal int FirstVertex;
            internal int VertexCount;
        }
    }
}
