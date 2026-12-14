// Copyright (C) 2026 susy_baka
// Licensed under GNU GPL version 3 with the Unity Runtime Linking Exception. See LICENSE.

using System.IO;
using UnityEngine;

namespace GarageDoorway
{
    internal sealed class WallRendererDisabledException : IOException
    {
        internal readonly MeshRenderer Renderer;

        internal WallRendererDisabledException(string path, MeshRenderer renderer)
            : base("Stock wall renderer is disabled on " + path + ".")
        {
            Renderer = renderer;
        }
    }

    internal sealed class MeshPatch : Patch
    {
        private MeshRenderer originalRenderer;
        private GameObject renderObject;
        private MeshCollider collider;
        private Mesh original;
        private Mesh replacement;
        private bool replacedRenderer;

        public Renderer Renderer { get; private set; }

        public static MeshPatch Read(BinaryReader reader, StaticWallScene scene, bool hasReferenceTriangles)
        {
            string path = reader.ReadString();
            string meshName = reader.ReadString();
            bool collision = reader.ReadBoolean();
            int originalVertices = reader.ReadInt32();
            int originalSubmeshes = reader.ReadInt32();
            int replacementSubmeshes = reader.ReadInt32();
            if (replacementSubmeshes < 1 || replacementSubmeshes > 8)
                throw new IOException("Invalid replacement submesh count.");

            GameObject target = GameObject.Find("/" + path);
            if (!target)
                throw new IOException("Missing " + path);

            if (!MatchesMatrix(target.transform, ReadMatrix(reader)))
                throw new IOException("Unexpected transform on " + path);

            MeshPatch patch = new MeshPatch();
            if (collision)
            {
                patch.collider = target.GetComponent<MeshCollider>();
                if (!patch.collider || !patch.collider.enabled || patch.collider.convex || patch.collider.isTrigger)
                    throw new IOException("Unexpected collider on " + path);
                patch.original = patch.collider.sharedMesh;
            }
            else
            {
                MeshFilter filter = target.GetComponent<MeshFilter>();
                patch.originalRenderer = target.GetComponent<MeshRenderer>();
                if (!filter || !patch.originalRenderer ||
                    !patch.originalRenderer.isPartOfStaticBatch ||
                    patch.originalRenderer.sharedMaterials.Length != replacementSubmeshes)
                    throw new IOException("Unexpected renderer or static batch on " + path);
                if (!patch.originalRenderer.enabled)
                    throw new WallRendererDisabledException(path, patch.originalRenderer);
                patch.original = filter.sharedMesh;
            }

            if (!patch.original)
                throw new IOException("Missing source mesh on " + path);
            bool sameMesh = patch.original.name == meshName &&
                patch.original.vertexCount == originalVertices && patch.original.subMeshCount == originalSubmeshes;
            if (!collision && scene != null)
            {
                int bakedSubset = reader.ReadInt32();
                byte[] fingerprint = reader.ReadBytes(StaticWallScene.FingerprintSize);
                if (bakedSubset < 0 || fingerprint.Length != StaticWallScene.FingerprintSize)
                    throw new IOException("Missing stock wall fingerprint on " + path);
                Vector3[] reference = null;
                if (hasReferenceTriangles)
                {
                    int triangleCount = reader.ReadInt32();
                    if (triangleCount < 1 || triangleCount > 4096)
                        throw new IOException("Invalid stock wall triangle count on " + path);
                    reference = ReadVector3s(reader, triangleCount * 3);
                }
                int subset = scene.Verify(patch.original, patch.originalRenderer.bounds, fingerprint, reference, path);
                if (!sameMesh || subset != bakedSubset)
                    Debug.Log("[Garage Doorway] Static batch changed on " + path +
                        ". The wall triangles match the baked opening.");
            }
            else if (!sameMesh)
                throw new IOException("Unexpected source mesh on " + path);

            patch.replacement = ReadMesh(reader, meshName, replacementSubmeshes);
            try
            {
                if (!collision)
                    patch.PrepareRenderer(target);
                return patch;
            }
            catch
            {
                patch.Restore();
                throw;
            }
        }

