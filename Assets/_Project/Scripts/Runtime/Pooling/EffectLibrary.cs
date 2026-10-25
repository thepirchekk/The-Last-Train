using System;
using UnityEngine;

namespace LastTrain.Pooling
{
    /// <summary>
    /// Именованные пулы эффектов сцены (гибель монстра, искры, удары). Эффект — префаб с PooledObject и
    /// автоматическим возвратом, поэтому вызывающему не нужно следить за его жизнью.
    /// </summary>
    public sealed class EffectLibrary : MonoBehaviour
    {
        public const string MonsterDeath = "monster_death";

        [Serializable]
        public struct Entry
        {
            public string id;
            public GameObjectPool pool;
        }

        [SerializeField] Entry[] effects = Array.Empty<Entry>();

        public static EffectLibrary Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
        }

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public void SetEffects(Entry[] entries) => effects = entries;

        /// <summary>Проиграть эффект; без библиотеки в сцене вызов безопасно ничего не делает.</summary>
        public static GameObject Spawn(string id, Vector3 position, Quaternion rotation)
        {
            return Instance != null ? Instance.SpawnLocal(id, position, rotation) : null;
        }

        public GameObject SpawnLocal(string id, Vector3 position, Quaternion rotation)
        {
            foreach (var entry in effects)
            {
                if (entry.id == id && entry.pool != null)
                    return entry.pool.Get(position, rotation);
            }
            Debug.LogWarning($"[Effects] Нет эффекта «{id}»");
            return null;
        }
    }
}
