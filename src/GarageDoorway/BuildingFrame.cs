// Copyright (C) 2026 susy_baka
// Licensed under GNU GPL version 3 with the Unity Runtime Linking Exception. See LICENSE.

using System.IO;
using UnityEngine;

namespace GarageDoorway
{
    internal sealed class FramePatch : Patch
    {
        private GameObject frame;
        private Mesh frameMesh;

        public Renderer Renderer { get; private set; }

        public static FramePatch Create(Transform building, DoorwayAssets assets, bool opensIntoPantry)
        {
            Transform physics = building.Find("Colliders/Collider1");
            if (!physics || physics.gameObject.layer == 27)
                throw new IOException("Missing solid collision layer for the garage door frame.");

            FramePatch patch = new FramePatch();
            try
            {
                Material wood = FindWoodMaterial(building);
                patch.frameMesh = new Mesh();
                DoorwayWoodFinish.ReadMesh(assets, patch.frameMesh, opensIntoPantry);
                patch.frame = new GameObject("Garage doorway frame");
                patch.frame.SetActive(false);
                patch.frame.transform.SetParent(building, true);

                int layer = physics.gameObject.layer;
                patch.AddJambCollider("Low-Z jamb", layer, -0.56982f, 1.50f, 6.050f, 6.100f);
                patch.AddJambCollider("High-Z jamb", layer, -0.56982f, 1.50f, 6.860f, 6.910f);
                patch.AddJambCollider("Head jamb", layer, 1.435f, 1.50f, 6.100f, 6.860f);

                patch.AddFrameSurface(layer, wood);
                return patch;
            }
            catch
            {
                patch.Restore();
                throw;
            }
        }

        private static Material FindWoodMaterial(Transform building)
        {
            const string trimPath = "LOD/house_strips_wood";
            Transform source = building.parent.Find(trimPath);
            if (!source)
                source = building.Find(trimPath);
            MeshRenderer renderer = source ? source.GetComponent<MeshRenderer>() : null;
            Material wood = renderer ? renderer.sharedMaterial : null;
            if (!wood || !wood.mainTexture)
                throw new IOException("Missing stock pantry trim material.");
            return wood;
        }

        private void AddFrameSurface(int layer, Material wood)
        {
            GameObject surface = new GameObject(frameMesh.name);
            surface.layer = layer;
            surface.transform.SetParent(frame.transform, false);
            surface.AddComponent<MeshFilter>().sharedMesh = frameMesh;
            MeshRenderer renderer = surface.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = wood;
            Renderer = renderer;
        }

        private void AddJambCollider(string name, int layer, float bottom, float top, float lowZ, float highZ)
        {
            Vector3 min = new Vector3(-14.205f, bottom, lowZ);
            Vector3 max = new Vector3(-14.034f, top, highZ);
            GameObject piece = new GameObject(name);
            piece.transform.SetParent(frame.transform, false);
            piece.layer = layer;
            piece.transform.localPosition = (min + max) * 0.5f;
            piece.AddComponent<BoxCollider>().size = max - min;
        }

        public override void Apply()
        {
            frame.SetActive(true);
        }

        public override void Restore()
        {
            if (frame)
            {
                frame.SetActive(false);
                UnityEngine.Object.Destroy(frame);
            }
            if (frameMesh)
                Object.Destroy(frameMesh);
        }
    }

    internal sealed class KitchenDebrisEdgePatch : Patch
    {
        private GameObject debrisEdge;
        private Mesh debrisMesh;

        public Renderer Renderer { get; private set; }

        internal static MeshRenderer FindSource(Transform building)
        {
            Transform debris = building.Find("HOUSEFIRE/Kitchen/1/kitchen1");
            MeshRenderer source = debris ? debris.GetComponent<MeshRenderer>() : null;
            Material charredWood = source ? source.sharedMaterial : null;
            if (!charredWood || !charredWood.mainTexture)
                throw new IOException("Missing stock charred wood material.");
            return source;
        }

        public static KitchenDebrisEdgePatch Create(MeshRenderer source)
        {
            KitchenDebrisEdgePatch patch = new KitchenDebrisEdgePatch();
            try
            {
                patch.CoverDebrisGap(source);
                return patch;
            }
            catch
            {
                patch.Restore();
                throw;
            }
        }