        private void PrepareRenderer(GameObject target)
        {
            // The baker converts baked world-space coordinates back into this object's local space.
            renderObject = new GameObject(target.name + " (garage doorway)");
            renderObject.SetActive(false);
            renderObject.layer = target.layer;
            renderObject.transform.SetParent(target.transform, false);
            renderObject.AddComponent<MeshFilter>().sharedMesh = replacement;

            MeshRenderer renderer = renderObject.AddComponent<MeshRenderer>();
            Renderer = renderer;
            renderer.sharedMaterials = originalRenderer.sharedMaterials;
            renderer.shadowCastingMode = originalRenderer.shadowCastingMode;
            renderer.receiveShadows = originalRenderer.receiveShadows;
            renderer.useLightProbes = originalRenderer.useLightProbes;
            renderer.reflectionProbeUsage = originalRenderer.reflectionProbeUsage;
            renderer.probeAnchor = originalRenderer.probeAnchor;
            renderer.lightmapIndex = originalRenderer.lightmapIndex;
            renderer.lightmapScaleOffset = originalRenderer.lightmapScaleOffset;
        }

        internal static Mesh ReadMesh(BinaryReader reader, string meshName, int submeshes)
        {
            int vertexCount = reader.ReadInt32();
            int channels = reader.ReadInt32();
            if (vertexCount < 3 || vertexCount > 65535 || (channels & ~127) != 0)
                throw new IOException("Invalid mesh vertex count or channels.");

            Mesh mesh = new Mesh();
            try
            {
                mesh.name = meshName + " (garage doorway)";
                mesh.vertices = ReadVector3s(reader, vertexCount);
                if ((channels & 1) != 0)
                    mesh.normals = ReadVector3s(reader, vertexCount);
                if ((channels & 2) != 0)
                    mesh.tangents = ReadVector4s(reader, vertexCount);
                if ((channels & 4) != 0)
                    mesh.colors32 = ReadColors(reader, vertexCount);
                if ((channels & 8) != 0)
                    mesh.uv = ReadVector2s(reader, vertexCount);
                if ((channels & 16) != 0)
                    mesh.uv2 = ReadVector2s(reader, vertexCount);
                if ((channels & 32) != 0)
                    mesh.uv3 = ReadVector2s(reader, vertexCount);
                if ((channels & 64) != 0)
                    mesh.uv4 = ReadVector2s(reader, vertexCount);

                mesh.subMeshCount = submeshes;
                for (int submesh = 0; submesh < submeshes; submesh++)
                {
                    int count = reader.ReadInt32();
                    if (count < 0 || count % 3 != 0 || count > 1000000)
                        throw new IOException("Invalid mesh index count.");

                    int[] indices = new int[count];
                    for (int i = 0; i < count; i++)
                    {
                        indices[i] = reader.ReadUInt16();
                        if (indices[i] >= vertexCount)
                            throw new IOException("Invalid mesh index.");
                    }
                    mesh.SetTriangles(indices, submesh);
                }

                mesh.RecalculateBounds();
                return mesh;
            }
            catch
            {
                UnityEngine.Object.Destroy(mesh);
                throw;
            }
        }

