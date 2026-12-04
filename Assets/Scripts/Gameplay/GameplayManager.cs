using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

namespace Gameplay
{
    public class GameplayManager : MonoBehaviour
    {
        private const float RestartDelaySeconds = 5f;

        [Header("Life Settings")]
        public int startingLives = 3;
        private int _currentLives;

        [Header("Timer Settings")]
        public float timeLimit = 30f;
        private float _currentTime;
        private bool _isTimerActive = true;

        [Header("UI References")]
        public TextMeshProUGUI livesText;
        public TextMeshProUGUI timerText;

        [Header("Screens")]
        public GameObject winScreen;
        public GameObject loseScreen;

        [Header("Events")]
        public UnityEvent<int> onLifeLost;
        public UnityEvent<int> onLifeGained;
        public UnityEvent onGameOver;
        public UnityEvent onWin;
        public UnityEvent onTimeOut;

        public int CurrentLives => _currentLives;

        private void Start()
        {
            _currentLives = startingLives;
            _currentTime = timeLimit;
            UpdateLivesUI();
            UpdateTimerUI();

            if (winScreen != null) winScreen.SetActive(false);
            if (loseScreen != null) loseScreen.SetActive(false);
        }

        private void Update()
        {
            if (!_isTimerActive || _currentLives <= 0) return;

            if (_currentTime > 0f)
            {
                _currentTime -= Time.deltaTime;
                UpdateTimerUI();

                if (_currentTime <= 0f)
                {
                    _currentTime = 0f;
                    UpdateTimerUI();
                    onTimeOut?.Invoke();
                }
            }
        }

        public void LoseLife()
        {
            if (_currentLives <= 0) return;

            _currentLives--;
            UpdateLivesUI();
            onLifeLost?.Invoke(_currentLives);

            if (_currentLives > 0)
            {
                _currentTime = timeLimit;
            }
            else
            {
                _isTimerActive = false;
                onGameOver?.Invoke();

                if (loseScreen != null) loseScreen.SetActive(true);
                StartCoroutine(RestartSceneAfterDelay(RestartDelaySeconds));
            }
        }

        public void AddLife()
        {
            _currentLives++;
            UpdateLivesUI();
            onLifeGained?.Invoke(_currentLives);
        }

        public void WinGame()
        {
            if (!_isTimerActive) return;

            _isTimerActive = false;
            onWin?.Invoke();

            if (winScreen != null) winScreen.SetActive(true);
            StartCoroutine(RestartSceneAfterDelay(RestartDelaySeconds));
        }

        private void UpdateLivesUI()
        {
            if (livesText != null)
                livesText.text = $"Lives: {_currentLives}";
        }

        private void UpdateTimerUI()
        {
            if (timerText != null)
                timerText.text = $"Time: {Mathf.CeilToInt(_currentTime)}";
        }

        private IEnumerator RestartSceneAfterDelay(float delay)
        {
            yield return new WaitForSeconds(delay);
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }
}