using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using CandyKart.Data;
using CandyKart.Systems;

namespace CandyKart.Tests
{
    /// <summary>
    /// Party seat profiles: each phone player's own save, never written before it has arrived.
    /// </summary>
    public sealed class PocketSeatProfilesTests
    {
        private sealed class FakeStore : ISeatSaveStore
        {
            public readonly Dictionary<int, string> Saves = new Dictionary<int, string>();
            /// <summary>Writes of the profile key; backup writes go to <see cref="BackupSets"/>.</summary>
            public readonly List<(int slot, string key, string value)> Sets = new List<(int, string, string)>();
            public readonly List<(int slot, string value)> BackupSets = new List<(int, string)>();
            public readonly List<int> Flushes = new List<int>();

            public readonly Dictionary<int, string> Backups = new Dictionary<int, string>();

            public static string Profile(int coins, int xp = 0)
            {
                var p = new PlayerProfile { TotalXp = xp };
                p.Sanitise();
                p.AddCoins(coins);
                return JsonUtility.ToJson(p);
            }

            public void Arrive(int slot, int coins = 0, int xp = 0)
            {
                Saves[slot] = Profile(coins, xp);
            }

            public PlayerProfile Stored(int slot) => SaveSystem.ParseProfile(Saves[slot]);

            public bool Ready(int slot) => Saves.ContainsKey(slot);
            public bool SignedIn(int slot) => Ready(slot);

            public string Get(int slot, string key)
            {
                Dictionary<int, string> map = key == SaveSystem.ProfileKeyName ? Saves
                    : key == SaveSystem.BackupKeyName ? Backups : null;
                return map != null && map.TryGetValue(slot, out string v) ? v : "";
            }

            public void Set(int slot, string key, string value)
            {
                if (key == SaveSystem.BackupKeyName)
                {
                    BackupSets.Add((slot, value));
                    Backups[slot] = value;
                    return;
                }
                Sets.Add((slot, key, value));
                Saves[slot] = value;
            }

            public void Flush(int slot) => Flushes.Add(slot);
        }

        private FakeStore _store;
        private PocketSeatProfiles _seats;

        [SetUp]
        public void SetUp()
        {
            _store = new FakeStore();
            _seats = new PocketSeatProfiles(_store);
        }

        private static ShopCatalog.ItemDef Buggy() => new ShopCatalog.ItemDef
        {
            id = "body_buggy", category = ShopCategory.Kart, source = UnlockSource.Shop, price = 800, unlockLevel = 1,
        };

        [Test]
        public void RewardBeforeSaveArrivesIsHeldThenApplied()
        {
            _seats.Reward(2, new PartyReward(54, 66));
            Assert.AreEqual(0, _store.Sets.Count);

            _store.Arrive(2, coins: 100, xp: 10);
            _seats.OnSaveArrived(2);

            Assert.AreEqual(1, _store.Sets.Count);
            Assert.AreEqual(2, _store.Sets[0].slot);
            Assert.AreEqual(SaveSystem.ProfileKeyName, _store.Sets[0].key);
            Assert.AreEqual(154, _store.Stored(2).Coins);
            Assert.AreEqual(76, _store.Stored(2).TotalXp);
            CollectionAssert.AreEqual(new[] { 2 }, _store.Flushes);
        }

        [Test]
        public void RewardAfterSaveWritesOnce()
        {
            _store.Arrive(1);
            _seats.OnSaveArrived(1);

            _seats.Reward(1, new PartyReward(10, 20));

            Assert.AreEqual(1, _store.Sets.Count);
            Assert.AreEqual(1, _store.Flushes.Count);
            Assert.AreEqual(10, _seats.Get(1).Coins);
        }

        [Test]
        public void BuyUsesTheSeatsCoins()
        {
            var before = SaveStores();
            int ownCoins = SaveSystem.Profile.Coins;
            try
            {
                _store.Arrive(3, coins: 900);
                _seats.OnSaveArrived(3);

                Assert.AreEqual(PurchaseResult.Bought, _seats.Buy(3, Buggy(), 1));
                Assert.AreEqual(100, _store.Stored(3).Coins);
                Assert.IsTrue(_store.Stored(3).Owns("body_buggy"));
                Assert.AreEqual(1, _store.Flushes.Count);
                Assert.AreEqual(ownCoins, SaveSystem.Profile.Coins);
            }
            finally
            {
                ForgetSaveSystem(before);
            }
        }

