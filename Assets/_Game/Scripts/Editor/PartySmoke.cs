using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using CandyKart.Core;
using CandyKart.Gameplay;

namespace CandyKart.EditorTools
{
    /// <summary>Batch scene smoke for the shared gate verdict and solo scene restoration.</summary>
    [InitializeOnLoad]
    public static class PartySmoke
    {
        private const string RunningKey = "CandyKart.PartySmoke.Running";
        private static PartyRace _party;
        private static double _started;
        private static bool _geometryLogged;

        static PartySmoke()
        {
            if (!SessionState.GetBool(RunningKey, false)) return;
            _started = EditorApplication.timeSinceStartup;
            EditorApplication.update += Tick;
        }

        public static void Run()
        {
            SessionState.SetBool(RunningKey, true);
            EditorSceneManager.OpenScene("Assets/_Game/Scenes/Boot.unity");
            EditorApplication.isPlaying = true;
        }

        private static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup - _started > 45) throw new Exception("Party smoke timed out.");
                if (!EditorApplication.isPlaying || GameManager.Instance == null || GameManager.Instance.State != GameState.Menu) return;
                if (_party == null)
                {
                    GameHubBridge bridge = GameHubBridge.Instance;
                    if (bridge == null) throw new Exception("Boot did not create the GameHub bridge.");
                    bridge.OnGameHubPocketPlayerJoined("{\"playerSlot\":1}");
                    bridge.OnGameHubPocketPlayerJoined("{\"playerSlot\":2}");
                    bridge.OnGameHubPocketPlayerJoined("{\"playerSlot\":3}");
                    bridge.OnGameHubPocketPlayerJoined("{\"playerSlot\":4}");
                    bridge.OnGameHubPocketInput("{\"playerSlot\":1,\"input\":{\"control\":\"party\",\"pressed\":true}}");
                    _party = PartyRace.Active;
                    if (_party == null || _party.PlayerCount != 4) throw new Exception("Pocket input did not start a four-seat Party.");
                    return;
                }
                GateRowSpawner rows = UnityEngine.Object.FindFirstObjectByType<GateRowSpawner>();
                GateRow row = rows != null ? rows.CurrentPrompt : null;
                if (row == null) return;
                if (!_geometryLogged)
                {
                    _geometryLogged = true;
                    for (int seat = 1; seat <= 4; seat++)
                    {
                        GameObject kartObject = GameObject.Find($"Party Kart P{seat}");
                        Camera view = GameObject.Find($"Party Camera P{seat}")?.GetComponent<Camera>();
                        AssertKartVisible(kartObject, view);
                    }
                }
                KartController p1 = GameObject.Find("Party Kart P1")?.GetComponent<KartController>();
                KartController p2 = GameObject.Find("Party Kart P2")?.GetComponent<KartController>();
                KartController p3 = GameObject.Find("Party Kart P3")?.GetComponent<KartController>();
                KartController p4 = GameObject.Find("Party Kart P4")?.GetComponent<KartController>();
                if (p1 == null || p2 == null || p3 == null || p4 == null) throw new Exception("Party karts were not created.");
                int passLane = -1;
                int failLane = -1;
                for (int lane = 0; lane < GameManager.Instance.Config.LaneCount; lane++)
                {
                    if (row.IsCorrectLane(lane)) passLane = lane;
                    else failLane = lane;
                }
                for (int i = 0; i < 4; i++)
                {
                    p1.Steer(Math.Sign(passLane - p1.CurrentLane));
                    p2.Steer(Math.Sign(failLane - p2.CurrentLane));
                    p3.Steer(Math.Sign(failLane - p3.CurrentLane));
                    p4.Steer(Math.Sign(failLane - p4.CurrentLane));
                }
                if (!row.IsCorrectLane(p1.CurrentLane) || row.IsCorrectLane(p2.CurrentLane) || row.IsCorrectLane(p3.CurrentLane) || row.IsCorrectLane(p4.CurrentLane))
                    throw new Exception("Could not arrange passing and failing lanes.");
                _party.JudgeRow(row);
                if (!_party.IsOver || _party.WinnerSlot != 1) throw new Exception("Last kart standing did not win.");
                GameHubBridge.Instance.OnGameHubPocketInput("{\"playerSlot\":1,\"input\":{\"control\":\"again\",\"pressed\":true}}");
                if (!_party.IsRunning || !_party.IsSeatAlive(4)) throw new Exception("Pocket replay did not reset all karts.");
                GameHubBridge.Instance.OnGameHubPocketPlayerLeft("{\"playerSlot\":1}");
                AssertView(3, "Party Camera P2", 1f / 3f);
                GameHubBridge.Instance.OnGameHubPocketPlayerLeft("{\"playerSlot\":1}");
                AssertView(2, "Party Camera P3", .5f);
                GameHubBridge.Instance.OnGameHubPocketPlayerLeft("{\"playerSlot\":1}");
                AssertView(1, "Party Camera P4", 1f);
                if (!_party.IsOver || _party.WinnerSlot != 1) throw new Exception("Leaving phones did not end with the last kart standing.");
                GameHubBridge.Instance.OnGameHubPocketInput("{\"playerSlot\":1,\"input\":{\"control\":\"home\",\"pressed\":true}}");
                if (!GameManager.Instance.enabled) throw new Exception("Solo manager was not restored.");
                Debug.Log("[party-smoke] PASS: four visible kart bodies, shared gate, winner, replay, 3/2/1 visible views, solo restore");
                Finish(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                Finish(1);
            }
        }

        private static void AssertView(int players, string cameraName, float expectedWidth)
        {
            Camera camera = GameObject.Find(cameraName)?.GetComponent<Camera>();
            if (_party.PlayerCount != players || camera == null || Math.Abs(camera.rect.width - expectedWidth) > .01f)
                throw new Exception($"Party did not reflow to {players} view(s).");
            AssertKartVisible(GameObject.Find(cameraName.Replace("Camera", "Kart")), camera);
        }

        private static void AssertKartVisible(GameObject kart, Camera camera)
        {
            if (kart == null || camera == null) throw new Exception("Party kart or camera is missing.");
            Vector3 viewport = camera.WorldToViewportPoint(kart.transform.position);
            Plane[] planes = GeometryUtility.CalculateFrustumPlanes(camera);
            bool bodyArtVisible = false;
            foreach (SpriteRenderer sprite in kart.GetComponentsInChildren<SpriteRenderer>(true))
                if (sprite.name == "Art" && sprite.enabled && sprite.sprite != null && sprite.color.a > .1f &&
                    sprite.gameObject.activeInHierarchy &&
                    (camera.cullingMask & (1 << sprite.gameObject.layer)) != 0 &&
                    GeometryUtility.TestPlanesAABB(planes, sprite.bounds)) bodyArtVisible = true;
            if (viewport.z <= 0 || viewport.y < .02f || viewport.y > .98f || !bodyArtVisible)
                throw new Exception($"{kart.name} body art is invisible: viewport={viewport}, fov={camera.fieldOfView}.");
        }

        private static void Finish(int code)
        {
            EditorApplication.update -= Tick;
            SessionState.SetBool(RunningKey, false);
            EditorApplication.Exit(code);
        }
    }
}
