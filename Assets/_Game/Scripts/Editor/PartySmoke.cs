using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using CandyKart.Core;
using CandyKart.Gameplay;
using CandyKart.Systems;

namespace CandyKart.EditorTools
{
    /// <summary>
    /// Batch scene smoke for the Pocket Party flow (join, garage, countdown, shared gate verdict,
    /// one reward per seat, leave) and solo scene restoration.
    /// </summary>
    [InitializeOnLoad]
    public static class PartySmoke
    {
        private const string RunningKey = "CandyKart.PartySmoke.Running";
        private static PartyRace _party;
        private static double _started;
        private static bool _geometryLogged;
        private static bool _placeMissing;
        private static int _eliminations;
        /// <summary>Frame of PLAY AGAIN; round two waits until the first round's objects are destroyed.</summary>
        private static int _againFrame = -1;
        private static readonly int HelmetColorId = Shader.PropertyToID("_HelmetColor");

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
                if (EditorApplication.timeSinceStartup - _started > 75) throw new Exception("Party smoke timed out.");
                if (!EditorApplication.isPlaying || GameManager.Instance == null || GameManager.Instance.State != GameState.Menu) return;
                if (_againFrame >= 0)
                {
                    if (Time.frameCount > _againFrame + 2) RoundTwo();
                    return;
                }
                if (_party == null)
                {
                    GameHubBridge bridge = GameHubBridge.Instance;
                    if (bridge == null) throw new Exception("Boot did not create the GameHub bridge.");
                    bridge.OnGameHubPocketPlayerJoined("{\"playerSlot\":1}");
                    bridge.OnGameHubPocketPlayerJoined("{\"playerSlot\":2}");
                    bridge.OnGameHubPocketPlayerJoined("{\"playerSlot\":3}");
                    bridge.OnGameHubPocketPlayerJoined("{\"playerSlot\":4}");
                    // Each phone's own save arrives (empty: a new player), so rewards are written.
                    for (int seat = 1; seat <= 4; seat++)
                        bridge.OnGameHubPocketPlayerData("{\"playerSlot\":" + seat + ",\"signedIn\":true,\"data\":{}}");
                    Press(1, "start");
                    if (PartyRace.Active != null) throw new Exception("START with four phones skipped the garage.");
                    ReadyAll(4);
                    _party = PartyRace.Active;
                    if (_party == null || _party.PlayerCount != 4) throw new Exception("Four READY phones did not start a four-seat Party.");
                    if (!_party.IsCountingDown || _party.IsRunning || Math.Abs(_party.CountdownLeft - 3f) > .01f)
                        throw new Exception("Party did not open with a three-second countdown.");
                    _party.SeatEliminated += slot =>
                    {
                        _eliminations++;
                        if (_party.PlaceOf(slot) == 0) _placeMissing = true;
                    };
                    return;
                }
                if (_party.IsCountingDown || !_party.IsRunning) return;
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
                        AssertSeatLook(kartObject, seat);
                        if (Math.Abs(_party.PaneRect(seat).width - .5f) > .01f) throw new Exception($"Seat {seat} pane rect is wrong.");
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
                if (_eliminations != 3 || _placeMissing) throw new Exception("SeatEliminated fired without a decided place.");
                if (_party.PlaceOf(1) != 1 || _party.PlaceOf(2) != 2 || _party.PlaceOf(3) != 2 || _party.PlaceOf(4) != 2)
                    throw new Exception("Party standings are wrong after the shared row.");
                if (_party.Gates(1) != 1 || _party.Gates(2) != 0) throw new Exception("Party gate counts are wrong.");
                // One reward per seat, on that phone's own save: the winner at the finish, the rest when out.
                AssertSaved(1, PartyRewards.For(1, 1), "winner");
                for (int seat = 2; seat <= 4; seat++) AssertSaved(seat, PartyRewards.For(2, 0), "eliminated seat");