        /// <summary>Reading SaveSystem.Profile made a hidden store and cached it: put both back.</summary>
        private static void ForgetSaveSystem(List<GameObject> keep)
        {
            typeof(SaveSystem).GetMethod("ResetStatics", BindingFlags.NonPublic | BindingFlags.Static)
                .Invoke(null, null);
            foreach (GameObject go in SaveStores())
                if (!keep.Contains(go)) Object.DestroyImmediate(go);
        }

        private static List<GameObject> SaveStores()
        {
            var stores = new List<GameObject>(Resources.FindObjectsOfTypeAll<GameObject>());
            stores.RemoveAll(go => go.name != "Arsmi Save");
            return stores;
        }

        [Test]
        public void BuyWithoutEnoughCoinsWritesNothing()
        {
            _store.Arrive(3, coins: 799);
            _seats.OnSaveArrived(3);

            Assert.AreEqual(PurchaseResult.NotEnoughCoins, _seats.Buy(3, Buggy(), 1));
            Assert.AreEqual(0, _store.Sets.Count);
            Assert.AreEqual(0, _store.Flushes.Count);
        }

        [Test]
        public void BuyBeforeSaveArrivesWritesNothing()
        {
            Assert.AreEqual(PurchaseResult.Invalid, _seats.Buy(1, Buggy(), 1));
            Assert.AreEqual(0, _store.Sets.Count);
            Assert.AreEqual(0, _store.Flushes.Count);
        }

        [Test]
        public void SeveralHeldRewardsAccumulateInOneWrite()
        {
            _seats.Reward(1, new PartyReward(10, 20));
            _seats.Reward(1, new PartyReward(5, 7));

            _store.Arrive(1, coins: 100);
            _seats.OnSaveArrived(1);

            Assert.AreEqual(1, _store.Sets.Count);
            Assert.AreEqual(115, _store.Stored(1).Coins);
            Assert.AreEqual(27, _store.Stored(1).TotalXp);
        }

        [Test]
        public void EmptyArrivedSaveGetsHeldRewardsWritten()
        {
            Assert.AreEqual(0, _seats.Get(4).Coins);
            _seats.Reward(4, new PartyReward(30, 40));

            _store.Saves[4] = "";   // a guest, or a new player
            _seats.OnSaveArrived(4);

            Assert.AreEqual(1, _store.Sets.Count);
            Assert.AreEqual(30, _store.Stored(4).Coins);
            Assert.AreEqual(40, _store.Stored(4).TotalXp);
            Assert.AreEqual(30, _seats.Get(4).Coins);
        }

        [Test]
        public void UnreadableSaveFallsBackToBackup()
        {
            _store.Saves[1] = "{not json";
            _store.Backups[1] = FakeStore.Profile(100);
            _seats.OnSaveArrived(1);

            _seats.Reward(1, PartyRewards.For(1, 12));

            Assert.AreEqual(1, _store.Sets.Count);
            Assert.AreEqual(SaveSystem.ProfileKeyName, _store.Sets[0].key);
            Assert.AreEqual(154, _store.Stored(1).Coins);
        }

        [Test]
        public void UnreadableSaveWithoutBackupWritesNothing()
        {
            _store.Saves[1] = "{not json";
            _seats.OnSaveArrived(1);

            _seats.Reward(1, PartyRewards.For(1, 12));
            Assert.AreEqual(PurchaseResult.Invalid, _seats.Buy(1, Buggy(), 1));
            Assert.AreEqual(0, _seats.Get(1).Coins);
            Assert.AreEqual(0, _store.Sets.Count);
            Assert.AreEqual(0, _store.Flushes.Count);

            _store.Arrive(1, coins: 100);
            _seats.OnSaveArrived(1);

            Assert.AreEqual(1, _store.Sets.Count);
            Assert.AreEqual(154, _store.Stored(1).Coins);
        }

        [Test]
        public void ReplacedSaveIsReadAgain()
        {
            _store.Arrive(2, coins: 5);
            _seats.OnSaveArrived(2);
            Assert.AreEqual(5, _seats.Get(2).Coins);

            _store.Arrive(2, coins: 500);
            _seats.OnSaveArrived(2);

            Assert.AreEqual(500, _seats.Get(2).Coins);
            Assert.AreEqual(0, _store.Sets.Count);
        }

