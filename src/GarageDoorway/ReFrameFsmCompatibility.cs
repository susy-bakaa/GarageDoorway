// Copyright (C) 2026 susy_baka
// Licensed under GNU GPL version 3 with the Unity Runtime Linking Exception. See LICENSE.

using System;
using System.Reflection;
using MSCLoader;

namespace GarageDoorway
{
    internal static class ReFrameFsmCompatibility
    {
        private static readonly Func<PlayMakerFSM, bool> IsPausedByReFrame = FindReFramePauseCheck();

        internal static bool IsAvailable(PlayMakerFSM fsm)
        {
            // ReFrame suspends idle PlayMaker components while preserving their state.
            return fsm && fsm.gameObject.activeInHierarchy &&
                (fsm.enabled || (IsPausedByReFrame != null && IsPausedByReFrame(fsm)));
        }

        private static Func<PlayMakerFSM, bool> FindReFramePauseCheck()
        {
            foreach (Mod mod in ModLoader.LoadedMods)
            {
                if (mod.ID != "ReFrame")
                    continue;

                Type guard = mod.GetType().Assembly.GetType("ReFrame.PlayMakerEventGuard");
                MethodInfo method = guard == null ? null : guard.GetMethod("IsPaused",
                    BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(PlayMakerFSM) }, null);
                if (method != null && method.ReturnType == typeof(bool))
                    return (Func<PlayMakerFSM, bool>)Delegate.CreateDelegate(typeof(Func<PlayMakerFSM, bool>), method, false);
                break;
            }
            return null;
        }
    }
}
