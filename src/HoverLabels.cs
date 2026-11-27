using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace InterfaceTweaks
{
    // Shows a glyph's label only while the mouse is over the glyph or its label, or while the
    // label is being edited. A glyph in a combined number shows the labels of the whole number.
    // Labels are hidden with a CanvasGroup's alpha, so they still take clicks and edits, and other
    // tweaks and mods that hide labels by disabling their text are left alone. While the game
    // hides translations itself, this does nothing.
    internal static class HoverLabels
    {
        private static readonly Dictionary<TMP_InputField, CanvasGroup> groups = new Dictionary<TMP_InputField, CanvasGroup>();
        private static readonly HashSet<AlienCharacter> shown = new HashSet<AlienCharacter>();
        // Some label may be hidden.
        private static bool applied;
        private static bool loggedError;

        // Whether labels show only on hover now.
        internal static bool Active() =>
            Plugin.HoverLabels.Value && Global.globalData != null && !Global.globalData.hidetranslation && !Global.hideUi;

        internal static void UpdatePostfix(Draw d)
        {
            try
            {
                Tick(d);
            }
            catch (Exception e)
            {
                if (!loggedError)
                {
                    Plugin.Log.LogError($"Hover labels failed: {e}");
                    loggedError = true;
                }
            }
        }

        private static void Tick(Draw d)
        {
            var slots = d?.alien_slots;
            if (slots == null)
            {
                return;
            }
            if (!Active())
            {
                if (applied)
                {
                    foreach (var g in groups.Values)
                    {
                        if (g != null)
                        {
                            g.alpha = 1f;
                        }
                    }
                    applied = false;
                }
                return;
            }
            applied = true;
            FindShown(slots);
            foreach (var ac in slots)
            {
                var field = ac?.txt;
                if (field != null && field.gameObject.activeInHierarchy)
                {
                    SetVisible(field, shown.Contains(ac));
                }
            }
        }

        private static void FindShown(AlienCharacter[,] slots)
        {
            shown.Clear();
            foreach (var ac in slots)
            {
                if (ac?.txt != null && NumberLabels.InUse(ac.txt))
                {
                    Add(ac);
                }
            }
            // A note image shows no hovered label.
            var cam = Camera.main;
            if (cam == null || NoteImage.Capturing)
            {
                return;
            }
            Vector2 mouse = Input.mousePosition;
            AlienCharacter over = null;
            if (Physics.Raycast(cam.ScreenPointToRay(mouse), out var hit))
            {
                over = hit.transform.GetComponentInParent<AlienCharacter>();
            }
            if (over == null)
            {
                foreach (var ac in slots)
                {
                    if (ac?.txt != null && ac.txt.gameObject.activeInHierarchy && ac.gameObject.activeInHierarchy && NumberLabels.Over(ac, mouse))
                    {
                        over = ac;
                        break;
                    }
                }
            }
            if (over != null)
            {
                Add(over);
            }
        }

        private static void Add(AlienCharacter ac)
        {
            var cells = NumberLabels.CellsOf(ac);
            if (cells == null)
            {
                shown.Add(ac);
            }
            else
            {
                shown.UnionWith(cells);
            }
        }

        private static void SetVisible(TMP_InputField field, bool visible)
        {
            if (!groups.TryGetValue(field, out var g) || g == null)
            {
                if (visible)
                {
                    return;
                }
                g = field.GetComponent<CanvasGroup>();
                if (g == null)
                {
                    g = field.gameObject.AddComponent<CanvasGroup>();
                }
                groups[field] = g;
            }
            var alpha = visible ? 1f : 0f;
            if (g.alpha != alpha)
            {
                g.alpha = alpha;
            }
        }
    }
}
