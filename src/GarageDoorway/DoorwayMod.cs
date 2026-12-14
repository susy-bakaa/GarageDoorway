// Copyright (C) 2026 susy_baka
// Licensed under GNU GPL version 3 with the Unity Runtime Linking Exception. See LICENSE.

using System;
using System.Collections.Generic;
using System.IO;
using MSCLoader;
using UnityEngine;

namespace GarageDoorway
{
    public sealed partial class DoorwayMod : Mod
    {
        private const int OpeningFormat = 0x33524447; // GDR3
        private const int FingerprintOpeningFormat = 0x32524447; // GDR2
        private const int LegacyOpeningFormat = 0x31524447; // GDR1
        private const int OpeningMeshCount = 3;
        private const string LightSwitchesSaveKey = "lightSwitches";
        private static readonly string ReleaseVersion = typeof(DoorwayMod).Assembly.GetName().Version.ToString(3);

        public override string ID { get { return "GarageDoorway"; } }
        public override string Name { get { return "Garage Doorway"; } }
        public override string Author { get { return "susy_baka"; } }
        public override string Version { get { return ReleaseVersion; } }
        public override string Description
        {
            get
            {
                return "Adds a working door between the pantry and garage, with optional pantry and entryway lights. " +
                    "My Winter Car also supports doorway heat exchange.";
            }
        }
        public override Game SupportedGames { get { return Game.MySummerCar_And_MyWinterCar; } }

        private static bool IsSummerCar { get { return ModLoader.CurrentGame == Game.MySummerCar; } }
        internal bool SupportsTemperature { get { return ModLoader.CurrentGame == Game.MyWinterCar; } }

        private readonly List<Patch> patches = new List<Patch>();
        private DoorwayAssets assets;
        private SettingsDropDownList swingDirection;
        private SettingsCheckBox pantryLighting;
        private SettingsCheckBox entrywayLighting;
        private HouseLightPatch pantryLight;
        private HouseLightPatch entrywayLight;
        private bool pantrySwitchOn;
        private bool entrywaySwitchOn;
        private DoorwayLifetime lifetime;
        private DoorwayWarning warning;
        private NativeDoorPatch door;
        private FramePatch frame;
        private BuildingLodPatch buildingLod;
        private GaragePolicePatch garagePolice;

        public override void ModSetup()
        {
            SetupFunction(Setup.ModSettings, CreateSettings);
            SetupFunction(Setup.ModSettingsLoaded, UpdateLights);
            SetupFunction(Setup.PostLoad, Apply);
            SetupFunction(Setup.OnSave, SaveLightSwitches);
            SetupFunction(Setup.OnModDisabled, Restore);
            SetupFunction(Setup.OnMenuLoad, Restore);
        }

        private void CreateSettings()
        {
            swingDirection = Settings.AddDropDownList("doorSwing", "Door opens into (on next game load)",
                new[] { "Garage", "Pantry" }, 0, null, true);
            // Preserve the saved lighting preference across 1.0.0 builds.
            pantryLighting = Settings.AddCheckBox("closetLight", "Add pantry light and switch",
                false, UpdatePantryLight, true);
            entrywayLighting = Settings.AddCheckBox("entrywayLight", "Add entryway light and switch",
                false, UpdateEntrywayLight, true);
            if (SupportsTemperature)
                CreateHeatSettings();
            CreateDebugSettings();
        }

        private void Apply()
        {
            if (lifetime)
                return;

            lifetime = DoorwayLifetime.WatchHouse(this, ApplyKitchenFireDamage, RestoreEntrywayLight, Restore);
            if (!lifetime)
                return;

            ApplyDoorway(lifetime.KitchenBurned);
            LoadLightSwitches();
            UpdateLights();
        }

