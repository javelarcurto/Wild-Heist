using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace WildHeist.UI
{
    /// <summary>
    /// Maps Input System control paths (e.g. "space", "buttonSouth") to the
    /// keyboard, mouse and Xbox prompt sprites shown in the controls menu.
    /// </summary>
    [CreateAssetMenu(fileName = "InputIconDatabase", menuName = "Wild Heist/UI/Input Icon Database")]
    public sealed class InputIconDatabase : ScriptableObject
    {
        [Serializable]
        private sealed class Entry
        {
            [SerializeField] private string controlPath;
            [SerializeField] private Sprite sprite;

            public string ControlPath => controlPath;
            public Sprite Sprite => sprite;
        }

        [SerializeField] private Entry[] keyboard = Array.Empty<Entry>();
        [SerializeField] private Entry[] mouse = Array.Empty<Entry>();
        [SerializeField] private Entry[] gamepad = Array.Empty<Entry>();

        public bool TryGetIcon(string deviceLayout, string controlPath, out Sprite sprite)
        {
            sprite = null;
            if (string.IsNullOrEmpty(deviceLayout) || string.IsNullOrEmpty(controlPath))
                return false;

            Entry[] entries = null;
            if (InputSystem.IsFirstLayoutBasedOnSecond(deviceLayout, "Gamepad"))
                entries = gamepad;
            else if (InputSystem.IsFirstLayoutBasedOnSecond(deviceLayout, "Keyboard"))
                entries = keyboard;
            else if (InputSystem.IsFirstLayoutBasedOnSecond(deviceLayout, "Mouse"))
                entries = mouse;

            if (entries == null)
                return false;

            foreach (Entry entry in entries)
            {
                if (entry != null && entry.Sprite != null && string.Equals(entry.ControlPath, controlPath, StringComparison.OrdinalIgnoreCase))
                {
                    sprite = entry.Sprite;
                    return true;
                }
            }

            return false;
        }
    }
}