        private void CoverDebrisGap(MeshRenderer source)
        {
            // The intact wall hides the open edge of the stock kitchen debris.
            // Match that edge in kitchen1's local space and extend it below the floor seam.
            debrisMesh = new Mesh();
            debrisMesh.name = "Kitchen debris edge (garage doorway)";
            debrisMesh.vertices = new[]
            {
                new Vector3(3.686584f, 0.010475f, 0.019918f),
                new Vector3(3.704558f, 0.010475f, -0.006178f),
                new Vector3(3.704563f, 0.870474f, -0.006178f),
                new Vector3(3.686584f, 0.870475f, 0.264727f),
            };
            debrisMesh.uv = new[]
            {
                new Vector2(3.597784f, -0.651948f),
                new Vector2(3.614600f, -0.651948f),
                new Vector2(3.742600f, -1.111009f),
                new Vector2(3.598309f, -1.111009f),
            };
            debrisMesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            debrisMesh.RecalculateNormals();
            debrisMesh.RecalculateBounds();

            debrisEdge = new GameObject("Garage doorway debris edge");
            debrisEdge.SetActive(false);
            debrisEdge.layer = source.gameObject.layer;
            debrisEdge.transform.SetParent(source.transform, false);
            debrisEdge.AddComponent<MeshFilter>().sharedMesh = debrisMesh;
            MeshRenderer renderer = debrisEdge.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = source.sharedMaterial;
            renderer.shadowCastingMode = source.shadowCastingMode;
            renderer.receiveShadows = source.receiveShadows;
            renderer.useLightProbes = source.useLightProbes;
            Renderer = renderer;
        }

        public override void Apply()
        {
            debrisEdge.SetActive(true);
        }

        public override void Restore()
        {
            if (debrisEdge)
            {
                debrisEdge.SetActive(false);
                UnityEngine.Object.Destroy(debrisEdge);
            }
            if (debrisMesh)
                UnityEngine.Object.Destroy(debrisMesh);
        }
    }

    internal sealed class BuildingLodPatch : Patch
    {
        private const float WinterHouseLodHeight = 0.2242233753f;
        private const float SummerHouseLodHeight = 0.1009650677f;
        private GameObject controller;
        private LODGroup group;
        private LODGroup stockGroup;
        private Renderer[] geometry;
        private float transitionHeight;

        public static BuildingLodPatch Create(Transform building, bool summerCar, Renderer[] geometry, params Renderer[] detail)
        {
            BuildingLodPatch patch = new BuildingLodPatch();
            LODGroup original = building.GetComponent<LODGroup>();
            if (!original)
            {
                Debug.Log("[Garage Doorway] House LOD group is absent. The doorway will use the house's current visibility.");
                return patch;
            }
            if (original.lodCount != 1)
                throw new IOException("Unexpected house LOD level count: " + original.lodCount + ".");

            patch.geometry = geometry;
            patch.stockGroup = original;
            // Unity 5.0 exposes SetLODS but cannot read the stock threshold through the player API.
            patch.transitionHeight = summerCar ? SummerHouseLodHeight : WinterHouseLodHeight;
            patch.controller = new GameObject("Garage doorway LOD");
            patch.controller.SetActive(false);
            patch.controller.transform.SetParent(building, false);

            try
            {
                patch.group = patch.controller.AddComponent<LODGroup>();
                patch.SetRenderers(detail);
                return patch;
            }
            catch
            {
                patch.Restore();
                throw;
            }
        }

        public void SetRenderers(params Renderer[] detail)
        {
            if (!group)
                return;
            if (!stockGroup)
            {
                group.enabled = false;
                return;
            }

            Renderer[] renderers = geometry;
            if (detail.Length > 0)
            {
                renderers = new Renderer[geometry.Length + detail.Length];
                geometry.CopyTo(renderers, 0);
                detail.CopyTo(renderers, geometry.Length);
            }
            group.SetLODS(new[] { new LOD(transitionHeight, renderers) });
            // SetLODS can recalculate bounds when the door leaves the list.
            group.localReferencePoint = stockGroup.localReferencePoint;
            group.size = stockGroup.size;
            group.enabled = stockGroup.enabled;
        }

        public override void Apply()
        {
            if (controller)
                controller.SetActive(true);
        }

        public override void Restore()
        {
            if (!controller)
                return;
            controller.SetActive(false);
            UnityEngine.Object.Destroy(controller);
        }
    }
}
