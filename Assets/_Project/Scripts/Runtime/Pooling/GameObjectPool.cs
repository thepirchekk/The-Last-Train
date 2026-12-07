using System.Collections.Generic;
using UnityEngine;

namespace LastTrain.Pooling
{
    /// <summary>
    /// Пул объектов одного префаба: монстры, эффекты, искры (GDD, раздел 21; RoadMap: без постоянного Instantiate/Destroy).
    /// Возвращённые объекты выключаются и ждут под корнем пула.
    /// </summary>
    public sealed class GameObjectPool : MonoBehaviour
    {
        [SerializeField] GameObject prefab;
        [SerializeField, Min(0)] int prewarm = 4;
        [Tooltip("Предел одновременно активных объектов, 0 — без предела. Для эффектов: лишний просто не появится")]
        [SerializeField, Min(0)] int maxActive;

        readonly Stack<GameObject> _free = new Stack<GameObject>();

        public GameObject Prefab => prefab;
        public int CreatedCount { get; private set; }
        public int ActiveCount => CreatedCount - _free.Count;

        void Awake()
        {
            // Пул, созданный из кода, получает префаб позже через Configure.
            if (prefab == null)
                return;
            for (var i = 0; i < prewarm; i++)
                _free.Push(Create());
        }

        /// <summary>Задать префаб из кода (тесты, пулы, создаваемые системами).</summary>
        public void Configure(GameObject poolPrefab, int warm)
        {
            prefab = poolPrefab;
            for (var i = 0; i < warm; i++)
                _free.Push(Create());
        }

        /// <summary>Объект из пула; null, если достигнут maxActive.</summary>
        public GameObject Get(Vector3 position, Quaternion rotation)
        {
            if (maxActive > 0 && _free.Count == 0 && ActiveCount >= maxActive)
                return null;
            GameObject go;
            if (_free.Count > 0)
                go = _free.Pop();
            else
                go = Create();
            go.transform.SetPositionAndRotation(position, rotation);
            go.SetActive(true);
            return go;
        }

        public void Release(GameObject go)
        {
            if (go == null || !go.activeSelf)
                return;
            go.SetActive(false);
            go.transform.SetParent(transform, false);
            _free.Push(go);
        }

        GameObject Create()
        {
            var go = Instantiate(prefab, transform);
            go.SetActive(false);
            var pooled = go.GetComponent<PooledObject>();
            if (pooled == null)
                pooled = go.AddComponent<PooledObject>();
            pooled.Pool = this;
            CreatedCount++;
            return go;
        }
    }
}
