// Copyright (C) 2026 susy_baka
// Licensed under GNU GPL version 3 with the Unity Runtime Linking Exception. See LICENSE.

using System;

namespace GarageDoorway
{
    internal sealed class DoorwayTemperatureMonitor
    {
        private const float RefreshInterval = 0.25f;
        private const float RateWindow = 2f;

        private readonly Action<string, string, string> display;
        private readonly Reading pantry;
        private readonly Reading kitchen;
        private readonly Reading garage;
        private float nextRefresh;
        private string displayedPantry;
        private string displayedKitchen;
        private string displayedGarage;

        internal DoorwayTemperatureMonitor(HouseTemperatures temperatures, Action<string, string, string> display)
        {
            this.display = display;
            pantry = new Reading(temperatures.Pantry);
            kitchen = new Reading(temperatures.Kitchen);
            garage = new Reading(temperatures.Garage);
        }

        internal void Refresh(float gameTime, float realTime)
        {
            if (realTime < nextRefresh)
                return;

            nextRefresh = realTime + RefreshInterval;
            string pantryText = pantry.Read(gameTime);
            string kitchenText = kitchen.Read(gameTime);
            string garageText = garage.Read(gameTime);
            if (pantryText != displayedPantry || kitchenText != displayedKitchen || garageText != displayedGarage)
            {
                displayedPantry = pantryText;
                displayedKitchen = kitchenText;
                displayedGarage = garageText;
                display(pantryText, kitchenText, garageText);
            }
        }

        private sealed class Reading
        {
            private readonly HouseTemperatures.Zone zone;
            private float startTime;
            private float startValue = float.NaN;
            private float rate = float.NaN;
            private float displayedValue = float.NaN;
            private float displayedRate = float.NaN;
            private string displayText;

            internal Reading(HouseTemperatures.Zone zone)
            {
                this.zone = zone;
            }

            internal string Read(float gameTime)
            {
                if (!zone.IsReady)
                {
                    startValue = float.NaN;
                    rate = float.NaN;
                    return null;
                }

                float value = zone.Value;
                float elapsed = gameTime - startTime;
                if (float.IsNaN(startValue) || elapsed >= RateWindow)
                {
                    // This window includes both vanilla and doorway effects after LateUpdate.
                    if (!float.IsNaN(startValue))
                        rate = (value - startValue) * 60f / elapsed;
                    startValue = value;
                    startTime = gameTime;
                }

                if (displayText == null || value != displayedValue || !rate.Equals(displayedRate))
                {
                    displayedValue = value;
                    displayedRate = rate;
                    displayText = float.IsNaN(rate)
                        ? string.Format("{0:F2} °C", value)
                        : string.Format("{0:F2} °C ({1:+0.00;-0.00;0.00} °C/min)", value, rate);
                }
                return displayText;
            }
        }
    }
}
