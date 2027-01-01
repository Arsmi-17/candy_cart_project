using System;
using System.IO;
using ArsmiGames;
using UnityEngine;

namespace CandyKart.Systems
{
    /// <summary>
    /// Reads and writes the player profile through the Arsmi Games SDK's save module
    /// (<see cref="ArsmiSave"/>), published as <see cref="SaveTarget.PlatformMirror"/>: every write
    /// goes to PlayerPrefs (IndexedDB on WebGL) and is mirrored to the player's Arsmi Games
    /// account, so progress follows them to another device. Reads always come from the local
    /// copy, so no frame ever waits on the network.
    ///
    /// The profile is one JSON value under <see cref="ProfileKey"/>, and the previous good copy
    /// is kept under <see cref="BackupKey"/> so a value that fails to parse falls back instead
    /// of wiping the player. When the platform sends newer values (the player's other device
    /// is ahead, or a guest just signed in) ArsmiSave overwrites the local copy, the profile is
    /// re-read here and <see cref="Reloaded"/> tells the screens to redraw.
    ///
    /// Saves written by older builds (a JSON file under persistentDataPath) are read once and
    /// carried over, so nobody loses progress in the move.
    /// </summary>
    public static class SaveSystem
    {
        /// <summary>The "Save progress" answer this game is published with.</summary>
        public const SaveTarget Target = SaveTarget.PlatformMirror;

        private const string ProfileKey = "candykart.profile";
        /// <summary>The key the profile is saved under, for saves read outside this class.</summary>
        public const string ProfileKeyName = ProfileKey;
        private const string BackupKey = "candykart.profile.bak";
        /// <summary>The key of the previous good copy, for saves read outside this class.</summary>
        public const string BackupKeyName = BackupKey;

        private const string LegacyFileName = "candykart.profile.json";
        private const string LegacyBackupSuffix = ".bak";

        private static PlayerProfile _profile;
        private static ArsmiSave _store;
        private static GameHubBridge _listeningTo;   // bridge whose OnDataChanged we hear
        private static bool _mirroring;              // ArsmiSave switched to PlatformMirror

        /// <summary>
        /// Raised when the store replaced the profile from outside the game (only in the
        /// platform-mirror mode). Anything showing a saved value should re-read it.
        /// </summary>
        public static event Action Reloaded;

        /// <summary>The live profile. Loads on first touch.</summary>
        public static PlayerProfile Profile
        {
            get
            {
                if (_profile == null) Load();
                else HookMirror();
                return _profile;
            }
        }

        /// <summary>
        /// The SDK save module. In play mode this is the scene's ArsmiSave, or one made here and
        /// kept across scene loads; in the editor (tools that read or reset the save) a hidden,
        /// throwaway one, since ArsmiSave reads and writes PlayerPrefs without needing to be live.
        /// </summary>
        private static ArsmiSave Store
        {
            get
            {
                if (_store != null) { HookMirror(); return _store; }
                _store = ArsmiSave.Instance;
                if (_store == null)
                {
                    var go = new GameObject("Arsmi Save");
                    if (Application.isPlaying) UnityEngine.Object.DontDestroyOnLoad(go);
                    else go.hideFlags = HideFlags.HideAndDontSave;
                    _store = go.AddComponent<ArsmiSave>();
                }
                // Local until the player's cloud save has arrived: the SDK drops mirror writes made
                // before then, so mirroring from the first frame would silently lose them.
                _store.Configure(SaveTarget.LocalOnly);
                _store.OnExternalChange -= OnExternalChange;
                _store.OnExternalChange += OnExternalChange;
                _store.OnError -= OnStoreError;
                _store.OnError += OnStoreError;
                HookMirror();
                return _store;
            }
        }

        /// <summary>
        /// Starts the platform mirror once it can work. The GameHubBridge lives in the boot scene and
        /// may not exist the first time the save is touched, and the player's cloud save arrives a
        /// little after that; writes are kept local until <see cref="GameHubBridge.DataReady"/>.
        /// </summary>
        private static void HookMirror()
        {
            if (_mirroring || _store == null || Target != SaveTarget.PlatformMirror) return;
            GameHubBridge hub = GameHubBridge.Instance;
            if (hub == null) return;

            if (_listeningTo != hub)
            {
                _listeningTo = hub;
                hub.OnDataChanged += OnPlatformData;
            }
            if (hub.DataReady) OnPlatformData();
        }

