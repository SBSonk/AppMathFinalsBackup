using UnityEngine;
using UnityEngine.Events;
using TMPro; 
using UnityEngine.SceneManagement; // Added for scene reloading
using System.Collections;          // Added for Coroutines

public class GameplayManager : MonoBehaviour
{
    [Header("Life Settings")]
    public int startingLives = 3;
    private int currentLives;

    [Header("Timer Settings")]
    public float timeLimit = 30f;
    private float currentTime;
    private bool isTimerActive = true;

    [Header("UI References")]
    public TextMeshProUGUI livesText;
    public TextMeshProUGUI timerText;
    
    [Header("Screens")]
    public GameObject winScreen;
    public GameObject loseScreen;

    [Header("Events")]
    public UnityEvent<int> onLifeLost;    // Fires when damaged, passes remaining lives
    public UnityEvent<int> onLifeGained;  // Fires on powerup, passes total lives
    public UnityEvent onGameOver;         // Fires when lives reach 0
    public UnityEvent onWin;              // Fires when the flag is touched
    public UnityEvent onTimeOut;          // Fires to tell the player/system to respawn

    private void Start()
    {
        currentLives = startingLives;
        currentTime = timeLimit;
        UpdateLivesUI();
        UpdateTimerUI();
        
        // Ensure screens are disabled at start
        if (winScreen != null) winScreen.SetActive(false);
        if (loseScreen != null) loseScreen.SetActive(false);
    }

    private void Update()
    {
        // Stop counting down if the game is over or won
        if (!isTimerActive || currentLives <= 0) return;

        if (currentTime > 0)
        {
            currentTime -= Time.deltaTime;
            UpdateTimerUI();

            if (currentTime <= 0)
            {
                currentTime = 0;
                UpdateTimerUI();
                
                // Trigger timeout events (which will handle the player death and level reset)
                onTimeOut?.Invoke();
            }
        }
    }

    public void LoseLife()
    {
        if (currentLives <= 0) return;

        currentLives--;
        UpdateLivesUI();
        onLifeLost?.Invoke(currentLives);

        if (currentLives > 0)
        {
            // Reset the timer for the next attempt
            currentTime = timeLimit;
        }
        else
        {
            isTimerActive = false;
            onGameOver?.Invoke();
            
            // Show lose screen and restart
            if (loseScreen != null) loseScreen.SetActive(true);
            StartCoroutine(RestartSceneAfterDelay(5f));
        }
    }

    public void AddLife()
    {
        currentLives++;
        UpdateLivesUI();
        onLifeGained?.Invoke(currentLives);
    }

    public void WinGame()
    {
        if (!isTimerActive) return; // Prevent multiple triggers if hitting the flag twice
        
        isTimerActive = false;
        onWin?.Invoke();
        
        // Show win screen and restart
        if (winScreen != null) winScreen.SetActive(true);
        StartCoroutine(RestartSceneAfterDelay(5f));
    }

    public int GetCurrentLives()
    {
        return currentLives;
    }

    private void UpdateLivesUI()
    {
        if (livesText != null)
        {
            livesText.text = $"Lives: {currentLives}";
        }
    }

    private void UpdateTimerUI()
    {
        if (timerText != null)
        {
            // Mathf.CeilToInt ensures "0.1s" displays as "1" instead of "0"
            timerText.text = $"Time: {Mathf.CeilToInt(currentTime)}";
        }
    }
    
    private IEnumerator RestartSceneAfterDelay(float delay)
    {
        // Wait for the specified time in seconds
        yield return new WaitForSeconds(delay);
        
        // Reload the current active scene
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}