using System.Collections;
using System.Text;
using LastTrain.Core;
using LastTrain.Menu;
using UnityEngine;

namespace LastTrain.Score
{
    /// <summary>
    /// Итог поездки (GDD, раздел 15): на центральном экране пульта (CabScreenMenu) с пунктами «ГЛАВНОЕ МЕНЮ» и «ЗАНОВО»,
    /// без кабины — на панели перед машинистом с кнопкой «В МЕНЮ».
    /// Появляется с паузой после конца поездки, чтобы игрок увидел разрушение или прибытие.
    /// </summary>
    public sealed class ResultsScreen : MonoBehaviour
    {
        [SerializeField] ScoreManager score;
        [SerializeField] GameObject panel;
        [SerializeField] TextMesh title;
        [SerializeField] TextMesh body;
        [SerializeField] MenuButton menuButton;
        [Tooltip("Камера, перед которой ставится экран; пусто — Camera.main")]
        [SerializeField] Transform viewer;
        [Tooltip("На уровне глаз ближе лобового стекла и выше пульта, чтобы экран не пересекался с приборами")]
        [SerializeField, Min(0.3f)] float distance = 0.5f;
        [SerializeField, Min(0f)] float victoryDelay = 4f;
        [SerializeField, Min(0f)] float defeatDelay = 3f;
        [SerializeField] Color victoryColor = new Color(0.45f, 1f, 0.5f);
        [SerializeField] Color defeatColor = new Color(1f, 0.3f, 0.2f);

        public bool IsShown
        {
            get
            {
                if (panel != null && panel.activeSelf)
                    return true;
                var cabMenu = LastTrain.Cockpit.CabScreenMenu.Instance;
                return cabMenu != null && cabMenu.Current == LastTrain.Cockpit.CabScreenMenu.Page.Results;
            }
        }

        void Awake()
        {
            if (score == null)
                score = FindAnyObjectByType<ScoreManager>();
            if (panel != null)
                panel.SetActive(false);
        }

        void OnEnable()
        {
            if (score != null)
                score.RunFinished += OnRunFinished;
            if (menuButton != null)
                menuButton.Clicked += ReturnToMenu;
        }

        void OnDisable()
        {
            if (score != null)
                score.RunFinished -= OnRunFinished;
            if (menuButton != null)
                menuButton.Clicked -= ReturnToMenu;
        }

        void OnRunFinished(RunStats stats)
        {
            StartCoroutine(ShowAfterDelay(stats));
        }

        IEnumerator ShowAfterDelay(RunStats stats)
        {
            yield return new WaitForSeconds(stats.victory ? victoryDelay : defeatDelay);
            Show(stats);
        }

        public void Show(RunStats stats)
        {
            // Итог показывается на центральном экране пульта, как меню паузы; плавающая панель — запасной вариант без кабины.
            var cabMenu = LastTrain.Cockpit.CabScreenMenu.Instance;
            if (cabMenu != null)
            {
                cabMenu.ShowResults(stats);
                GameManager.Instance?.TrySetState(GameState.Results);
                return;
            }
            if (panel == null)
                return;
            PlaceInFrontOfViewer();
            if (title != null)
            {
                title.text = stats.victory ? "ПРИБЫЛИ: ПАРК КУЛЬТУРЫ" : "ПОРАЖЕНИЕ";
                title.color = stats.victory ? victoryColor : defeatColor;
            }
            if (body != null)
                body.text = BodyText(stats);
            panel.SetActive(true);
            GameManager.Instance?.TrySetState(GameState.Results);
        }

        public static string BodyText(RunStats stats)
        {
            var text = new StringBuilder();
            text.Append("СТАНЦИЯ: ").Append(stats.lastStation);
            if (stats.segment > 0)
                text.Append("   ПЕРЕГОН ").Append(stats.segment);
            text.AppendLine();
            text.Append("ПАССАЖИРЫ: спасено ").Append(stats.passengersSaved).Append(" из ").Append(stats.passengersTotal).AppendLine();
            text.Append("ПОЛЗУНОВ уничтожено: ").Append(stats.crawlersKilled)
                .Append("   ГРОМИЛ оглушено: ").Append(stats.brutesStunned).AppendLine();
            text.Append("РАЗРЯДЫ: ").Append(stats.shocksUsed).Append(", с попаданием ").Append(stats.shocksHit).AppendLine();
            text.Append("ГУДКИ: ").Append(stats.hornsUsed).Append(", успешных ").Append(stats.hornsEffective).AppendLine();
            text.Append("ВРЕМЯ: ").Append(RunStats.FormatTime(stats.timeSeconds))
                .Append("   ПРОЧНОСТЬ: ").Append(Mathf.CeilToInt(stats.hullFraction * 100f)).Append('%');
            if (stats.newRecord)
                text.AppendLine().AppendLine().Append("НОВЫЙ РЕКОРД!");
            return text.ToString();
        }

        void PlaceInFrontOfViewer()
        {
            var eye = viewer != null ? viewer : Camera.main != null ? Camera.main.transform : null;
            if (eye == null)
                return;
            // По горизонтали перед взглядом, чтобы экран не оказался в полу, если игрок смотрит вниз.
            var forward = Vector3.ProjectOnPlane(eye.forward, Vector3.up);
            if (forward.sqrMagnitude < 1e-4f)
                forward = Vector3.ProjectOnPlane(eye.up, Vector3.up);
            forward.Normalize();
            panel.transform.SetPositionAndRotation(eye.position + forward * distance, Quaternion.LookRotation(forward, Vector3.up));
        }

        void ReturnToMenu()
        {
            if (menuButton != null)
                menuButton.Interactable = false;
            GameManager.Instance?.ReturnToMenu();
        }
    }
}
