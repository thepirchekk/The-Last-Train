using System.Collections;
using LastTrain.Config;
using LastTrain.Tools;
using LastTrain.Train;
using LastTrain.XR;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LastTrain.Tests
{
    public sealed class ToolsTests
    {
        sealed class RoofDummy : IShockable
        {
            public int Hits;
            public void OnShocked() => Hits++;
        }

        sealed class TrackDummy : IHornTarget
        {
            public Vector3 Position { get; set; }
            public bool Stunned;
            public float StunnedAt = -1f;
            public bool CanBeStunned => !Stunned;

            public void Stun(float duration)
            {
                Stunned = true;
                StunnedAt = Time.time;
            }
        }

        GameObject _root;
        ToolsConfig _config;
        TractionInterlock _interlock;
        ShockSystem _shock;
        HornSystem _horn;
        Transform _emitter;
        int _shockEvents;
        int _attracted;

        [SetUp]
        public void SetUp()
        {
            Time.captureDeltaTime = 1f / 60f;
            _shockEvents = 0;
            _attracted = 0;
            _config = ScriptableObject.CreateInstance<ToolsConfig>();
            _config.shockCharges = 3;
            _config.shockCooldown = 0.5f;
            _config.shockTractionCut = 0.6f;
            _config.shockRechargeTime = 2f;
            _config.hornAirCapacity = 10f;
            _config.hornAirDrainPerSecond = 5f;
            _config.hornAirRegenPerSecond = 2f;
            _config.hornRange = 60f;
            _config.hornStunHoldNear = 0.5f;
            _config.hornStunHoldFar = 1.5f;
            _config.crawlerAttractChance = 0f;

            _root = new GameObject("Tools");
            _root.SetActive(false);
            _interlock = _root.AddComponent<TractionInterlock>();
            _shock = _root.AddComponent<ShockSystem>();
            TestUtil.SetField(_shock, "config", _config);
            TestUtil.SetField(_shock, "tractionInterlock", _interlock);
            _emitter = new GameObject("Emitter").transform;
            _emitter.SetParent(_root.transform, false);
            _horn = _root.AddComponent<HornSystem>();
            TestUtil.SetField(_horn, "config", _config);
            TestUtil.SetField(_horn, "emitter", _emitter);
            _root.SetActive(true);
            _shock.Shocked += _ => _shockEvents++;
            _horn.CrawlerAttracted += () => _attracted++;
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
            Object.Destroy(_root);
            Object.Destroy(_config);
        }

        [UnityTest]
        public IEnumerator Shock_ConsumesCharge_AndCutsTractionTemporarily()
        {
            yield return null;
            Assert.IsTrue(_shock.TryShock(HandSide.Right));
            Assert.AreEqual(2, _shock.Charges);
            Assert.IsFalse(_interlock.IsTractionAllowed, "Разряд отключает тягу");
            yield return new WaitForSeconds(_config.shockTractionCut + 0.1f);
            Assert.IsTrue(_interlock.IsTractionAllowed, "Через время отключения тяга возвращается");
        }

        [UnityTest]
        public IEnumerator Shock_HasCooldownBetweenPresses()
        {
            yield return null;
            Assert.IsTrue(_shock.TryShock(HandSide.Right));
            Assert.IsFalse(_shock.TryShock(HandSide.Right), "Перезарядка между нажатиями");
            Assert.AreEqual(2, _shock.Charges);
            yield return new WaitForSeconds(_config.shockCooldown + 0.05f);
            Assert.IsTrue(_shock.TryShock(HandSide.Right));
        }

        [UnityTest]
        public IEnumerator Shock_HitsAllRoofOccupants_AndWastesChargeOnEmptyRoof()
        {
            var a = new RoofDummy();
            var b = new RoofDummy();
            var gone = new RoofDummy();
            _shock.RegisterRoofOccupant(a);
            _shock.RegisterRoofOccupant(b);
            _shock.RegisterRoofOccupant(gone);
            _shock.UnregisterRoofOccupant(gone);
            yield return null;

            _shock.TryShock(HandSide.Right);
            Assert.AreEqual(1, a.Hits);
            Assert.AreEqual(1, b.Hits);
            Assert.AreEqual(0, gone.Hits);

            _shock.UnregisterRoofOccupant(a);
            _shock.UnregisterRoofOccupant(b);
            yield return new WaitForSeconds(_config.shockCooldown + 0.05f);
            Assert.IsTrue(_shock.TryShock(HandSide.Right), "Заряд тратится и при пустой крыше");
            Assert.AreEqual(1, _shock.Charges);
            Assert.AreEqual(2, _shockEvents);
        }

        [UnityTest]
        public IEnumerator Shock_EmptyBattery_Recharges_AndStationRefills()
        {
            for (var i = 0; i < 3; i++)
            {
                Assert.IsTrue(_shock.TryShock(HandSide.Right));
                yield return new WaitForSeconds(_config.shockCooldown + 0.05f);
            }
            Assert.AreEqual(0, _shock.Charges);
            Assert.IsFalse(_shock.TryShock(HandSide.Right), "Пустая батарея");

            yield return new WaitForSeconds(_config.shockRechargeTime + 0.1f);
            Assert.AreEqual(1, _shock.Charges, "+1 заряд за время восстановления");

            _shock.Refill();
            Assert.AreEqual(3, _shock.Charges);
        }

        [UnityTest]
        public IEnumerator Horn_DrainsAir_StopsWhenEmpty_AndRegenerates()
        {
            yield return null;
            _horn.SetDebugHeld(true);
            yield return new WaitForSeconds(1f);
            Assert.IsTrue(_horn.IsSounding);
            Assert.AreEqual(5f, _horn.Air, 0.2f);

            yield return new WaitForSeconds(1.5f);
            Assert.AreEqual(0f, _horn.Air);
            Assert.IsFalse(_horn.IsSounding, "Без воздуха гудок молчит");
            var timesSounded = _horn.TimesSounded;
            yield return new WaitForSeconds(0.5f);
            Assert.IsFalse(_horn.IsSounding, "Пустой бак при зажатой кнопке не даёт дребезга");
            Assert.AreEqual(timesSounded, _horn.TimesSounded);

            _horn.SetDebugHeld(false);
            yield return new WaitForSeconds(2f);
            Assert.AreEqual(4f, _horn.Air, 0.2f);

            _horn.Refill();
            Assert.AreEqual(_config.hornAirCapacity, _horn.Air);
        }

        [UnityTest]
        public IEnumerator Horn_StunsCloserTargetFaster()
        {
            var near = new TrackDummy { Position = new Vector3(0f, 0f, 5f) };
            var far = new TrackDummy { Position = new Vector3(0f, 0f, 55f) };
            _horn.RegisterTarget(near);
            _horn.RegisterTarget(far);
            yield return null;

            var start = Time.time;
            _horn.SetDebugHeld(true);
            yield return new WaitForSeconds(1.6f);
            Assert.IsTrue(near.Stunned);
            Assert.IsTrue(far.Stunned);
            Assert.Less(near.StunnedAt - start, far.StunnedAt - start, "Чем ближе цель, тем быстрее оглушение");
            Assert.Less(near.StunnedAt - start, 0.7f);
            Assert.Greater(far.StunnedAt - start, 1.2f);
        }

        [UnityTest]
        public IEnumerator Horn_IgnoresTargetsOutOfRangeOrBehind()
        {
            var tooFar = new TrackDummy { Position = new Vector3(0f, 0f, 80f) };
            var behind = new TrackDummy { Position = new Vector3(0f, 0f, -10f) };
            _horn.RegisterTarget(tooFar);
            _horn.RegisterTarget(behind);
            yield return null;
            _horn.SetDebugHeld(true);
            yield return new WaitForSeconds(1.9f);
            Assert.IsFalse(tooFar.Stunned);
            Assert.IsFalse(behind.Stunned);
        }

        [UnityTest]
        public IEnumerator Horn_ShortBlasts_DoNotAccumulateAcrossLongPauses()
        {
            var target = new TrackDummy { Position = new Vector3(0f, 0f, 50f) };
            _horn.RegisterTarget(target);
            yield return null;
            for (var i = 0; i < 3; i++)
            {
                _horn.SetDebugHeld(true);
                yield return new WaitForSeconds(0.5f);
                _horn.SetDebugHeld(false);
                yield return new WaitForSeconds(1f);
            }
            Assert.IsFalse(target.Stunned, "Нужно удерживать гудок, короткие сигналы с паузами не оглушают");
        }

        [UnityTest]
        public IEnumerator Pause_RejectsShockWithoutSpendingCharge()
        {
            yield return null;
            var charges = _shock.Charges;
            Time.timeScale = 0f;
            try
            {
                Assert.That(_shock.TryShock(HandSide.None), Is.False);
                Assert.That(_shock.Charges, Is.EqualTo(charges));
            }
            finally
            {
                Time.timeScale = 1f;
            }
        }

        [UnityTest]
        public IEnumerator Horn_AttractsCrawlersWithConfiguredChance()
        {
            yield return null;
            _horn.SetDebugHeld(true);
            yield return null;
            _horn.SetDebugHeld(false);
            yield return null;
            Assert.AreEqual(0, _attracted, "Шанс 0 — не привлекает");

            _config.crawlerAttractChance = 1f;
            _horn.SetDebugHeld(true);
            yield return null;
            Assert.AreEqual(1, _attracted, "Шанс 1 — привлекает при каждом нажатии");
        }
    }
}
