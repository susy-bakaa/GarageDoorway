// Copyright (C) 2026 susy_baka
// Licensed under GNU GPL version 3 with the Unity Runtime Linking Exception. See LICENSE.

using System.IO;
using HutongGames.PlayMaker;
using MSCLoader;
using UnityEngine;

namespace GarageDoorway
{
    internal sealed class HouseLightPatch : Patch
    {
        private const int LampMeshFormat = 0x31504D4C; // LMP1
        private const string AppliancesPath = "Dynamics/HouseElectricity/ElectricAppliances";
        private static readonly Vector3 PantryFixturePosition = new Vector3(-13.49f, 2.048f, 6.05f);
        private static readonly Vector3 WcLampOffset = new Vector3(-0.007410f, -0.420826f, 0.001486f);
        private static readonly Vector3 EntrywayFixturePosition = new Vector3(-12.11828f, 1.86417f, 10.01662f);
        private static readonly Vector3 EntrywayLampOffset = new Vector3(0f, -0.237f, -0.0093f);
        private readonly GameObject root;
        private Mesh fixtureMesh;
        private FsmBool switchOn;

        internal bool IsOn { get { return switchOn.Value; } }

        private HouseLightPatch(Transform room, string name)
        {
            root = new GameObject(name);
            root.SetActive(false);
            root.transform.SetParent(room, true);
        }

        internal static HouseLightPatch CreatePantry(Transform building, DoorwayAssets assets, bool initiallyOn)
        {
            Transform pantry = building.Find("KITCHEN/Pantry");
            Transform sourceSwitch = building.Find("Dynamics/LightSwitches/switch_kitchen");
            Transform appliances = building.Find(AppliancesPath);
            Transform wcFixture = building.Find("LIVINGROOM/LOD_livingroom/toilet_lamp 3");
            // A living-room fire removes the WC donors. The kitchen lamp shares the fixture's material.
            Transform materialSource = wcFixture ? wcFixture : building.Find("KITCHEN/LOD_kitchen/kitchen_lamp");
            Light sourceLight = FindWcLight(appliances);
            MeshRenderer sourceFixture = materialSource ? materialSource.GetComponent<MeshRenderer>() : null;

            if (!pantry || !sourceFixture || !sourceFixture.sharedMaterial)
                throw new IOException("The Pantry or stock WC fixture is unavailable.");

            HouseLightPatch patch = new HouseLightPatch(pantry, "Garage doorway pantry light");
            try
            {
                patch.ReadFixtureMesh(assets);
                patch.CreatePantryFixture(sourceFixture);
                Vector3 offset = sourceLight && wcFixture ? sourceLight.transform.position - wcFixture.position : WcLampOffset;
                GameObject lamp = patch.CreateLamp(building, appliances, "Kitchen", sourceLight,
                    "Pantry lamp", PantryFixturePosition + offset);
                // The plate sits 11.8 mm roomward of the Pantry wall, matching the kitchen switch.
                patch.CreateSwitch(sourceSwitch, lamp, "Pantry light switch",
                    new Vector3(-12.962f, 0.833f, 5.94f), 90f, initiallyOn);
                return patch;
            }
            catch
            {
                patch.Restore();
                throw;
            }
        }

        internal static HouseLightPatch CreateEntryway(Transform building, bool initiallyOn)
        {
            Transform livingRoom = building.Find("LIVINGROOM");
            Transform fixture = FindEntrywayFixture(livingRoom);
            if (!fixture)
                throw new IOException("The stock entryway fixture is unavailable.");

            Transform appliances = building.Find(AppliancesPath);
            Transform sourceSwitch = building.Find("Dynamics/LightSwitches/switch_hallway");
            HouseLightPatch patch = new HouseLightPatch(livingRoom, "Garage doorway entryway light");
            try
            {
                GameObject lamp = patch.CreateLamp(building, appliances, "Livingroom", FindWcLight(appliances),
                    "Entryway lamp", fixture.position + EntrywayLampOffset);
                // Mount on the inside face of the front wall, clear of the door swing and fuse box.
                patch.CreateSwitch(sourceSwitch, lamp, "Entryway light switch",
                    new Vector3(-12.562f, 0.846f, 9.37f), 0f, initiallyOn);
                return patch;
            }
            catch
            {
                patch.Restore();
                throw;
            }
        }

        private static Transform FindEntrywayFixture(Transform livingRoom)
        {
            Transform fixtures = livingRoom ? livingRoom.Find("LOD_livingroom") : null;
            if (!fixtures)
                return null;

            // Both the hall and the front entryway have a sibling named lamp_hallway.
            foreach (Transform fixture in fixtures)
                if (fixture.name == "lamp_hallway" &&
                    (fixture.position - EntrywayFixturePosition).sqrMagnitude < 0.01f &&
                    fixture.GetComponent<MeshRenderer>())
                    return fixture;
            return null;
        }

        private static Light FindWcLight(Transform appliances)
        {
            Transform wcLight = appliances ? appliances.Find("WC/LightWC") : null;
            return wcLight ? wcLight.GetComponent<Light>() : null;
        }

