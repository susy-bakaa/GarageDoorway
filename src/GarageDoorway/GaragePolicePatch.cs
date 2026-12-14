// Copyright (C) 2026 susy_baka
// Licensed under GNU GPL version 3 with the Unity Runtime Linking Exception. See LICENSE.

using System;
using System.IO;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using MSCLoader;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GarageDoorway
{
    internal sealed class GaragePolicePatch : Patch
    {
        private const string ArmPath = "Pivot/Char/skeleton/pelvis/spine_middle/spine_upper/collar_right";
        private const string TestEvent = "GARAGE_DOORWAY_TEST_POLICE";
        private PlayMakerFSM wanted;
        private GameObject cops;
        private GameObject guard;

        // The group is normally inactive. Use the same reference that the game activates.
        private static GameObject FindPoliceGroup(PlayMakerFSM controller)
        {
            FsmState home = controller ? controller.Fsm.GetState("At home") : null;
            if (home == null)
                return null;
            foreach (FsmStateAction action in home.Actions)
            {
                ActivateGameObject activate = action as ActivateGameObject;
                GameObject target = activate == null ? null : activate.gameObject.GameObject.Value;
                if (target && target.name == "COPS")
                    return target;
            }
            return null;
        }

        public override void Apply()
        {
            GameObject system = GameObject.Find("/Systems/PlayerWanted");
            wanted = system ? system.GetPlayMaker("Activate") : null;
            cops = FindPoliceGroup(wanted);
            Transform officer = cops ? cops.transform.Find("CopHome4") : null;
            Transform arm = officer ? officer.Find(ArmPath) : null;
            if (!arm)
                throw new IOException("Missing the parents' rear door officer.");

            // My Winter Car also has an apartment TriggerRearDoor under the same parent.
            Transform rear = null;
            foreach (Transform child in cops.transform)
                if (child.name == "TriggerRearDoor" && (child.position - officer.position).sqrMagnitude < 4f)
                    rear = child;
            if (!rear)
                throw new IOException("Missing the parents' rear door arrest trigger.");

            guard = new GameObject("Garage doorway police");
            guard.SetActive(false);
            guard.transform.SetParent(cops.transform, false);

            // Both leaves meet at X -16.484, Z 7.395. Stand clear of their swing.
            GameObject clone = (GameObject)Object.Instantiate(officer.gameObject,
                new Vector3(-16.484f, officer.position.y, 8.55f), Quaternion.Euler(0f, 180f, 0f));
            clone.transform.SetParent(guard.transform, true);
            clone.name = "Garage officer";

            GameObject trigger = (GameObject)Object.Instantiate(rear.gameObject,
                new Vector3(-16.484f, 0.757f, 8.22f), Quaternion.identity);
            trigger.transform.SetParent(guard.transform, true);
            trigger.name = "Garage arrest trigger";
            trigger.transform.localScale = Vector3.one;
            BoxCollider box = trigger.GetComponent<BoxCollider>();
            PlayMakerFSM player = trigger.GetPlayMaker("Player");
            if (!box || !box.isTrigger || !box.enabled || !player || !player.enabled)
                throw new IOException("Unexpected rear door arrest trigger.");
            box.center = Vector3.zero;
            box.size = new Vector3(2.8f, 3f, 1.4f);

            // The original trigger references a sibling, so Unity cannot remap the arm automatically.
            if (!player.Fsm.Initialized)
                player.Fsm.InitData();
            FsmState arrest = player.Fsm.GetState("State 2");
            PlayAnimation animation = arrest == null ? null :
                Array.Find(arrest.Actions, action => action is PlayAnimation) as PlayAnimation;
            SendEvent send = arrest == null ? null :
                Array.Find(arrest.Actions, action => action is SendEvent) as SendEvent;
            if (animation == null || animation.gameObject.GameObject.Value != arm.gameObject ||
                send == null || send.eventTarget.gameObject.GameObject.Value != wanted.gameObject ||
                send.eventTarget.fsmName.Value != wanted.FsmName || send.sendEvent.Name != "GLOBALEVENT")
                throw new IOException("Unexpected rear door arrest actions.");
            animation.gameObject.GameObject.Value = clone.transform.Find(ArmPath).gameObject;
            guard.SetActive(true);
        }

        public override void Restore()
        {
            if (guard)
            {
                guard.SetActive(false);
                Object.Destroy(guard);
            }
        }

        internal string StartTest(Transform building)
        {
            GameObject player = GameObject.Find("/PLAYER");
            if (!building || !player || (player.transform.position - building.position).sqrMagnitude > 75f * 75f)
                return "Move within 75 m of the parents' house first.";
            if (!guard || !cops || !wanted || !wanted.isActiveAndEnabled || !wanted.Fsm.Started ||
                wanted.Fsm.GetState("Activate cops") == null)
                return "The police controller is unavailable.";
            if (cops.activeSelf)
                return "The police are already here.";

            FsmBool pending = FsmVariables.GlobalVariables.FindFsmBool("PlayerWanted");
            FsmInt evasion = wanted.FsmVariables.FindFsmInt("PoliceEvasion");
            FsmInt days = wanted.FsmVariables.FindFsmInt("DaysInJail");
            if (wanted.ActiveStateName != "Idle" || pending == null || evasion == null || days == null || days.Value > 0)
                return "The police controller is not ready.";

            // Keep an existing warrant intact. A clean player needs a charge for the stock warrant.
            bool addCharge = !pending.Value && evasion.Value == 0;
            // Enter the normal dispatch state without changing the clock or broadcasting a wake-up.
            FsmEvent[] events = wanted.Fsm.Events;
            FsmTransition[] transitions = wanted.Fsm.GlobalTransitions;
            try
            {
                wanted.AddGlobalTransition(TestEvent, "Activate cops");
                if (addCharge)
                    evasion.Value = 1;
                wanted.SendEvent(TestEvent);
            }
            finally
            {
                wanted.Fsm.GlobalTransitions = transitions;
                wanted.Fsm.Events = events;
                if (addCharge && !cops.activeSelf)
                    evasion.Value = 0;
            }
            return cops.activeSelf ? "Police dispatched. Try leaving through the garage." : "Police visit failed to start.";
        }
    }
}
