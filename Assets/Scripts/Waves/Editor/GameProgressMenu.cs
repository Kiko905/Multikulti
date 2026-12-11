using UnityEditor;
using UnityEngine;

namespace Multikulti.Waves.EditorTools
{
    /// <summary>Editor menu for the saved game (SCRUM-85).</summary>
    static class GameProgressMenu
    {
        const string KeepPath = "Multikulti/Save/Keep progress in Editor";

        /// <summary>When checked, Play continues the saved game like a build does; off by default, so Play starts at wave 1.</summary>
        [MenuItem(KeepPath)]
        static void ToggleKeep()
        {
            var keep = !GameProgress.IsEnabled;
            EditorPrefs.SetBool(GameProgress.EditorPrefKey, keep);
            Debug.Log(keep
                ? "Game progress: kept in the Editor, the next Play continues the saved game."
                : "Game progress: not kept in the Editor, every Play starts at wave 1.");
        }

        [MenuItem(KeepPath, true)]
        static bool ToggleKeepValidate()
        {
            Menu.SetChecked(KeepPath, GameProgress.IsEnabled);
            return true;
        }

        /// <summary>New game: deletes the saved progress and the saved wave.</summary>
        [MenuItem("Multikulti/Save/Delete saved game")]
        static void DeleteSavedGame() => GameProgress.DeleteSavedGame();

        [MenuItem("Multikulti/Save/Open save folder")]
        static void OpenFolder() => EditorUtility.RevealInFinder(Application.persistentDataPath);
    }
}