        private GameObject CreateLamp(Transform building, Transform appliances, string fuseName,
            Light source, string name, Vector3 position)
        {
            Transform mainSwitch = building.Find("Dynamics/FuseTable/Fusetable/MainSwitch");
            PlayMakerFSM fuses = appliances ? appliances.GetPlayMaker("Fuses") : null;
            FsmBool fuse = fuses ? fuses.FsmVariables.FindFsmBool(fuseName) : null;
            PlayMakerFSM mains = mainSwitch ? mainSwitch.GetPlayMaker("Use") : null;
            FsmBool mainsOn = mains ? mains.FsmVariables.FindFsmBool("Switch") : null;
            if (fuse == null || mainsOn == null)
                throw new IOException("The " + fuseName + " circuit or house main switch is unavailable.");

            Light lamp = source
                ? (Light)UnityEngine.Object.Instantiate(source, position, source.transform.rotation)
                : CreateStockWcLight(position);
            lamp.gameObject.SetActive(false);
            lamp.transform.SetParent(root.transform, true);
            lamp.gameObject.name = name;
            lamp.enabled = false;
            lamp.gameObject.AddComponent<HouseLightCircuit>().Initialize(lamp, appliances.gameObject, fuse, mainsOn);
            return lamp.gameObject;
        }

        private static Light CreateStockWcLight(Vector3 position)
        {
            GameObject emitter = new GameObject();
            emitter.SetActive(false);
            emitter.transform.position = position;
            Light lamp = emitter.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.color = new Color(0.9632353f, 0.9179066f, 0.5524438f);
            lamp.intensity = 2f;
            lamp.range = 5f;
            lamp.shadows = LightShadows.Hard;
            lamp.shadowStrength = 0.7f;
            lamp.shadowBias = 0.05f;
            lamp.shadowNormalBias = 0.4f;
            lamp.bounceIntensity = 0f;
            return lamp;
        }

        private void CreateSwitch(Transform source, GameObject lamp, string name, Vector3 position, float turn,
            bool initiallyOn)
        {
            if (!source)
                throw new IOException("The stock light switch is unavailable.");
            Quaternion rotation = Quaternion.AngleAxis(turn, Vector3.up) * source.rotation;
            GameObject wallSwitch = (GameObject)UnityEngine.Object.Instantiate(source.gameObject, position, rotation);
            wallSwitch.SetActive(false);
            wallSwitch.transform.SetParent(root.transform, true);
            wallSwitch.name = name;

            PlayMakerFSM use = wallSwitch.GetPlayMaker("Use");
            if (!use || use.Fsm.GetState("Position") == null)
                throw new IOException("The stock light switch Use FSM has changed.");

            FsmGameObject lights = use.FsmVariables.FindFsmGameObject("Lights");
            switchOn = use.FsmVariables.FindFsmBool("Switch");
            if (lights == null || switchOn == null)
                throw new IOException("The stock light switch controls are unavailable.");

            // Start at the native rocker-position state and leave the stock save states unreachable.
            use.Fsm.GlobalTransitions = new FsmTransition[0];
            use.Fsm.StartState = "Position";
            lights.Value = lamp;
            switchOn.Value = initiallyOn;
            wallSwitch.SetActive(true);
        }

        private void ReadFixtureMesh(DoorwayAssets assets)
        {
            using (BinaryReader reader = assets.Open(DoorwayAsset.Lamp))
            {
                if (reader.ReadInt32() != LampMeshFormat)
                    throw new IOException("Unknown WC lamp mesh data format.");
                fixtureMesh = MeshPatch.ReadMesh(reader, "Stock WC lamp", 1);
                if (reader.BaseStream.Position != reader.BaseStream.Length)
                    throw new IOException("Extra data after the WC lamp mesh.");
            }
        }

        private void CreatePantryFixture(MeshRenderer source)
        {
            GameObject fixture = new GameObject("Pantry light fixture");
            fixture.layer = source.gameObject.layer;
            fixture.transform.position = PantryFixturePosition;
            fixture.transform.SetParent(root.transform, true);
            fixture.AddComponent<MeshFilter>().sharedMesh = fixtureMesh;

            MeshRenderer renderer = fixture.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = source.sharedMaterial;
            renderer.shadowCastingMode = source.shadowCastingMode;
            renderer.receiveShadows = source.receiveShadows;
            renderer.useLightProbes = source.useLightProbes;
            renderer.reflectionProbeUsage = source.reflectionProbeUsage;
        }

        public override void Apply()
        {
            root.SetActive(true);
        }

        public override void Restore()
        {
            if (root)
            {
                root.SetActive(false);
                UnityEngine.Object.Destroy(root);
            }
            if (fixtureMesh)
                UnityEngine.Object.Destroy(fixtureMesh);
        }
    }

    public sealed class HouseLightCircuit : MonoBehaviour
    {
        private const float PowerCheckInterval = 0.1f;
        private Light lamp;
        private GameObject appliances;
        private FsmBool fuse;
        private FsmBool mainsOn;

        internal void Initialize(Light lamp, GameObject appliances, FsmBool fuse, FsmBool mainsOn)
        {
            this.lamp = lamp;
            this.appliances = appliances;
            this.fuse = fuse;
            this.mainsOn = mainsOn;
        }

        private void OnEnable()
        {
            UpdatePower();
            InvokeRepeating("UpdatePower", PowerCheckInterval, PowerCheckInterval);
        }

        private void OnDisable()
        {
            CancelInvoke("UpdatePower");
        }

        private void UpdatePower()
        {
            if (!lamp)
                return;
            bool powered = appliances && appliances.activeInHierarchy && mainsOn.Value && fuse.Value;
            if (lamp.enabled != powered)
                lamp.enabled = powered;
        }
    }
}
