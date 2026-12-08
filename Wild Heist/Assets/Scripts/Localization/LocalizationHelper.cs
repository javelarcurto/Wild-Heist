using System;
using System.Collections.Generic;
using UnityEngine.Localization.Settings;

namespace WildHeist.Localization
{
    public static class LocalizationHelper
    {
        public const string UIGeneralTable = "UI_General";
        public const string DialoguesTable = "Dialogues";

        private static readonly Dictionary<string, string> InteractionPromptToKey = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "Pick up", "INTERACT_PICKUP" },
            { "Activate", "INTERACT_ACTIVATE" },
            { "Talk", "INTERACT_TALK" },
            { "Hack", "INTERACT_HACK" },
            { "Free", "INTERACT_FREE" },
            { "Pull alarm", "INTERACT_PULL_ALARM" },
            { "Enter Password", "INTERACT_ENTER_PASSWORD" },
            { "Hide", "INTERACT_HIDE" },
            { "Shine", "INTERACT_SHINE" },
            { "Release", "INTERACT_RELEASE" },
            { "Too heavy", "INTERACT_TOO_HEAVY" },
            { "Drag", "INTERACT_DRAG" },
            { "Cancel carry", "INTERACT_CANCEL_CARRY" },
            { "Join carry", "INTERACT_JOIN_CARRY" },
            { "Carry together", "INTERACT_CARRY_TOGETHER" },
            { "Segure para escapar", "INTERACT_HOLD_TO_ESCAPE" },
            { "Hold to escape", "INTERACT_HOLD_TO_ESCAPE" },
            { "Desactive SoundBox", "INTERACT_DISABLE_SOUNDBOX" },
            { "Disable SoundBox", "INTERACT_DISABLE_SOUNDBOX" },
            { "Remove disguise", "INTERACT_REMOVE_DISGUISE" },
            { "He's pissed", "INTERACT_NPC_PISSED" },
            { "Drink", "INTERACT_DRINK" },
            { "Steal Disguise", "INTERACT_STEAL_DISGUISE" },
            { "Equip Disguise", "INTERACT_EQUIP_DISGUISE" },
            { "Pick up disguise", "INTERACT_PICKUP_DISGUISE" },
            { "Pick", "INTERACT_PICK" },
            { "Grab baseball bat", "INTERACT_GRAB_BASEBALL_BAT" },
            { "Pick up Rope", "INTERACT_PICKUP_ROPE" },
            { "Pickup Skies", "INTERACT_PICKUP_SKIES" },
            { "Pick up Skies", "INTERACT_PICKUP_SKIES" },
            { "First Floor", "INTERACT_FIRST_FLOOR" },
            { "Second Floor", "INTERACT_SECOND_FLOOR" },
            { "Third Floor", "INTERACT_THIRD_FLOOR" },
            { "Call Elevator", "INTERACT_CALL_ELEVATOR" },
            { "Open", "INTERACT_OPEN" },
            { "Lockpick", "INTERACT_LOCKPICK" },
            { "Carry Explosive", "INTERACT_CARRY_EXPLOSIVE" },
            { "Detonate", "INTERACT_DETONATE" },
            { "Spill water", "INTERACT_SPILL_WATER" },
            { "Carry", "INTERACT_CARRY" },
            { "Carry Object (Jaguar cannot pick up shiny objects)", "INTERACT_CARRY_SHINY_RESTRICTED" },
            { "Start Heist", "INTERACT_START_HEIST" },
            { "Pegar Caixa", "INTERACT_PICKUP_BOX" },
            { "Digitar codigo ou abrir porta", "INTERACT_ENTER_CODE_OR_OPEN" }
        };

        private static readonly Dictionary<string, string> DialogueTextToKey = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            // Constants & Speaker Names
            { "Guard", "DLG_NPC_GUARD" },
            { "Locked", "DLG_LOCKED" },
            { "Say nothing", "DLG_SILENCE" },
            { "That's it. You're coming with me.", "DLG_BREAK_COMING_WITH_ME" },
            { "I'm done talking.", "DLG_SILENCE_DONE_TALKING" },
            { "Suit yourself.", "DLG_SILENCE_SUIT_YOURSELF" },
            { "Don't bother me again.", "DLG_SILENCE_DONT_BOTHER" },
            { "I'm calling someone", "DLG_BREAK_CALLING_SOMEONE" },

            // Greetings
            { "Hello man", "DLG_GREET_HELLO_MAN" },
            { "Just enjoying my break.", "DLG_GREET_ENJOYING_BREAK" },
            { "What a lovely musem", "DLG_GREET_LOVELY_MUSEUM" },
            { "You lost?", "DLG_GREET_YOU_LOST" },
            { "Can I help?", "DLG_GREET_CAN_I_HELP" },

            // Stall Parrot Lines
            { "Just a moment.", "DLG_STALL_P_JUST_A_MOMENT" },
            { "Where is the washroom?", "DLG_STALL_P_WASHROOM" },
            { "One more question.", "DLG_STALL_P_ONE_MORE_Q" },
            { "Could you wait here?", "DLG_STALL_P_WAIT_HERE" },
            { "Hold on\u2014", "DLG_STALL_P_HOLD_ON" },
            { "Just checking something.", "DLG_STALL_P_CHECKING" },
            { "Hey!", "DLG_STALL_P_HEY" },
            { "Do you mind?", "DLG_STALL_P_DO_YOU_MIND" },
            { "What are you doing?", "DLG_STALL_P_WHAT_DOING" },
            { "Do you like the exibit?", "DLG_STALL_P_LIKE_EXHIBIT" },

            // Stall Guard Replies
            { "Make it quick.", "DLG_STALL_G_MAKE_IT_QUICK" },
            { "Down the hall. Don't wander.", "DLG_STALL_G_DOWN_HALL" },
            { "You're pushing it.", "DLG_STALL_G_PUSHING_IT" },
            { "Make it the last thing.", "DLG_STALL_G_LAST_THING" },
            { "Waste my time again and you're done.", "DLG_STALL_G_WASTE_TIME" },
            { "One more word and I drag you in.", "DLG_STALL_G_DRAG_YOU_IN" },
            { "Left of the science room.", "DLG_STALL_G_LEFT_SCIENCE" },
            { "I have work to do.", "DLG_STALL_G_WORK_TO_DO" },
            { "Watching the exibit", "DLG_STALL_G_WATCHING_EXHIBIT" },
            { "This is my favorite one", "DLG_STALL_G_FAVORITE_ONE" },
            { "I have to see the next room soon.", "DLG_STALL_G_NEXT_ROOM" },
            { "Hello", "DLG_STALL_G_HELLO" },

            // Special Options & Replies
            { "What's the garage password?", "DLG_SPEC_GARAGE_PW_P" },
            { "It's 5587 for the two panels", "DLG_SPEC_GARAGE_PW_G" },
            { "Where are we keeping the Ostro Stone?", "DLG_SPEC_OSTRO_LOC_P" },
            { "Archives, close to the glass dome.", "DLG_SPEC_OSTRO_LOC_G" },
            { "What's today's password?", "DLG_SPEC_TODAY_PW_P" },
            { "For the hall? 1234", "DLG_SPEC_TODAY_PW_G" },
            { "Enjoying my break", "DLG_SPEC_ENJOYING_BREAK_G" },
            { "Have you seen the Ostro Stone?", "DLG_SPEC_SEEN_OSTRO_P" },
            { "I think it's on the first floor.", "DLG_SPEC_SEEN_OSTRO_G" },
            { "Have you seen the Crown?", "DLG_SPEC_SEEN_CROWN_P" },
            { "It's on the second floor.", "DLG_SPEC_SEEN_CROWN_G" },
            { "Security chief. Keep this corridor clear.", "DLG_SPEC_SEC_CHIEF_P" },
            { "Yes, sir. I'll change my round.", "DLG_SPEC_SEC_CHIEF_G" },
            { "A word about this post.", "DLG_SPEC_WORD_POST_P" },

            // Branching Tree
            { "Sir? What do you need from this post?", "DLG_TREE_SEC_ENTRY_G" },
            { "Clear this wing for ten minutes.", "DLG_TREE_SEC_CLEAR_WING_P" },
            { "Take your break early.", "DLG_TREE_SEC_TAKE_BREAK_P" },
            { "Report anything unusual to me only.", "DLG_TREE_SEC_REPORT_P" },
            { "Never mind. Carry on.", "DLG_TREE_SEC_NEVER_MIND_P" },
            { "Understood. This corridor is yours.", "DLG_TREE_SEC_UNDERSTOOD_G" },
            { "Yes, sir.", "DLG_TREE_SEC_YES_SIR_G" }
        };

        public static string GetUI(string key, string fallback = null)
        {
            return Get(UIGeneralTable, key, fallback);
        }

        public static string FormatUI(string key, string fallbackFormat, params object[] args)
        {
            return Format(UIGeneralTable, key, fallbackFormat, args);
        }

        public static string Format(string tableName, string key, string fallbackFormat, params object[] args)
        {
            string template = Get(tableName, key, fallbackFormat);
            if (args == null || args.Length == 0 || string.IsNullOrEmpty(template))
                return template;

            try
            {
                return string.Format(template, args);
            }
            catch (FormatException)
            {
                return fallbackFormat != null ? string.Format(fallbackFormat, args) : template;
            }
        }

        public static string Get(string tableName, string key, string fallback = null)
        {
            if (string.IsNullOrEmpty(tableName) || string.IsNullOrEmpty(key))
                return fallback ?? string.Empty;

            if (!LocalizationSettings.InitializationOperation.IsDone)
                return fallback ?? key;

            string result = LocalizationSettings.StringDatabase.GetLocalizedString(tableName, key);
            if (string.IsNullOrEmpty(result) || result.StartsWith("No translation found", StringComparison.Ordinal))
                return fallback ?? key;

            return result;
        }

        public static string GetCharacterName(string rawName)
        {
            if (string.IsNullOrWhiteSpace(rawName))
                return string.Empty;

            string upper = rawName.Trim().ToUpperInvariant();
            switch (upper)
            {
                case "JAGUAR":
                case "ON\u00C7A":
                case "ONCA":
                    return GetUI("CHAR_JAGUAR", "JAGUAR");
                case "ANTEATER":
                case "TAMANDU\u00C1":
                case "TAMANDUA":
                    return GetUI("CHAR_ANTEATER", "ANTEATER");
                case "PARROT":
                case "PAPAGAIO":
                    return GetUI("CHAR_PARROT", "PARROT");
                case "OPOSSUM":
                case "CU\u00CDCA":
                case "CUICA":
                    return GetUI("CHAR_OPOSSUM", "OPOSSUM");
                default:
                    return upper;
            }
        }

        public static string LocalizeInteractionPrompt(string rawPrompt)
        {
            if (string.IsNullOrWhiteSpace(rawPrompt))
                return rawPrompt ?? string.Empty;

            if (InteractionPromptToKey.TryGetValue(rawPrompt.Trim(), out string key))
                return GetUI(key, rawPrompt);

            return rawPrompt;
        }

        public static string GetDialogueKey(string rawText)
        {
            if (string.IsNullOrEmpty(rawText))
                return string.Empty;

            if (DialogueTextToKey.TryGetValue(rawText, out string key))
                return key;

            return rawText;
        }

        public static string GetDialogue(string keyOrText)
        {
            if (string.IsNullOrEmpty(keyOrText))
                return string.Empty;

            if (keyOrText == "...")
                return "...";

            string key = GetDialogueKey(keyOrText);
            return Get(DialoguesTable, key, keyOrText);
        }
    }
}