        private void ApplyDoorway(bool kitchenBurned)
        {
            if (patches.Count != 0)
                return;
            if (ModLoader.IsModPresent("Home_garage_door"))
            {
                Debug.LogWarning("[Garage Doorway] Disable Home Garage Door to use this doorway.");
                return;
            }

            bool readingOpening = true;
            try
            {
                Renderer[] walls = ReadOpening();
                readingOpening = false;
                bool opensIntoPantry = swingDirection != null && swingDirection.GetSelectedItemIndex() == 1;
                frame = FramePatch.Create(lifetime.Building, GetAssets(), opensIntoPantry);
                if (!kitchenBurned)
                    door = NativeDoorPatch.Create(lifetime.Building, opensIntoPantry);

                Renderer[] detail = door == null ? new[] { frame.Renderer } : new[] { frame.Renderer, door.Renderer };
                buildingLod = BuildingLodPatch.Create(lifetime.Building, IsSummerCar, walls, detail);
                patches.Add(buildingLod);
                garagePolice = new GaragePolicePatch();
                patches.Add(garagePolice);

                foreach (Patch patch in patches)
                    patch.Apply();
                if (kitchenBurned)
                    ApplyBurnedFinish();
                frame.Apply();
                if (door != null)
                {
                    door.Apply();
                    lifetime.WatchDoor(door, RemoveInvalidDoorway);
                }
            }
            catch (Exception exception)
            {
                RestoreDoorway();
                WallRendererDisabledException disabledWall = exception as WallRendererDisabledException;
                if (disabledWall != null && !IsSummerCar && ModLoader.IsModPresent("ReFrame"))
                {
                    // ReFrame owns the disabled renderer until it restores it on approach or on toggle-off.
                    lifetime.WaitForWallRenderer(disabledWall.Renderer, ApplyDoorway);
                    Debug.Log("[Garage Doorway] Waiting for the house wall to render again. " + exception.Message);
                }
                else
                    ReportDoorwayFailure(readingOpening ? "GD-WALL" : "GD-SETUP", exception);
                return;
            }
            Debug.Log(kitchenBurned
                ? "[Garage Doorway] Applied the open passage in the burned kitchen."
                : "[Garage Doorway] Applied the garage doorway and native swinging door.");
        }

        private void ReportDoorwayFailure(string code, Exception failure)
        {
            Debug.LogWarning("[Garage Doorway] No doorway applied. " + code + " " + failure);
            try
            {
                if (!warning)
                    warning = DoorwayWarning.Show(this, code, failure);
            }
            catch (Exception error)
            {
                Debug.LogWarning("[Garage Doorway] Could not show the warning. " + error.Message);
            }
        }

        private Renderer[] ReadOpening()
        {
            List<Renderer> walls = new List<Renderer>(2);
            using (BinaryReader reader = GetAssets().Open(DoorwayAsset.Opening))
            {
                int format = reader.ReadInt32();
                if (format != OpeningFormat && format != FingerprintOpeningFormat && format != LegacyOpeningFormat)
                    throw new IOException("Unknown doorway data format.");
                if (reader.ReadInt32() != OpeningMeshCount)
                    throw new IOException("Invalid doorway target count.");

                using (StaticWallScene scene = format != LegacyOpeningFormat
                    ? new StaticWallScene(Path.Combine(Application.dataPath, "level2"))
                    : null)
                {
                    for (int i = 0; i < OpeningMeshCount; i++)
                    {
                        MeshPatch mesh = MeshPatch.Read(reader, scene, format == OpeningFormat);
                        patches.Add(mesh);
                        if (mesh.Renderer)
                            walls.Add(mesh.Renderer);
                    }
                }

                patches.Add(BoxPatch.Read(reader));
                patches.Add(ThresholdPatch.Read(reader));
                if (reader.BaseStream.Position != reader.BaseStream.Length)
                    throw new IOException("Extra data after the doorway meshes.");
            }
            return walls.ToArray();
        }

        private DoorwayAssets GetAssets()
        {
            if (assets == null)
                assets = new DoorwayAssets(ModLoader.GetModAssetsFolder(this), IsSummerCar);
            return assets;
        }

        private void RemoveInvalidDoorway(string reason)
        {
            RestoreDoorway();
            Debug.LogWarning("[Garage Doorway] Removed the doorway. " + reason);
        }

        private void ApplyKitchenFireDamage()
        {
            RestoreLight(ref pantryLight);
            if (buildingLod == null)
                return;

            RestoreDoor();
            ApplyBurnedFinish();
            Debug.Log("[Garage Doorway] Removed the door after permanent kitchen fire damage.");
        }