        [Test]
        public void LeaveShiftsHeldRewards()
        {
            _seats.Reward(3, new PartyReward(1, 1));    // the leaver's: dropped
            _seats.Reward(4, new PartyReward(54, 66));
            _seats.Leave(3);

            _store.Arrive(3);
            _seats.OnSaveArrived(3);
            _store.Arrive(4);
            _seats.OnSaveArrived(4);

            Assert.AreEqual(1, _store.Sets.Count);
            Assert.AreEqual(3, _store.Sets[0].slot);
            Assert.AreEqual(54, _store.Stored(3).Coins);
        }

        [Test]
        public void ResetDropsTheCacheAndHeldRewardsWithoutWriting()
        {
            _store.Arrive(2, coins: 5);
            _seats.OnSaveArrived(2);
            Assert.AreEqual(5, _seats.Get(2).Coins);
            _seats.Reward(3, new PartyReward(40, 40));   // held: seat 3's save has not arrived

            _store.Arrive(2, coins: 500);                // a new player sits in seat 2
            _seats.Reset(2);
            _seats.Reset(3);

            Assert.AreEqual(500, _seats.Get(2).Coins);
            _store.Arrive(3, coins: 1);
            _seats.OnSaveArrived(3);
            Assert.AreEqual(1, _seats.Get(3).Coins);
            Assert.AreEqual(0, _store.Sets.Count);
            Assert.AreEqual(0, _store.Flushes.Count);
        }

        [Test]
        public void WriteKeepsThePreviousGoodSaveAsTheBackup()
        {
            _store.Arrive(1, coins: 100);
            string before = _store.Saves[1];
            _seats.OnSaveArrived(1);

            _seats.Reward(1, new PartyReward(10, 20));

            CollectionAssert.AreEqual(new[] { (1, before) }, _store.BackupSets);
            Assert.AreEqual(100, SaveSystem.ParseProfile(_store.Backups[1]).Coins);
            Assert.AreEqual(110, _store.Stored(1).Coins);
        }

        [Test]
        public void WriteDoesNotBackUpAnEmptyOrUnreadableSave()
        {
            _store.Saves[4] = "";                       // a new player
            _seats.OnSaveArrived(4);
            _seats.Reward(4, new PartyReward(30, 40));

            _store.Saves[1] = "{not json";
            _store.Backups[1] = FakeStore.Profile(100);
            _seats.OnSaveArrived(1);
            _seats.Reward(1, new PartyReward(5, 5));

            Assert.AreEqual(0, _store.BackupSets.Count);
            Assert.AreEqual(100, SaveSystem.ParseProfile(_store.Backups[1]).Coins);
        }

        [Test]
        public void SavedOnlyWhenTheSaveIsReadableAndNothingIsHeld()
        {
            Assert.IsFalse(_seats.Saved(2));                 // not arrived
            _seats.Reward(2, new PartyReward(10, 20));
            Assert.IsFalse(_seats.Saved(2));                 // held

            _store.Arrive(2, coins: 5);
            _seats.OnSaveArrived(2);
            Assert.IsTrue(_seats.Saved(2));                  // applied and written

            _store.Saves[3] = "{not json";                   // unreadable, no backup
            _seats.OnSaveArrived(3);
            Assert.IsFalse(_seats.Saved(3));

            _store.Saves[4] = "";                            // a guest or a new player: nothing to lose
            _seats.OnSaveArrived(4);
            Assert.IsTrue(_seats.Saved(4));

            Assert.IsFalse(_seats.Saved(0));
            Assert.IsFalse(_seats.Saved(5));
        }

        [Test]
        public void SlotsOutsideTheFourSeatsAreIgnored()
        {
            foreach (int slot in new[] { 0, 5, -1 })
            {
                _store.Arrive(slot, coins: 900);
                _seats.OnSaveArrived(slot);
                _seats.Reward(slot, new PartyReward(1, 1));
                Assert.AreEqual(PurchaseResult.Invalid, _seats.Buy(slot, Buggy(), 1));
                Assert.AreEqual(0, _seats.Get(slot).Coins);
                _seats.Leave(slot);
            }
            Assert.AreEqual(0, _store.Sets.Count);
        }
    }
}