        private static Vector2[] ReadVector2s(BinaryReader reader, int count)
        {
            Vector2[] vectors = new Vector2[count];
            for (int i = 0; i < count; i++)
                vectors[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
            return vectors;
        }

        private static Vector3[] ReadVector3s(BinaryReader reader, int count)
        {
            Vector3[] vectors = new Vector3[count];
            for (int i = 0; i < count; i++)
                vectors[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            return vectors;
        }

        private static Vector4[] ReadVector4s(BinaryReader reader, int count)
        {
            Vector4[] vectors = new Vector4[count];
            for (int i = 0; i < count; i++)
                vectors[i] = new Vector4(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            return vectors;
        }

        private static Color32[] ReadColors(BinaryReader reader, int count)
        {
            Color32[] colors = new Color32[count];
            for (int i = 0; i < count; i++)
                colors[i] = new Color32(reader.ReadByte(), reader.ReadByte(), reader.ReadByte(), reader.ReadByte());
            return colors;
        }

        public override void Apply()
        {
            if (renderObject)
            {
                originalRenderer.enabled = false;
                replacedRenderer = true;
                renderObject.SetActive(true);
            }
            else
                collider.sharedMesh = replacement;
        }

        public override void Restore()
        {
            if (renderObject)
            {
                renderObject.SetActive(false);
                UnityEngine.Object.Destroy(renderObject);
            }
            // A hidden or destroyed house part belongs to the game's current scene state.
            if (replacedRenderer && originalRenderer && originalRenderer.gameObject.activeInHierarchy)
                originalRenderer.enabled = true;
            if (collider && collider.sharedMesh == replacement)
                collider.sharedMesh = original;
            if (replacement)
                UnityEngine.Object.Destroy(replacement);
        }
    }

    internal sealed class BoxPatch : Patch
    {
        private BoxCollider original;
        private GameObject replacement;
        private bool replacedCollider;

        public static BoxPatch Read(BinaryReader reader)
        {
            GameObject group = GameObject.Find("/YARD/Building/Colliders");
            if (!group)
                throw new IOException("Missing house collider group.");

            float[] matrix = ReadMatrix(reader);
            BoxCollider original = null;
            foreach (Transform child in group.transform)
            {
                if (child.name != "coll" || !MatchesMatrix(child, matrix))
                    continue;

                BoxCollider candidate = child.GetComponent<BoxCollider>();
                if (!candidate || !candidate.enabled || candidate.isTrigger ||
                    candidate.center != Vector3.zero || candidate.size != Vector3.one || original)
                    throw new IOException("Unexpected house box collider.");

                original = candidate;
            }
            if (!original)
                throw new IOException("Missing house box collider behind the wall.");

            BoxPatch patch = new BoxPatch();
            patch.original = original;
            try
            {
                patch.replacement = new GameObject("Garage doorway collision");
                patch.replacement.SetActive(false);
                patch.replacement.layer = original.gameObject.layer;
                patch.replacement.transform.SetParent(original.transform, false);
                for (int i = 0; i < 4; i++)
                {
                    BoxCollider piece = patch.replacement.AddComponent<BoxCollider>();
                    piece.center = ReadVector3(reader);
                    piece.size = ReadVector3(reader);
                    piece.sharedMaterial = original.sharedMaterial;
                    piece.contactOffset = original.contactOffset;
                }
                return patch;
            }
            catch
            {
                patch.Restore();
                throw;
            }
        }

        public override void Apply()
        {
            original.enabled = false;
            replacedCollider = true;
            replacement.SetActive(true);
        }

        public override void Restore()
        {
            if (replacement)
            {
                replacement.SetActive(false);
                UnityEngine.Object.Destroy(replacement);
            }
            if (replacedCollider && original && original.gameObject.activeInHierarchy)
                original.enabled = true;
        }
    }

    internal sealed class ThresholdPatch : Patch
    {
        private GameObject threshold;

        public static ThresholdPatch Read(BinaryReader reader)
        {
            Vector3 center = ReadVector3(reader);
            Vector3 size = ReadVector3(reader);
            GameObject physics = GameObject.Find("/YARD/Building/Colliders/Collider1");
            if (!physics || physics.layer == 27)
                throw new IOException("Missing solid collision layer for the garage door threshold.");

            ThresholdPatch patch = new ThresholdPatch();
            try
            {
                // The visible sill is part of the continuous frame. Keep the
                // proven floor support slightly deeper than the visible wood.
                patch.threshold = new GameObject("Garage doorway threshold");
                patch.threshold.SetActive(false);
                patch.threshold.layer = physics.layer;
                patch.threshold.transform.position = center;
                patch.threshold.transform.SetParent(physics.transform, true);
                patch.threshold.AddComponent<BoxCollider>().size = size;
                return patch;
            }
            catch
            {
                patch.Restore();
                throw;
            }
        }

        public override void Apply()
        {
            threshold.SetActive(true);
        }

        public override void Restore()
        {
            if (!threshold)
                return;
            threshold.SetActive(false);
            UnityEngine.Object.Destroy(threshold);
        }
    }
}
