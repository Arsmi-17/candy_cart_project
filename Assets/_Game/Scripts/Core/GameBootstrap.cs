using UnityEngine;
using UnityEngine.SceneManagement;
using CandyKart.Systems;

namespace CandyKart.Core
{
    /// <summary>
    /// First thing that runs. It applies the platform settings a mobile game needs,
    /// warms the save file so no later frame pays for the first disk read, and then
    /// hands over to the game scene.
    ///
    /// Keeping this in its own scene means the game scene can be opened and played
    /// directly in the editor without a half-initialised singleton getting in the way.
    /// </summary>
    public sealed class GameBootstrap : MonoBehaviour
    {
        [Header("Platform")]
        [Tooltip("Frame rate the game asks the device for. 60 keeps the reaction window honest.")]
        [SerializeField] private int targetFrameRate = 60;

        [Tooltip("VSync count. 0 lets targetFrameRate do the limiting on mobile.")]
        [SerializeField, Range(0, 2)] private int vSyncCount = 0;

        [Tooltip("Keeps the screen awake during a run, which phones otherwise dim.")]
        [SerializeField] private bool preventScreenDimming = true;

        [Header("Flow")]
        [Tooltip("Scene loaded once the boot work is done.")]
        [SerializeField] private string nextScene = SceneNames.Game;

        [Tooltip("Load the next scene automatically. Switch off to inspect the boot scene.")]
        [SerializeField] private bool loadNextSceneOnStart = true;

        private void Awake()
        {
            DontDestroyOnLoad(gameObject);

            QualitySettings.vSyncCount = vSyncCount;
            Application.targetFrameRate = targetFrameRate;

            if (preventScreenDimming) Screen.sleepTimeout = SleepTimeout.NeverSleep;

            // Touching the profile here forces the read off disk before gameplay starts.
            SaveSystem.Load();
        }

        private void Start()
        {
            if (!loadNextSceneOnStart) return;

            if (SceneManager.GetActiveScene().name == nextScene) return;
            SceneManager.LoadScene(nextScene, LoadSceneMode.Single);
        }

        // Save locally and push the platform mirror now, rather than after the SDK's batch,
        // whenever the tab may be about to go. A browser build gets focus loss, not pause, when
        // the player switches tab.
        private void OnApplicationPause(bool paused)
        {
            if (paused) { SaveSystem.Save(); SaveSystem.Flush(); }
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) { SaveSystem.Save(); SaveSystem.Flush(); }
        }

        private void OnApplicationQuit()
        {
            SaveSystem.Save();
            SaveSystem.Flush();
        }

#if UNITY_EDITOR
        /// <summary>
        /// Clears the static event hub when leaving play mode. Without this, a project
        /// with domain reloading switched off would carry dead delegates into the next
        /// play session and fire callbacks on destroyed objects.
        /// </summary>
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            GameEvents.ResetAll();
        }
#endif
    }
}
