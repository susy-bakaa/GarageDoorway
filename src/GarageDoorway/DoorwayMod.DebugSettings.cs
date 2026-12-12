// Copyright (C) 2026 susy_baka
// Licensed under GNU GPL version 3 with the Unity Runtime Linking Exception. See LICENSE.

using MSCLoader;

namespace GarageDoorway
{
    public sealed partial class DoorwayMod
    {
        private const string NoTemperature = "Unavailable";
        private const string NoTestFire = "No test fire started.";

        private SettingsText pantryTemperature;
        private SettingsText kitchenTemperature;
        private SettingsText garageTemperature;
        private SettingsDropDownList fireRoom;
        private SettingsText fireStatus;

        private void CreateDebugSettings()
        {
            Settings.AddHeader("Debug", collapsedByDefault: true);
            if (SupportsTemperature)
            {
                pantryTemperature = Settings.AddText("Pantry  " + NoTemperature);
                kitchenTemperature = Settings.AddText("Kitchen  " + NoTemperature);
                garageTemperature = Settings.AddText("Garage  " + NoTemperature);
            }
            fireRoom = Settings.AddDropDownList("debugFireRoom", "Test fire room", DoorwayFireTest.Rooms, 0);
            Settings.AddButton("Start test fire", StartTestFire);
            Settings.AddText("If you save after a fire, the damage is permanent.");
            fireStatus = Settings.AddText(NoTestFire);
        }

        internal void DisplayTemperatures(string pantry, string kitchen, string garage)
        {
            if (pantryTemperature == null)
                return;
            SetDebugText(pantryTemperature, "Pantry  " + (pantry ?? NoTemperature));
            SetDebugText(kitchenTemperature, "Kitchen  " + (kitchen ?? NoTemperature));
            SetDebugText(garageTemperature, "Garage  " + (garage ?? NoTemperature));
        }

        private void ResetDebugSettings()
        {
            DisplayTemperatures(null, null, null);
            if (fireRoom != null && fireRoom.GetSelectedItemIndex() != 0)
                fireRoom.SetSelectedItemIndex(0);
            SetDebugText(fireStatus, NoTestFire);
        }

        private void StartTestFire()
        {
            HouseCondition condition = lifetime ? lifetime.Condition : HouseCondition.Unavailable;
            if (condition == HouseCondition.Unavailable)
            {
                SetDebugText(fireStatus, "Load a game at the parents' house first.");
                return;
            }
            if (condition != HouseCondition.Intact)
            {
                SetDebugText(fireStatus, "The house already has permanent fire damage.");
                return;
            }

            string message;
            DoorwayFireTest.TryIgnite(lifetime.Building, fireRoom.GetSelectedItemIndex(), out message);
            if (message != null)
                SetDebugText(fireStatus, message);
        }

        private static void SetDebugText(SettingsText row, string text)
        {
            if (row != null && row.GetValue() != text)
                row.SetValue(text);
        }
    }
}
