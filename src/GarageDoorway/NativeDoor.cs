// Copyright (C) 2026 susy_baka
// Licensed under GNU GPL version 3 with the Unity Runtime Linking Exception. See LICENSE.

using System;
using System.IO;
using HutongGames.PlayMaker;
using MSCLoader;
using UnityEngine;

namespace GarageDoorway
{
    internal sealed class NativeDoorPatch : Patch
    {
        private GameObject clone;
        private Transform building;
        private Transform pivot;
        private PlayMakerFSM use;
        private FsmBool open;

        public Renderer Renderer { get; private set; }

        public bool IsIntact
        {
            get
            {
                return clone && clone.activeInHierarchy && building && clone.transform.parent == building &&
                    pivot && Renderer && ReFrameFsmCompatibility.IsAvailable(use);
            }
        }

        public bool IsOpen
        {
            get { return use && open != null && open.Value; }
        }

        public static NativeDoorPatch Create(Transform building, bool opensIntoPantry)
        {
            Transform donor = building.Find("KITCHEN/DoorPantry");
            Transform donorPivot = donor ? donor.Find("Pivot") : null;
            Transform leaf = donorPivot ? donorPivot.Find("house_door1") : null;
            Transform handle = donorPivot ? donorPivot.Find("Handle") : null;
            MeshFilter mesh = leaf ? leaf.GetComponent<MeshFilter>() : null;
            MeshRenderer renderer = leaf ? leaf.GetComponent<MeshRenderer>() : null;
            Rigidbody body = leaf ? leaf.GetComponent<Rigidbody>() : null;
            BoxCollider leafCollider = leaf ? leaf.GetComponent<BoxCollider>() : null;
            Collider handleCollider = handle ? handle.GetComponent<Collider>() : null;
            Animation animation = donorPivot ? donorPivot.GetComponent<Animation>() : null;
            PlayMakerFSM use = handle ? handle.GetPlayMaker("Use") : null;

            if (!mesh || !mesh.sharedMesh || !renderer || !renderer.sharedMaterial ||
                !body || !body.isKinematic || !leafCollider || !leafCollider.enabled || leafCollider.isTrigger ||
                !handleCollider || !handleCollider.enabled || !handleCollider.isTrigger ||
                !ReFrameFsmCompatibility.IsAvailable(use) ||
                !animation || !animation.GetClip("door_white_open") || !animation.GetClip("door_white_close") ||
                leaf.gameObject.layer == 27 || handle.gameObject.layer == 27 ||
                !leaf.gameObject.activeInHierarchy || !handle.gameObject.activeInHierarchy)
                throw new IOException("The stock Pantry door is missing or has changed.");

            NativeDoorPatch patch = new NativeDoorPatch();
            patch.building = building;
            try
            {
                // Both poses put the closed blade on the same plane within the jambs.
                // Swapping hinge sides lets the original clips swing the leaf in either direction.
                Vector3 position = opensIntoPantry
                    ? new Vector3(-14.0886f, 0.445f, 6.125f)
                    : new Vector3(-14.1504f, 0.445f, 6.835f);
                Quaternion rotation = opensIntoPantry ? donor.rotation :
                    Quaternion.AngleAxis(180f, Vector3.up) * donor.rotation;
                patch.clone = (GameObject)UnityEngine.Object.Instantiate(donor.gameObject, position, rotation);
                patch.clone.SetActive(false);
                patch.clone.name = "Garage doorway door";
                patch.clone.transform.SetParent(building, true);
                patch.pivot = patch.clone.transform.Find("Pivot");
                patch.pivot.GetComponent<Animation>().Stop();
                patch.pivot.localRotation = Quaternion.identity;

                // The Pantry donor uses the same leaf and hinge clips. Keep the leaf pose fitted to this frame.
                Transform cloneLeaf = patch.pivot.Find("house_door1");
                cloneLeaf.localPosition = new Vector3(-0.032f, -0.355f, -0.013f);
                cloneLeaf.localScale = new Vector3(0.89936f, 1f, 0.9721175f);
                patch.Renderer = cloneLeaf.GetComponent<MeshRenderer>();
                patch.Renderer.enabled = true;

                patch.use = patch.pivot.Find("Handle").GetPlayMaker("Use");
                patch.use.Fsm.GlobalTransitions = Array.FindAll(patch.use.Fsm.GlobalTransitions,
                    delegate(FsmTransition transition) { return transition.EventName != "GLOBALEVENT"; });
                patch.use.enabled = true;
                return patch;
            }
            catch
            {
                patch.Restore();
                throw;
            }
        }

        public bool StartedClosed()
        {
            if (!use || !pivot || !use.Fsm.Started)
                return false;

            FsmGameObject target = use.FsmVariables.FindFsmGameObject("Pivot");
            open = use.FsmVariables.FindFsmBool("DoorOpen");
            return target != null && target.Value == pivot.gameObject && open != null && !open.Value;
        }

        public override void Apply()
        {
            clone.SetActive(true);
        }

        public override void Restore()
        {
            if (!clone)
                return;
            clone.SetActive(false);
            UnityEngine.Object.Destroy(clone);
        }
    }
}
