// Copyright (C) 2026 susy_baka
// Licensed under GNU GPL version 3 with the Unity Runtime Linking Exception. See LICENSE.

using HutongGames.PlayMaker;
using UnityEngine;

namespace GarageDoorway
{
    internal sealed class DoorwayHeatExchange
    {
        private const float StartGap = 5f;
        private const float GarageShare = 0.25f;
        private const float PantryOnlyGarageWarming = 1f / 3f;
        private const float KitchenCoupling = 0.6f;
        private const float TransferPerDegree = 0.0003f;
        private const float MaxTransferRate = 0.012f;
        private const float SampleInterval = 0.25f;
        private const float OppositionScale = 0.004f;

        private readonly PlayMakerFSM kitchenDoor;
        private readonly FsmBool kitchenDoorOpen;
        private readonly HouseTemperatures.Zone kitchen;
        private readonly HouseTemperatures.Zone pantry;
        private readonly HouseTemperatures.Zone garage;
        private readonly PlayMakerFSM fireplace;
        private readonly FsmFloat fireHeat;
        private readonly PlayMakerFSM ventilation;
        private readonly FsmFloat ventCooling;
        private readonly System.Random random = new System.Random();

        private bool sampling;
        private float elapsed = SampleInterval;
        private float pantryOpenSeconds;
        private float kitchenOpenSeconds;
        private float kitchenStopGap;
        private float pantryStopGap;

        private DoorwayHeatExchange(Transform building, HouseTemperatures temperatures)
        {
            kitchenDoor = HouseTemperatures.FindFsm(building, "KITCHEN/DoorPantry/Pivot/Handle", "Use");
            kitchenDoorOpen = kitchenDoor ? kitchenDoor.FsmVariables.FindFsmBool("DoorOpen") : null;
            kitchen = temperatures.Kitchen;
            pantry = temperatures.Pantry;
            garage = temperatures.Garage;
            fireplace = HouseTemperatures.FindFsm(building, "LIVINGROOM/Fireplace/SetFire", "Use");
            fireHeat = fireplace ? fireplace.FsmVariables.FindFsmFloat("HeatingEfficiency") : null;
            ventilation = HouseTemperatures.FindFsm(building, "Garage/GarageDoors", "Cooling");
            ventCooling = ventilation ? ventilation.FsmVariables.FindFsmFloat("CoolingRate") : null;
        }

        internal static DoorwayHeatExchange TryCreate(Transform building, HouseTemperatures temperatures)
        {
            DoorwayHeatExchange exchange = new DoorwayHeatExchange(building, temperatures);
            if (exchange.kitchenDoorOpen != null && exchange.kitchen.IsBound &&
                exchange.pantry.IsBound && exchange.garage.IsBound)
                return exchange;

            Debug.LogWarning("[Garage Doorway] Heat exchange unavailable. The stock Pantry door or temperature zones have changed.");
            return null;
        }

        internal void Update(float deltaTime, bool enabled, bool garageDoorOpen, bool warmGarage, float speed)
        {
            if (!enabled)
            {
                sampling = false;
                elapsed = SampleInterval;
                ResetPassage();
                return;
            }

            bool kitchenConnected = garageDoorOpen && kitchenDoorOpen.Value &&
                ReFrameFsmCompatibility.IsAvailable(kitchenDoor) && kitchenDoor.Fsm.Started;
            if (!garageDoorOpen)
                ResetPassage();
            else if (!kitchenConnected)
            {
                kitchenOpenSeconds = 0f;
                kitchenStopGap = 0f;
            }
            if (deltaTime <= 0f)
                return;

            // Track short door transitions each frame. Read temperatures only on a sample.
            elapsed += deltaTime;
            if (garageDoorOpen)
                pantryOpenSeconds += deltaTime;
            if (kitchenConnected)
                kitchenOpenSeconds += deltaTime;
            if (elapsed < SampleInterval)
                return;

            if (!kitchen.IsReady || !pantry.IsReady || !garage.IsReady)
            {
                sampling = false;
                ResetPassage();
            }
            else if (!sampling)
            {
                sampling = true;
                kitchen.ResetTrend();
                pantry.ResetTrend();
                garage.ResetTrend();
            }
            else
            {
                kitchen.Sample(elapsed);
                pantry.Sample(elapsed);
                garage.Sample(elapsed);
                if (pantryOpenSeconds > 0f)
                    Transfer(warmGarage, speed);
            }

            elapsed = 0f;
            pantryOpenSeconds = 0f;
            kitchenOpenSeconds = 0f;
        }

