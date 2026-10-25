using UnityEngine;

namespace LastTrain.Train
{
    /// <summary>Пробитая крыша кабины (GDD, раздел 12.2): видна, пока Ползун сидит в пробоине.</summary>
    public sealed class CabBreachVisual : MonoBehaviour
    {
        [SerializeField] GameObject breach;
        [SerializeField] AudioSource audioSource;
        [SerializeField] AudioClip breachClip;

        int _holders;

        public bool IsVisible => breach != null && breach.activeSelf;

        void Awake()
        {
            if (breach != null)
                breach.SetActive(false);
        }

        public void Show()
        {
            _holders++;
            if (breach != null)
                breach.SetActive(true);
            if (audioSource != null && breachClip != null)
                audioSource.PlayOneShot(breachClip);
        }

        public void Hide()
        {
            _holders = Mathf.Max(0, _holders - 1);
            if (_holders == 0 && breach != null)
                breach.SetActive(false);
        }
    }
}
