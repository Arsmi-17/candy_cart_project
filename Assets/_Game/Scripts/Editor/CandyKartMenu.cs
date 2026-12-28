using UnityEditor;
using UnityEngine;
using CandyKart.Systems;

namespace CandyKart.EditorTools
{
    /// <summary>Small editor conveniences for working on the game day to day.</summary>
    public static class CandyKartMenu
    {
        [MenuItem("Candy Kart/Open Boot Scene %#b", priority = 0)]
        private static void OpenBootScene()
        {
            if (UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/_Game/Scenes/Boot.unity");
        }

        [MenuItem("Candy Kart/Open Game Scene %#g", priority = 1)]
        private static void OpenGameScene()
        {
            if (UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/_Game/Scenes/Game.unity");
        }

        [MenuItem("Candy Kart/Save Data/Reveal Save File", priority = 20)]
        private static void RevealSaveFile()
        {
            EditorUtility.RevealInFinder(Application.persistentDataPath);
        }

        [MenuItem("Candy Kart/Save Data/Delete Save", priority = 21)]
        private static void DeleteSave()
        {
            if (!EditorUtility.DisplayDialog(
                    "Delete save?",
                    "This wipes the best score, the coin balance and the owned karts. It cannot be undone.",
                    "Delete", "Cancel")) return;

            SaveSystem.DeleteAll();
            Debug.Log("[Candy Kart] Save data deleted.");
        }

        [MenuItem("Candy Kart/Save Data/Print Profile", priority = 22)]
        private static void PrintProfile()
        {
            PlayerProfile profile = SaveSystem.Profile;
            Debug.Log($"[Candy Kart] Best {profile.BestScore} | streak {profile.BestStreak} | " +
                      $"coins {profile.Coins} | runs {profile.RunsPlayed} | gates {profile.TotalGatesCleared}");
        }
    }
}
