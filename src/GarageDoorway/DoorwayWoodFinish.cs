// Copyright (C) 2026 susy_baka
// Licensed under GNU GPL version 3 with the Unity Runtime Linking Exception. See LICENSE.

using System.IO;
using UnityEngine;

namespace GarageDoorway
{
    internal static class DoorwayWoodFinish
    {
        private const int TrimFormat = 0x324D5254; // TRM2
        private const int BytesPerVertex = (3 + 3 + 4 + 2) * sizeof(float);

        internal static void ReadMesh(DoorwayAssets assets, Mesh mesh, bool opensIntoPantry)
        {
            using (BinaryReader reader = assets.Open(DoorwayAsset.Frame))
            {
                if (reader.ReadInt32() != TrimFormat)
                    throw new IOException("Unknown pantry trim data format.");

                // The pack stores the garage swing first and the Pantry swing second.
                for (int swing = 0; swing < 2; swing++)
                {
                    int count = reader.ReadInt32();
                    if (count < 3 || count > 512 || count % 3 != 0)
                        throw new IOException("Unexpected vertex count on the pantry surround.");

                    if ((swing == 1) == opensIntoPantry)
                        ReadSurface(reader, mesh, count);
                    else
                        reader.BaseStream.Position += count * BytesPerVertex;
                }

                if (reader.BaseStream.Position != reader.BaseStream.Length)
                    throw new IOException("Extra or incomplete data in the pantry trim meshes.");
            }
        }

        private static void ReadSurface(BinaryReader reader, Mesh mesh, int count)
        {
            Vector3[] vertices = new Vector3[count];
            Vector3[] normals = new Vector3[count];
            Vector4[] tangents = new Vector4[count];
            Vector2[] uv = new Vector2[count];
            int[] triangles = new int[count];
            for (int i = 0; i < count; i++)
                vertices[i] = ReadVector3(reader);
            for (int i = 0; i < count; i++)
                normals[i] = ReadVector3(reader);
            for (int i = 0; i < count; i++)
                tangents[i] = new Vector4(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            for (int i = 0; i < count; i++)
            {
                uv[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
                triangles[i] = i;
            }

            mesh.name = "Stock pantry surround and sill";
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.tangents = tangents;
            mesh.uv = uv;
            mesh.triangles = triangles;
        }

        private static Vector3 ReadVector3(BinaryReader reader)
        {
            return new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
        }
    }
}