        private void ResetPassage()
        {
            pantryOpenSeconds = 0f;
            kitchenOpenSeconds = 0f;
            kitchenStopGap = 0f;
            pantryStopGap = 0f;
        }

        private void Transfer(bool warmGarage, float speed)
        {
            // Read these two sources directly as well as tracking net changes. Their effects
            // can be strong even when the game clamps a room to its temperature limit.
            float flameRate = fireHeat != null && HouseTemperatures.IsInState(fireplace, "Burn") ? fireHeat.Value : 0f;
            float garageCooling = Mathf.Max(0f, -garage.Trend);
            if (ventCooling != null && ventilation && ventilation.isActiveAndEnabled)
                garageCooling = Mathf.Max(garageCooling, ventCooling.Value);
            float garageYield = warmGarage ? YieldToVanilla(garageCooling, speed) : 0f;
            float pantryWarming = garageYield * Mathf.Lerp(PantryOnlyGarageWarming, 1f,
                kitchenOpenSeconds / pantryOpenSeconds);

            // Both stock house regions can feed the passage. Use the stronger warming
            // contribution rather than adding them, so the one garage opening is counted once.
            float fromPantry = TransferFrom(pantry, pantryOpenSeconds, ref pantryStopGap, warmGarage, speed, flameRate, pantryWarming);
            float fromKitchen = kitchenOpenSeconds > 0f
                ? TransferFrom(kitchen, kitchenOpenSeconds * KitchenCoupling, ref kitchenStopGap, warmGarage, speed, flameRate, garageYield)
                : 0f;
            float gain = Mathf.Max(fromPantry, fromKitchen);
            if (gain > 0f)
                garage.Change(gain);
        }

        private float TransferFrom(HouseTemperatures.Zone room, float coupledSeconds, ref float stopGap,
            bool warmGarage, float speed, float flameRate, float garageYield)
        {
            float gap = room.Value - garage.Value;
            if (stopGap == 0f)
            {
                if (gap <= StartGap)
                    return 0f;
                stopGap = 0.5f + (StartGap - 0.5f) * (float)random.NextDouble();
            }

            float remaining = gap - stopGap;
            if (remaining <= 0.0001f)
            {
                stopGap = 0f;
                return 0f;
            }

            // Use 75% of the budget on the house side when warming is enabled.
            // Each side gives way independently to its vanilla systems.
            float budget = Mathf.Min(gap * TransferPerDegree, MaxTransferRate) * coupledSeconds * speed;
            float houseYield = YieldToVanilla(Mathf.Max(flameRate, room.Trend), speed);
            float loss = budget * (warmGarage ? 1f - GarageShare : 1f) * houseYield;
            float gain = budget * GarageShare * garageYield;
            if (loss + gain >= remaining)
            {
                float fraction = remaining / (loss + gain);
                loss *= fraction;
                gain *= fraction;
                stopGap = 0f;
            }

            room.Change(-loss);
            return gain;
        }

        private static float YieldToVanilla(float opposingRate, float speed)
        {
            // A faster setting speeds up quiet rooms while strong vanilla rates still dominate.
            return 1f / (1f + Mathf.Max(0f, opposingRate) * speed / OppositionScale);
        }
    }
}