        /// <summary>
        /// The player's cloud save has arrived. ArsmiSave adopts it (the account wins, so another
        /// device or a merged guest session is never rolled back). If the account has no Candy
        /// Karts progress yet, the progress already on this device is uploaded instead.
        /// </summary>
        private static void OnPlatformData()
        {
            if (_mirroring || _store == null) return;
            GameHubBridge hub = GameHubBridge.Instance;
            if (hub == null || !hub.DataReady) return;

            _mirroring = true;
            bool accountHasProfile = Parse(hub.GetItem(ProfileKey, "")) != null;
            _store.Configure(SaveTarget.PlatformMirror);   // adopts the account's values -> OnExternalChange

            if (!accountHasProfile)
            {
                if (_profile == null) Load();
                Save();
                Flush();
            }
        }

        /// <summary>
        /// Pushes pending writes to the platform now instead of after the SDK's ~1 s batch.
        /// Called at the moments a tab is likely to close: a run ending, the app pausing, quitting.
        /// </summary>
        public static void Flush()
        {
            if (_store != null && _mirroring) _store.Flush();
        }

        public static void Load()
        {
            _profile = Parse(Store.GetString(ProfileKey, null))
                       ?? Parse(Store.GetString(BackupKey, null))
                       ?? MigrateLegacyFile()
                       ?? new PlayerProfile();
            _profile.Sanitise();
        }

        public static void Save()
        {
            if (_profile == null) return;
            _profile.Sanitise();

            try
            {
                string json = JsonUtility.ToJson(_profile);
                ArsmiSave store = Store;

                // Keep the last value that parsed as the backup, then write the new one.
                string previous = store.GetString(ProfileKey, null);
                if (Parse(previous) != null) store.SetString(BackupKey, previous);
                store.SetString(ProfileKey, json);   // ArsmiSave writes through PlayerPrefs.Save()
            }
            catch (Exception e)
            {
                Debug.LogError($"[SaveSystem] Could not write the profile: {e.Message}");
            }
        }

        /// <summary>Wipes the save. Used by the editor tool and by a "reset progress" option.</summary>
        public static void DeleteAll()
        {
            ArsmiSave store = Store;
            store.SetString(ProfileKey, "");
            store.SetString(BackupKey, "");
            DeleteLegacyFiles();
            _profile = new PlayerProfile();
            _profile.Sanitise();
        }

        private static void OnExternalChange()
        {
            if (_profile == null) return;   // nothing loaded yet; the first read will see it
            Load();
            Reloaded?.Invoke();
        }

        private static void OnStoreError(string message) =>
            Debug.LogWarning($"[SaveSystem] Save store: {message}");

        /// <summary>
        /// A stored profile, migrated and repaired the way <see cref="Load"/> does it; null when the
        /// value is empty or unreadable.
        /// </summary>
        public static PlayerProfile ParseProfile(string json)
        {
            PlayerProfile profile = Parse(json);
            profile?.Sanitise();
            return profile;
        }

        private static PlayerProfile Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                return JsonUtility.FromJson<PlayerProfile>(json);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[SaveSystem] Ignoring an unreadable profile: {e.Message}");
                return null;
            }
        }

        // --- saves from before the SDK save module ---------------------------------------------

        private static string LegacyPath => Path.Combine(Application.persistentDataPath, LegacyFileName);

        /// <summary>
        /// Reads a profile an older build wrote to disk and stores it through ArsmiSave, once.
        /// The file is left where it is; once the key exists it is never read again.
        /// </summary>
        private static PlayerProfile MigrateLegacyFile()
        {
            PlayerProfile old = ReadLegacy(LegacyPath) ?? ReadLegacy(LegacyPath + LegacyBackupSuffix);
            if (old == null) return null;

            old.Sanitise();
            Store.SetString(ProfileKey, JsonUtility.ToJson(old));
            Debug.Log("[SaveSystem] Carried an older save file over to the Arsmi save module.");
            return old;
        }

        private static PlayerProfile ReadLegacy(string path)
        {
            try
            {
                return File.Exists(path) ? Parse(File.ReadAllText(path)) : null;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[SaveSystem] Ignoring unreadable save at {path}: {e.Message}");
                return null;
            }
        }

        private static void DeleteLegacyFiles()
        {
            try
            {
                if (File.Exists(LegacyPath)) File.Delete(LegacyPath);
                if (File.Exists(LegacyPath + LegacyBackupSuffix)) File.Delete(LegacyPath + LegacyBackupSuffix);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[SaveSystem] Could not delete the old save file: {e.Message}");
            }
        }

        /// <summary>Forgets the cached profile and store between play sessions (domain reload off).</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _profile = null;
            _store = null;
            if (_listeningTo != null) _listeningTo.OnDataChanged -= OnPlatformData;
            _listeningTo = null;
            _mirroring = false;
            Reloaded = null;
        }
    }
}
