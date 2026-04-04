using TMPro;
using UnityEngine;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance;

    [SerializeField] PlayerMovement PlayerMovementRef;

    [Header("Screens")]
    [SerializeField] private GameObject homeScreen;
    [SerializeField] private GameObject gameScreen;
    [SerializeField] private GameObject winScreen;
    [SerializeField] private GameObject gameOverScreen;

    [Header("UI")]
    [SerializeField] private TMP_Text timerText;
    [SerializeField] private TMP_Text collectibleText;

    [Header("Game Settings")]
    [SerializeField] private float gameTime = 120f; // 2 minutes
    [SerializeField] private Collectible[] collectibles;

    private float timeLeft;
    private int collectedCount;
    private bool gameRunning;

    private int TotalCollectibles => collectibles != null ? collectibles.Length : 0;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void Start()
    {
        ShowHomeScreen();
    }

    private void Update()
    {
        if (!gameRunning) return;

        timeLeft -= Time.deltaTime;

        if (timeLeft <= 0f)
        {
            timeLeft = 0f;
            UpdateTimerUI();
            GameOver();
            return;
        }

        UpdateTimerUI();
    }

    public void StartGame()
    {
        Time.timeScale = 1f;
        gameRunning = true;
        timeLeft = gameTime;
        collectedCount = 0;
        Cursor.lockState = CursorLockMode.Locked;

        ResetAllCollectibles();
        UpdateTimerUI();
        UpdateCollectibleUI();

        homeScreen.SetActive(false);
        gameScreen.SetActive(true);
        winScreen.SetActive(false);
        gameOverScreen.SetActive(false);
    }

    public void ShowHomeScreen()
    {
        Time.timeScale = 0f;
        gameRunning = false;
        timeLeft = gameTime;
        collectedCount = 0;

        ResetAllCollectibles();
        UpdateTimerUI();
        UpdateCollectibleUI();

        homeScreen.SetActive(true);
        gameScreen.SetActive(false);
        winScreen.SetActive(false);
        gameOverScreen.SetActive(false);
    }

    public void CollectItem(Collectible item)
    {
        if (!gameRunning || item == null || item.IsCollected) return;

        item.Collect();
        collectedCount++;
        UpdateCollectibleUI();

        if (collectedCount >= TotalCollectibles)
        {
            WinGame();
        }
    }

    private void WinGame()
    {
        gameRunning = false;
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;

        homeScreen.SetActive(false);
        gameScreen.SetActive(false);
        winScreen.SetActive(true);
        gameOverScreen.SetActive(false);
    }

    private void GameOver()
    {
        gameRunning = false;
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        
        homeScreen.SetActive(false);
        gameScreen.SetActive(false);
        winScreen.SetActive(false);
        gameOverScreen.SetActive(true);
    }

    public void RestartGame()
    {
        PlayerMovementRef.transform.position = new Vector3(0, 2.52f, 0);
        PlayerMovementRef.transform.eulerAngles = new Vector3(0, 180, 0);
        
        StartGame();
    }

    private void ResetAllCollectibles()
    {
        if (collectibles == null) return;

        foreach (Collectible collectible in collectibles)
        {
            if (collectible != null)
            {
                collectible.ResetCollectible();
            }
        }
    }

    private void UpdateTimerUI()
    {
        if (timerText == null) return;

        int minutes = Mathf.FloorToInt(timeLeft / 60f);
        int seconds = Mathf.FloorToInt(timeLeft % 60f);
        timerText.text = $"{minutes:00}:{seconds:00}";
    }

    private void UpdateCollectibleUI()
    {
        if (collectibleText == null) return;

        collectibleText.text = $"Collected: {collectedCount}/{TotalCollectibles}";
    }
}