                // PLAY AGAIN: back to the garage, everyone readies again, a fresh round counts down.
                Press(1, "again");
                if (PartyRace.Active != null) throw new Exception("PLAY AGAIN did not go back to the garage.");
                _againFrame = Time.frameCount;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                Finish(1);
            }
        }

        private static void RoundTwo()
        {
            try
            {
                // P4's phone goes back to Pocket Console's menu in the garage: the platform keeps its
                // seat, so it is away. The garage stops waiting for it and it sits the race out.
                PartyLobby lobby = PocketConsoleController.Party?.Lobby;
                if (lobby == null) throw new Exception("The party flow is not reachable.");
                Press(4, "back_to_browse");
                if (!lobby.Seat(4).Joined || !lobby.Seat(4).Away || lobby.Count != 3)
                    throw new Exception("back_to_browse did not mark P4 away (its Pocket Console seat stays).");
                ReadyAll(3);
                _party = PartyRace.Active;
                if (_party == null || !_party.IsCountingDown || _party.PlayerCount != 4 || _party.PlaceOf(2) != 0)
                    throw new Exception("Three READY phones did not start the replay with the away seat in place.");
                if (_party.IsSeatAlive(4) || !_party.SatOut(4)) throw new Exception("The away seat was not out from the start.");
                PartyReward roundOne = PartyRewards.For(2, 0);
                AssertSaved(4, roundOne, "away seat (never raced, so no reward)");

                // LEAVE on the away phone adds nothing; reopening the controls brings it back as out.
                Press(4, "leave");
                AssertSaved(4, roundOne, "away seat that pressed LEAVE");
                Press(4, "controller_ready");
                if (lobby.Seat(4).Away || PocketConsoleController.Party.HasLeft(4))
                    throw new Exception("controller_ready did not bring P4 back.");
                if (_party.IsSeatAlive(4) || _party.PlayerCount != 4) throw new Exception("P4 came back into a race it sat out.");
                GameHubBridge.Instance.OnGameHubPocketPlayerLeft("{\"playerSlot\":4}");
                AssertView(3, "Party Camera P2", 1f / 3f);
                GameHubBridge.Instance.OnGameHubPocketPlayerLeft("{\"playerSlot\":1}");
                AssertView(2, "Party Camera P3", .5f);
                GameHubBridge.Instance.OnGameHubPocketPlayerLeft("{\"playerSlot\":1}");
                AssertView(1, "Party Camera P3", 1f);
                if (!_party.IsOver || _party.WinnerSlot != 1) throw new Exception("Leaving phones did not end with the last kart standing.");
                // The last kart standing (first P3, now seat 1) got this round's winner reward, once.
                AssertSaved(1, Add(PartyRewards.For(2, 0), PartyRewards.For(1, 0)), "last kart standing");
                Press(1, "home");
                if (PartyRace.Active != null || !GameManager.Instance.enabled) throw new Exception("Solo manager was not restored.");
                Debug.Log("[party-smoke] PASS: garage ready-up, countdown, four visible seat-coloured karts, shared gate, standings, winner, one reward per seat, replay, away seat sits out, back from away, 3/2/1 visible views, solo restore");
                Finish(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                Finish(1);
            }
        }

        private static void Press(int slot, string control) =>
            GameHubBridge.Instance.OnGameHubPocketInput("{\"playerSlot\":" + slot + ",\"input\":{\"control\":\"" + control + "\",\"pressed\":true}}");

        private static void ReadyAll(int seats)
        {
            for (int seat = 1; seat <= seats; seat++) Press(seat, "ready");
        }

        private static PartyReward Add(PartyReward a, PartyReward b) => new PartyReward(a.Coins + b.Coins, a.Xp + b.Xp);

        /// <summary>The seat's own save holds exactly these rewards (a second reward would show).</summary>
        private static void AssertSaved(int slot, PartyReward expected, string who)
        {
            PlayerProfile saved = SaveSystem.ParseProfile(GameHubBridge.Instance.PocketGetString(slot, SaveSystem.ProfileKeyName));
            if (saved == null || saved.Coins != expected.Coins || saved.TotalXp != expected.Xp)
                throw new Exception($"The {who} (seat {slot}) saved {saved?.Coins} coins / {saved?.TotalXp} XP, " +
                                    $"expected {expected.Coins} / {expected.Xp}.");
        }

        private static void AssertView(int players, string cameraName, float expectedWidth)
        {
            Camera camera = GameObject.Find(cameraName)?.GetComponent<Camera>();
            if (_party.PlayerCount != players || camera == null || Math.Abs(camera.rect.width - expectedWidth) > .01f)
                throw new Exception($"Party did not reflow to {players} view(s): players={_party.PlayerCount}, camera={(camera != null ? camera.rect.ToString() : "missing")}.");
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

        private static void AssertSeatLook(GameObject kart, int slot)
        {
            KartLook look = kart.GetComponentInChildren<KartLook>(true);
            if (look == null) throw new Exception($"{kart.name} has no KartLook.");
            SpriteRenderer sprite = look.GetComponent<SpriteRenderer>();
            var block = new MaterialPropertyBlock();
            sprite.GetPropertyBlock(block);
            Color helmet = block.GetColor(HelmetColorId);
            Color expected = SeatColors.For(slot);
            if (Mathf.Abs(helmet.r - expected.r) > .01f || Mathf.Abs(helmet.g - expected.g) > .01f || Mathf.Abs(helmet.b - expected.b) > .01f)
                throw new Exception($"{kart.name} helmet is {helmet}, expected seat colour {expected}.");
            if (sprite.color != Color.white) throw new Exception($"{kart.name} sprite is tinted {sprite.color}.");
        }

        private static void Finish(int code)
        {
            EditorApplication.update -= Tick;
            SessionState.SetBool(RunningKey, false);
            EditorApplication.Exit(code);
        }
    }
}