        private void ApplyBurnedFinish()
        {
            buildingLod.SetRenderers(frame.Renderer);
            KitchenDebrisEdgePatch debris = null;
            try
            {
                MeshRenderer source = KitchenDebrisEdgePatch.FindSource(lifetime.Building);
                frame.Renderer.sharedMaterial = source.sharedMaterial;
                debris = KitchenDebrisEdgePatch.Create(source);
                debris.Apply();
                buildingLod.SetRenderers(frame.Renderer, debris.Renderer);
                patches.Add(debris);
            }
            catch (Exception exception)
            {
                if (debris != null)
                    debris.Restore();
                Debug.LogWarning("[Garage Doorway] Could not finish the burned passage. " + exception.Message);
            }
        }

        private void UpdateLights()
        {
            UpdatePantryLight();
            UpdateEntrywayLight();
        }

        private void LoadLightSwitches()
        {
            bool[] switches = null;
            try
            {
                switches = SaveLoad.ReadValueAsArray<bool>(this, LightSwitchesSaveKey);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[Garage Doorway] Could not read the saved light switches. " + exception.Message);
            }
            bool hasSavedSwitches = switches != null && switches.Length == 2;
            pantrySwitchOn = hasSavedSwitches && switches[0];
            entrywaySwitchOn = hasSavedSwitches && switches[1];
        }

        private void SaveLightSwitches()
        {
            if (!lifetime)
                return;

            SaveLoad.WriteValue(this, LightSwitchesSaveKey, new[]
            {
                pantryLight != null ? pantryLight.IsOn : pantrySwitchOn,
                entrywayLight != null ? entrywayLight.IsOn : entrywaySwitchOn,
            });
        }

        private void UpdatePantryLight()
        {
            if (!lifetime || lifetime.KitchenBurned || lifetime.Condition == HouseCondition.Unavailable)
                return;
            UpdateLight(pantryLighting, ref pantryLight, ref pantrySwitchOn, "Pantry",
                on => HouseLightPatch.CreatePantry(lifetime.Building, GetAssets(), on));
        }

        private void UpdateEntrywayLight()
        {
            if (!lifetime || lifetime.LivingRoomBurned || lifetime.Condition == HouseCondition.Unavailable)
                return;
            UpdateLight(entrywayLighting, ref entrywayLight, ref entrywaySwitchOn, "entryway",
                on => HouseLightPatch.CreateEntryway(lifetime.Building, on));
        }

        private static void UpdateLight(SettingsCheckBox setting, ref HouseLightPatch light, ref bool switchOn,
            string room, Func<bool, HouseLightPatch> create)
        {
            if (setting == null || !setting.GetValue())
            {
                if (light != null)
                    switchOn = light.IsOn;
                RestoreLight(ref light);
                return;
            }
            if (light != null)
                return;

            try
            {
                light = create(switchOn);
                light.Apply();
            }
            catch (Exception exception)
            {
                RestoreLight(ref light);
                Debug.LogWarning("[Garage Doorway] No " + room + " light applied. " + exception.Message);
            }
        }

        private void RestoreEntrywayLight()
        {
            RestoreLight(ref entrywayLight);
        }

        private static void RestoreLight(ref HouseLightPatch light)
        {
            if (light == null)
                return;
            light.Restore();
            light = null;
        }

        private void RestoreDoorway()
        {
            RestoreDoor();
            for (int i = patches.Count - 1; i >= 0; i--)
                patches[i].Restore();
            patches.Clear();
            garagePolice = null;
            if (frame != null)
            {
                frame.Restore();
                frame = null;
            }
            buildingLod = null;
        }

        private void RestoreDoor()
        {
            if (door != null)
            {
                door.Restore();
                door = null;
            }
        }

        private void Restore()
        {
            if (warning)
                warning.Close();
            warning = null;
            if (lifetime)
            {
                lifetime.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(lifetime.gameObject);
            }
            lifetime = null;
            ResetDebugSettings();
            RestoreLight(ref pantryLight);
            RestoreEntrywayLight();
            RestoreDoorway();
        }
    }
}
