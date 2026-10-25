using UnityEngine;

namespace LastTrain.Pooling
{
    /// <summary>Объект из пула: возвращается вызовом Release или сам через заданное время (эффекты).</summary>
    public sealed class PooledObject : MonoBehaviour
    {
        [Tooltip("Через сколько секунд после появления вернуться в пул; 0 — только вручную")]
        [SerializeField, Min(0f)] float autoReleaseAfter;

        float _releaseAt;

        public GameObjectPool Pool { get; set; }

        void OnEnable()
        {
            _releaseAt = Time.time + autoReleaseAfter;
        }

        void Update()
        {
            if (autoReleaseAfter > 0f && Time.time >= _releaseAt)
                Release();
        }

        public void Release()
        {
            if (Pool != null)
                Pool.Release(gameObject);
            else
                gameObject.SetActive(false);
        }
    }
}
