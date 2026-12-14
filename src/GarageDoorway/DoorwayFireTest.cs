// Copyright (C) 2026 susy_baka
// Licensed under GNU GPL version 3 with the Unity Runtime Linking Exception. See LICENSE.

using MSCLoader;
using UnityEngine;

namespace GarageDoorway
{
    internal static class DoorwayFireTest
    {
        private const float TestDistance = 75f;

        internal static readonly string[] Rooms =
        {
            "None", "Bathroom", "Bedroom 1", "Bedroom 2", "Kitchen", "Living room", "Sauna",
        };

        private static readonly string[] SceneRooms =
        {
            null, "Bathroom", "Bedroom1", "Bedroom2", "Kitchen", "Livingroom", "Sauna",
        };

        internal static bool TryIgnite(Transform building, int roomIndex, out string message)
        {
            if (roomIndex <= 0 || roomIndex >= Rooms.Length)
            {
                message = "Select a room to start a fire test.";
                return false;
            }
            if (!building || !building.gameObject.activeInHierarchy)
            {
                message = "Load the game before starting a fire test.";
                return false;
            }

            GameObject player = GameObject.Find("/PLAYER");
            if (!player || (player.transform.position - building.position).sqrMagnitude > TestDistance * TestDistance)
            {
                message = null;
                return false;
            }

            string roomName = Rooms[roomIndex].ToLowerInvariant();
            string sceneName = SceneRooms[roomIndex];
            Transform room = building.Find("HOUSEFIRE/" + sceneName);
            Transform burnMesh = room ? room.Find("1") : null;
            Transform ignition = room ? room.Find("Fire" + sceneName) : null;
            PlayMakerFSM simulation = ignition ? ignition.GetPlayMaker("Simulation") : null;
            if (!burnMesh || !ReFrameFsmCompatibility.IsAvailable(simulation) || !simulation.Fsm.Started)
            {
                message = "The " + roomName + " fire controller is unavailable.";
                return false;
            }
            if (burnMesh.gameObject.activeSelf)
            {
                message = "The " + roomName + " already has fire damage.";
                return false;
            }
            if (simulation.ActiveStateName != "Wait")
            {
                message = "The " + roomName + " is already burning or has already had a fire this session.";
                return false;
            }

            // This local event is also how the stock simulation spreads to another room.
            simulation.SendEvent("FIRE");
            if (simulation.ActiveStateName != "Fire")
            {
                message = "The stock simulation did not start a fire in the " + roomName + ".";
                return false;
            }

            message = "Started a fire in the " + roomName + ".";
            return true;
        }
    }
}
