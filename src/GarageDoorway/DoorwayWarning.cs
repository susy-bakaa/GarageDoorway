// Copyright (C) 2026 susy_baka
// Licensed under GNU GPL version 3 with the Unity Runtime Linking Exception. See LICENSE.

using System;
using System.IO;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using MSCLoader;
using UnityEngine;
using UnityEngine.UI;

namespace GarageDoorway
{
    // Lives on our Copy button, which MSCLoader keeps even if it switches to a scrollable dialog.
    internal sealed class DoorwayWarning : MonoBehaviour
    {
        private Toggle dismiss;
        private string settingsFile;
        private string versions;
        private FsmBool menu;
        private GetKeyDown escape;

        internal static DoorwayWarning Show(DoorwayMod mod, string code, Exception failure)
        {
            bool summer = ModLoader.CurrentGame == Game.MySummerCar;
            string game = summer ? "My Summer Car" : "My Winter Car";
            string file = Path.Combine(ModLoader.GetModSettingsFolder(mod), summer ? "warning-msc.txt" : "warning-mwc.txt");
            int build = 0;
            try
            {
                if (ModLoader.CheckSteam())
                    build = Steamworks.SteamApps.GetAppBuildId();
            }
            catch (Exception error)
            {
                Debug.LogWarning("[Garage Doorway] Could not read the Steam build. " + error.Message);
            }

            string loader = typeof(ModLoader).Assembly.GetName().Version.ToString();
            string stamp = null;
            try
            {
                // In standalone copies Steam can't identify the game build.
                FileInfo scene = new FileInfo(Path.Combine(Application.dataPath, "level2"));
                string revision = build > 0 ? build.ToString() : scene.Length + "-" + scene.LastWriteTimeUtc.Ticks;
                stamp = mod.Version + "|" + loader + "|" + revision;
                if (File.Exists(file))
                {
                    if (File.ReadAllText(file) == stamp)
                        return null;
                    File.Delete(file);
                }
            }
            catch (Exception error)
            {
                Debug.LogWarning("[Garage Doorway] Could not check the warning preference. " + error.Message);
            }

            // Keep the diagnostic code in the clipboard report and out of the title.
            string title = mod.Name + " " + mod.Version;
            string details = game + (build > 0 ? " build " + build : "") + " / MSCLoader " + loader;
            if (ModLoader.IsModPresent("ReFrame"))
                details += " / ReFrame " + ModLoader.GetModVersionByID("ReFrame");
            details += "\n" + (failure.GetType() == typeof(IOException) && !failure.Message.Contains("\\") &&
                !failure.Message.Contains(Application.dataPath) ? failure.Message : failure.GetType().Name);
            string message = "The doorway could not be installed. The original wall remains.\n\n" +
                details + "\n\nUpdate the DLL and both mesh packs together. " +
                "If this persist, send these details to the mod author, or submit a bug report.";

            DoorwayWarning warning = null;
            ModUI.ShowCustomMessage(message, title, new[]
            {
                ModUI.CreateMessageBoxBtn("Copy details", delegate
                {
                    if (warning)
                        warning.Confirm();
                    TextEditor editor = new TextEditor();
                    editor.content.text = title + " [" + code + "]\n" + details;
                    editor.SelectAll();
                    editor.Copy();
                }),
                ModUI.CreateMessageBoxBtn("OK", delegate { if (warning) warning.Confirm(); })
            });

            // ShowCustomMessage returns no handle. Identify just our own message and its controls.
            foreach (Text body in FindObjectsOfType<Text>())
            {
                if (body.text != message)
                    continue;
                Transform box = FindBox(body.transform);
                if (!box)
                    break;
                Button copy = box.GetComponentInChildren<Button>();
                if (!copy)
                    break;
                warning = copy.gameObject.AddComponent<DoorwayWarning>();
                warning.settingsFile = file;
                warning.versions = stamp;
                if (stamp != null)
                    warning.AddCheckbox(body);
                warning.TakeMenuInput(summer);
                break;
            }
            if (!warning)
                Debug.LogWarning("[Garage Doorway] Could not locate the MSCLoader dialog. Using its standard controls.");
            return warning;
        }

