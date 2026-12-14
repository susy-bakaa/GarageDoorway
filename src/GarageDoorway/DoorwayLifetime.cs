// Copyright (C) 2026 susy_baka
// Licensed under GNU GPL version 3 with the Unity Runtime Linking Exception. See LICENSE.

using System;
using UnityEngine;

namespace GarageDoorway
{
    internal enum HouseCondition
    {
        Unavailable,
        Intact,
        Burned
    }

    public sealed class DoorwayLifetime : MonoBehaviour
    {
        private const string KitchenBurnMeshPath = "Kitchen/1";
        private const string LivingRoomBurnMeshPath = "Livingroom/1";

        // Each room's fire FSM activates these meshes in Burn gfx and in Destroyed on save load.
        private static readonly string[] BurnMeshPaths =
        {
            "Bathroom/1", "Bedroom1/1", "Bedroom2/1", KitchenBurnMeshPath, LivingRoomBurnMeshPath, "Sauna/1",
        };

        private GameObject[] burnMeshes;
        private GameObject kitchenBurnMesh;
        private GameObject livingRoomBurnMesh;
        private Action onKitchenDamaged;
        private Action onLivingRoomDamaged;
        private Action onHouseUnavailable;
        private bool houseBurned;
        private bool kitchenBurned;
        private bool livingRoomBurned;
        private NativeDoorPatch door;
        private DoorwayMod mod;
        private HouseTemperatures temperatures;
        private DoorwayTemperatureMonitor temperatureMonitor;
        private DoorwayHeatExchange heatExchange;
        private bool checkedHeatExchange;
        private MeshRenderer waitingWall;
        private Action<bool> retryDoorway;
        private Action<string> onDoorInvalid;
        private int stagedFrame;
        private bool checkedStart;

        internal Transform Building { get; private set; }

        internal static DoorwayLifetime WatchHouse(DoorwayMod mod, Action onKitchenDamaged,
            Action onLivingRoomDamaged, Action onHouseUnavailable)
        {
            GameObject houseFire = GameObject.Find("/YARD/Building/HOUSEFIRE");
            if (!houseFire)
            {
                Debug.LogWarning("[Garage Doorway] The house fire controller is unavailable.");
                return null;
            }

            GameObject[] meshes = new GameObject[BurnMeshPaths.Length];
            for (int i = 0; i < meshes.Length; i++)
            {
                Transform burnMesh = houseFire.transform.Find(BurnMeshPaths[i]);
                if (!burnMesh)
                {
                    Debug.LogWarning("[Garage Doorway] Missing stock house burn mesh " + BurnMeshPaths[i]);
                    return null;
                }
                meshes[i] = burnMesh.gameObject;
            }

            GameObject observer = new GameObject("Garage doorway lifetime");
            DoorwayLifetime lifetime = observer.AddComponent<DoorwayLifetime>();
            lifetime.mod = mod;
            lifetime.Building = houseFire.transform.parent;
            if (mod.SupportsTemperature)
            {
                lifetime.temperatures = new HouseTemperatures(lifetime.Building);
                lifetime.temperatureMonitor = new DoorwayTemperatureMonitor(lifetime.temperatures, mod.DisplayTemperatures);
            }
            lifetime.burnMeshes = meshes;
            lifetime.kitchenBurnMesh = houseFire.transform.Find(KitchenBurnMeshPath).gameObject;
            lifetime.livingRoomBurnMesh = houseFire.transform.Find(LivingRoomBurnMeshPath).gameObject;
            lifetime.houseBurned = lifetime.Condition == HouseCondition.Burned;
            lifetime.kitchenBurned = lifetime.KitchenBurned;
            lifetime.livingRoomBurned = lifetime.LivingRoomBurned;
            lifetime.onKitchenDamaged = onKitchenDamaged;
            lifetime.onLivingRoomDamaged = onLivingRoomDamaged;
            lifetime.onHouseUnavailable = onHouseUnavailable;
            return lifetime;
        }

        internal HouseCondition Condition
        {
            get
            {
                HouseCondition condition = houseBurned ? HouseCondition.Burned : HouseCondition.Intact;
                foreach (GameObject mesh in burnMeshes)
                {
                    if (!mesh)
                        return HouseCondition.Unavailable;
                    if (condition == HouseCondition.Intact && mesh.activeSelf)
                        condition = HouseCondition.Burned;
                }
                return condition;
            }
        }

        internal bool KitchenBurned
        {
            get { return kitchenBurned || (kitchenBurnMesh && kitchenBurnMesh.activeSelf); }
        }

        internal bool LivingRoomBurned
        {
            get { return livingRoomBurned || (livingRoomBurnMesh && livingRoomBurnMesh.activeSelf); }
        }

        internal void WatchDoor(NativeDoorPatch door, Action<string> onDoorInvalid)
        {
            this.door = door;
            this.onDoorInvalid = onDoorInvalid;
            stagedFrame = Time.frameCount;
        }

        internal void WaitForWallRenderer(MeshRenderer renderer, Action<bool> retry)
        {
            waitingWall = renderer;
            retryDoorway = retry;
        }

        private void LateUpdate()
        {
            HouseCondition condition = Condition;
            if (condition == HouseCondition.Unavailable)
            {
                onHouseUnavailable();
                return;
            }
            if (condition == HouseCondition.Burned)
                houseBurned = true;

            if (!livingRoomBurned && LivingRoomBurned)
            {
                livingRoomBurned = true;
                onLivingRoomDamaged();
            }

            if (!KitchenBurned)
                UpdateDoorAndHeat();
            else if (!kitchenBurned)
            {
                kitchenBurned = true;
                door = null;
                heatExchange = null;
                onKitchenDamaged();
            }

            if (retryDoorway != null && (!waitingWall || waitingWall.enabled))
            {
                Action<bool> retry = retryDoorway;
                retryDoorway = null;
                waitingWall = null;
                retry(KitchenBurned);
            }

            if (temperatureMonitor != null)
                temperatureMonitor.Refresh(Time.time, Time.realtimeSinceStartup);
        }

        private void UpdateDoorAndHeat()
        {
            if (door == null)
                return;
            if (!door.IsIntact)
            {
                InvalidateDoor("The added door is no longer intact.");
                return;
            }

            // PlayMaker resolves the clone's Pivot during Start after activation.
            if (Time.frameCount == stagedFrame)
                return;
            if (!checkedStart)
            {
                checkedStart = true;
                if (!door.StartedClosed())
                {
                    InvalidateDoor("The native Use FSM did not initialize to its own closed door.");
                    return;
                }
            }

            if (temperatures == null)
                return;

            bool heatEnabled = mod.HeatExchangeEnabled;
            if (heatEnabled && !checkedHeatExchange)
            {
                checkedHeatExchange = true;
                heatExchange = DoorwayHeatExchange.TryCreate(Building, temperatures);
            }
            if (heatExchange != null)
                heatExchange.Update(Time.deltaTime, heatEnabled, door.IsOpen,
                    mod.WarmGarageEnabled, mod.HeatSpeedMultiplier);
        }

        private void InvalidateDoor(string reason)
        {
            door = null;
            heatExchange = null;
            onDoorInvalid(reason);
        }
    }
}
