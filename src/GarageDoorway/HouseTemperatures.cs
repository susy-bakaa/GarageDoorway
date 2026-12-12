// Copyright (C) 2026 susy_baka
// Licensed under GNU GPL version 3 with the Unity Runtime Linking Exception. See LICENSE.

using HutongGames.PlayMaker;
using UnityEngine;

namespace GarageDoorway
{
    internal sealed class HouseTemperatures
    {
        internal readonly Zone Pantry;
        internal readonly Zone Kitchen;
        internal readonly Zone Garage;

        internal HouseTemperatures(Transform building)
        {
            Pantry = new Zone(FindFsm(building, "NoRainHouse2", "Data"));
            Kitchen = new Zone(FindFsm(building, "NoRainHouse1", "Data"));
            Garage = new Zone(FindFsm(building, "NoRainGarage", "Data"));
        }

        internal static PlayMakerFSM FindFsm(Transform building, string path, string name)
        {
            Transform target = building.Find(path);
            if (target)
                foreach (PlayMakerFSM fsm in target.GetComponents<PlayMakerFSM>())
                    if (fsm.FsmName == name)
                        return fsm;
            return null;
        }

        internal static bool IsInState(PlayMakerFSM fsm, string state)
        {
            return fsm && fsm.isActiveAndEnabled && fsm.Fsm.Started && fsm.ActiveStateName == state;
        }

        internal sealed class Zone
        {
            private readonly PlayMakerFSM data;
            private readonly FsmFloat temperature;
            private float lastValue;

            internal Zone(PlayMakerFSM data)
            {
                this.data = data;
                temperature = data ? data.FsmVariables.FindFsmFloat("Temp") : null;
            }

            internal bool IsBound { get { return temperature != null; } }
            internal bool IsReady
            {
                get { return IsBound && IsInState(data, "Set temp") && Value > -99f && !float.IsInfinity(Value); }
            }
            internal float Value { get { return temperature.Value; } }
            internal float Trend { get; private set; }

            internal void ResetTrend()
            {
                Trend = 0f;
                lastValue = Value;
            }

            internal void Sample(float seconds)
            {
                // Compare to our last output so the mod's own changes do not feed back into the vanilla trend.
                float rate = Mathf.Clamp((Value - lastValue) / seconds, -0.3f, 0.3f);
                Trend = Mathf.Lerp(Trend, rate, seconds / (1f + seconds));
                lastValue = Value;
            }

            internal void Change(float delta)
            {
                lastValue = temperature.Value = Value + delta;
            }
        }
    }
}
