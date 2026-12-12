// Copyright (C) 2026 susy_baka
// Licensed under GNU GPL version 3 with the Unity Runtime Linking Exception. See LICENSE.

using System;
using MSCLoader;

namespace GarageDoorway
{
    public sealed partial class DoorwayMod
    {
        private const float NormalHeatSpeed = 1f;
        private const float MinimumHeatSpeed = 0.1f;
        private const float MaximumHeatSpeed = 100f;

        private SettingsCheckBox heatExchange;
        private SettingsCheckBox warmGarage;
        private SettingsSlider heatSpeed;

        internal bool HeatExchangeEnabled { get { return heatExchange != null && heatExchange.GetValue(); } }
        internal bool WarmGarageEnabled { get { return warmGarage != null && warmGarage.GetValue(); } }

        internal float HeatSpeedMultiplier
        {
            get
            {
                float speed = heatSpeed == null ? NormalHeatSpeed : heatSpeed.GetValue();
                return float.IsNaN(speed) ? NormalHeatSpeed : Math.Max(MinimumHeatSpeed, Math.Min(MaximumHeatSpeed, speed));
            }
        }

        private void CreateHeatSettings()
        {
            heatExchange = Settings.AddCheckBox("heatExchange", "Enable doorway heat exchange", false);
            warmGarage = Settings.AddCheckBox("warmGarage", "Let the house warm the garage (requires heat exchange)", false);

            // The old slider was gated by a separate debug toggle. Start this always-active setting at 1×.
            heatSpeed = Settings.AddSlider("heatSpeedMultiplier", "Heat exchange speed (×)",
                MinimumHeatSpeed, MaximumHeatSpeed, NormalHeatSpeed, decimalPoints: 1);
        }
    }
}