        private static Transform FindBox(Transform child)
        {
            foreach (MonoBehaviour component in child.GetComponentsInParent<MonoBehaviour>())
                if (component && component.GetType().FullName == "MSCLoader.MessageBoxHelper")
                    return component.transform;
            return null;
        }

        private void AddCheckbox(Text body)
        {
            GameObject row = new GameObject("Don't show again", typeof(RectTransform), typeof(LayoutElement), typeof(Text));
            row.GetComponent<LayoutElement>().preferredHeight = 28f;
            Text label = row.GetComponent<Text>();
            label.font = body.font;
            label.fontSize = body.fontSize;
            label.alignment = TextAnchor.MiddleCenter;
            label.text = "      Don't show again";
            dismiss = row.AddComponent<Toggle>();
            dismiss.targetGraphic = label;
            Image square = new GameObject("Box", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            square.rectTransform.SetParent(row.transform, false);
            square.rectTransform.sizeDelta = new Vector2(16f, 16f);
            square.rectTransform.anchoredPosition = new Vector2(-60f, 0f);
            Image fill = new GameObject("Fill", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            fill.rectTransform.SetParent(square.transform, false);
            fill.rectTransform.sizeDelta = new Vector2(12f, 12f);
            fill.color = new Color32(15, 66, 84, 255);
            Image mark = new GameObject("Check", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            mark.rectTransform.SetParent(square.transform, false);
            mark.rectTransform.sizeDelta = new Vector2(10f, 10f);
            mark.color = Color.cyan;
            dismiss.graphic = mark;
            dismiss.isOn = false;
            OnTransformParentChanged();
        }

        private void OnTransformParentChanged()
        {
            if (!dismiss || !transform.parent)
                return;
            Transform buttons = transform.parent;
            dismiss.transform.SetParent(buttons.parent, false);
            dismiss.transform.SetSiblingIndex(buttons.GetSiblingIndex());
        }

        private void TakeMenuInput(bool summer)
        {
            // The game's Update Cursor FSM handles mouse look and cursor ownership.
            FsmBool inMenu = FsmVariables.GlobalVariables.FindFsmBool("PlayerInMenu");
            GameObject options = GameObject.Find(summer ? "/Systems/Options" : "/Systems/OptionsDB");
            PlayMakerFSM open = options ? options.GetPlayMaker("Open Menu") : null;
            FsmState wait = open ? open.Fsm.GetState("Get key") : null;
            if (inMenu == null || inMenu.Value || wait == null || open.ActiveStateName != wait.Name)
                return;
            foreach (FsmStateAction action in wait.Actions)
            {
                GetKeyDown key = action as GetKeyDown;
                if (key == null || key.key != KeyCode.Escape)
                    continue;
                escape = key;
                escape.key = KeyCode.None;
                menu = inMenu;
                menu.Value = true;
                return;
            }
        }

        private void Confirm()
        {
            ReleaseInput();
            if (!dismiss || !dismiss.isOn)
                return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(settingsFile));
                File.WriteAllText(settingsFile, versions);
            }
            catch (Exception error)
            {
                Debug.LogWarning("[Garage Doorway] Could not save the warning preference. " + error.Message);
            }
        }

        internal void Close()
        {
            ReleaseInput();
            Transform box = FindBox(transform);
            if (box)
                Destroy(box.gameObject);
        }

        private void OnDestroy()
        {
            ReleaseInput();
        }

        private void ReleaseInput()
        {
            if (escape != null && escape.key == KeyCode.None)
                escape.key = KeyCode.Escape;
            escape = null;
            if (menu != null)
                menu.Value = false;
            menu = null;
        }
    }
}
