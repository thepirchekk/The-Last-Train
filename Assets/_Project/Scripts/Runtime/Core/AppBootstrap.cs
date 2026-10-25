using System.Collections;
using UnityEngine;

namespace LastTrain.Core
{
    /// <summary>
    /// Точка входа сцены Bootstrap: сервисы уже созданы и сохранения загружены, XR инициализируется XR Management.
    /// Через кадр переходит в главное меню.
    /// </summary>
    public sealed class AppBootstrap : MonoBehaviour
    {
        IEnumerator Start()
        {
            yield return null;
            GameManager.Instance.GoToMainMenu();
        }
    }
}
