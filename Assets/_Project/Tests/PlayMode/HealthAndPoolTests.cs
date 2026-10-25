using System.Collections;
using LastTrain.Combat;
using LastTrain.Pooling;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LastTrain.Tests
{
    public sealed class HealthAndPoolTests
    {
        GameObject _go;
        HealthComponent _health;
        int _destroyedEvents;
        int _globalMonsterDeaths;

        [SetUp]
        public void SetUp()
        {
            _destroyedEvents = 0;
            _globalMonsterDeaths = 0;
            _go = new GameObject("Health");
            _health = _go.AddComponent<HealthComponent>();
            _health.Configure(HealthKind.Monster, 50f);
            _health.Destroyed += (_, _) => _destroyedEvents++;
            HealthComponent.AnyDestroyed += OnAnyDestroyed;
        }

        [TearDown]
        public void TearDown()
        {
            HealthComponent.AnyDestroyed -= OnAnyDestroyed;
            Object.Destroy(_go);
        }

        void OnAnyDestroyed(HealthComponent component, DamageInfo info)
        {
            if (component.Kind == HealthKind.Monster)
                _globalMonsterDeaths++;
        }

        static DamageInfo Hit(float amount) => new(amount, DamageType.Generic);

        [UnityTest]
        public IEnumerator Damage_ReducesHealth_AndClampsAtZero()
        {
            yield return null;
            _health.TakeDamage(Hit(20f));
            Assert.AreEqual(30f, _health.Current);
            _health.TakeDamage(Hit(100f));
            Assert.AreEqual(0f, _health.Current);
            Assert.IsTrue(_health.IsDestroyed);
        }

        [UnityTest]
        public IEnumerator Destroyed_FiresOnce_AndIsVisibleGlobally()
        {
            yield return null;
            _health.TakeDamage(Hit(60f));
            _health.TakeDamage(Hit(10f));
            _health.Kill(Hit(1f));
            Assert.AreEqual(1, _destroyedEvents);
            Assert.AreEqual(1, _globalMonsterDeaths, "ScoreManager и SegmentManager слышат гибель через AnyDestroyed");
        }

        [UnityTest]
        public IEnumerator Heal_IsCapped_AndDoesNotReviveDestroyed()
        {
            yield return null;
            _health.TakeDamage(Hit(10f));
            _health.Heal(100f);
            Assert.AreEqual(50f, _health.Current);
            _health.HealFraction(0.1f);
            Assert.AreEqual(50f, _health.Current);

            _health.Kill(Hit(1f));
            _health.Heal(10f);
            Assert.IsTrue(_health.IsDestroyed);
            Assert.AreEqual(0f, _health.Current);
        }

        [UnityTest]
        public IEnumerator ResetHealth_RevivesForPoolReuse()
        {
            yield return null;
            _health.Kill(Hit(1f));
            _health.ResetHealth();
            Assert.IsFalse(_health.IsDestroyed);
            Assert.AreEqual(50f, _health.Current);
            _health.Kill(Hit(1f));
            Assert.AreEqual(2, _destroyedEvents);
        }

        [UnityTest]
        public IEnumerator Invulnerable_IgnoresDamage()
        {
            yield return null;
            _health.Invulnerable = true;
            _health.TakeDamage(Hit(100f));
            Assert.AreEqual(50f, _health.Current);
        }

        [UnityTest]
        public IEnumerator Pool_ReusesReleasedObjects()
        {
            var prefab = new GameObject("Prefab");
            prefab.SetActive(false);
            var poolGo = new GameObject("Pool");
            var pool = poolGo.AddComponent<GameObjectPool>();
            pool.Configure(prefab, 0);
            yield return null;

            var a = pool.Get(Vector3.one, Quaternion.identity);
            Assert.IsTrue(a.activeSelf);
            Assert.AreEqual(Vector3.one, a.transform.position);
            a.GetComponent<PooledObject>().Release();
            Assert.IsFalse(a.activeSelf);
            var b = pool.Get(Vector3.zero, Quaternion.identity);
            Assert.AreSame(a, b, "Объект взят из пула повторно");
            Assert.AreEqual(1, pool.CreatedCount);
            Assert.AreEqual(1, pool.ActiveCount);

            Object.Destroy(poolGo);
            Object.Destroy(prefab);
        }

        [UnityTest]
        public IEnumerator Effects_AutoReturnToPool()
        {
            Time.captureDeltaTime = 1f / 60f;
            var prefab = new GameObject("Fx");
            prefab.SetActive(false);
            var pooled = prefab.AddComponent<PooledObject>();
            TestUtil.SetField(pooled, "autoReleaseAfter", 0.5f);

            var libraryGo = new GameObject("Effects");
            libraryGo.SetActive(false);
            var library = libraryGo.AddComponent<EffectLibrary>();
            var poolGo = new GameObject("Pool");
            poolGo.transform.SetParent(libraryGo.transform);
            var pool = poolGo.AddComponent<GameObjectPool>();
            libraryGo.SetActive(true);
            pool.Configure(prefab, 1);
            library.SetEffects(new[] { new EffectLibrary.Entry { id = "test_fx", pool = pool } });
            yield return null;

            var fx = EffectLibrary.Spawn("test_fx", Vector3.up, Quaternion.identity);
            Assert.IsNotNull(fx);
            Assert.AreEqual(1, pool.ActiveCount);
            yield return new WaitForSeconds(0.7f);
            Assert.AreEqual(0, pool.ActiveCount, "Эффект сам вернулся в пул");
            Assert.AreEqual(1, pool.CreatedCount);

            Time.captureDeltaTime = 0f;
            Object.Destroy(libraryGo);
            Object.Destroy(prefab);
        }
    }
}
