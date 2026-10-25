using UnityEngine;

namespace LastTrain.DebugTools
{
    /// <summary>Отладочный объект: в релизной сборке выключается (RoadMap, Фаза 20).</summary>
    [DefaultExecutionOrder(-10000)]
    public sealed class DevelopmentOnly : MonoBehaviour
    {
        void Awake()
        {
            if (!Debug.isDebugBuild)
                gameObject.SetActive(false);
        }
    }
}
