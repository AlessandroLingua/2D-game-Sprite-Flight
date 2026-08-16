using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public enum GameState { Menu, Playing, Paused, GameOver }

/// <summary>
/// Owns the run: state machine, score, lives, combo and difficulty.
/// Bootstraps itself and the other systems so nothing needs to be placed in the
/// scene by hand, and restarts happen in place instead of reloading the scene.
/// </summary>
[DefaultExecutionOrder(-200)]
public class GameManager : MonoBehaviour
{
    const string HighScoreKey = "HighScore";
    const string MutedKey = "SpriteFlight.Muted";

    static GameManager instance;
    static bool quitting;

    public static GameManager Instance
    {
        get
        {
            if (quitting) return null;
            if (instance == null) Bootstrap();
            return instance;
        }
    }

    [Header("Run rules")]
    public int startingLives = 3;
    public int maxLives = 5;
    public int extraLifeEvery = 5000;
    public float respawnDelay = 1.0f;
    public float respawnInvulnerability = 2.5f;

    [Header("Combo")]
    [Tooltip("Seconds you have to land the next kill before the combo drops.")]
    public float comboWindow = 3.5f;
    public int maxComboMultiplier = 8;
    [Tooltip("Kills needed for each step of the multiplier.")]
    public int killsPerComboStep = 3;

    // ---------------------------------------------------------------- run state

    public GameState State { get; private set; } = GameState.Menu;
    public int Score { get; private set; }
    public int HighScore { get; private set; }
    public int Lives { get; private set; }
    public int Wave { get; private set; }
    public int ComboMultiplier { get; private set; } = 1;
    public int AsteroidsDestroyed { get; private set; }
    public float RunTime { get; private set; }
    public bool BeatHighScore { get; private set; }
    public bool Muted { get; private set; }

    /// <summary>How much of the combo window is left, 0..1. Drives the HUD meter.</summary>
    public float ComboTimeLeft01 =>
        comboWindow <= 0f ? 0f : Mathf.Clamp01(comboTimer / comboWindow);

    public event Action<GameState> StateChanged;
    public event Action<int> ScoreChanged;
    public event Action<int> LivesChanged;
    public event Action<int> WaveChanged;
    public event Action<int> ComboChanged;

    public PlayerController Player { get; private set; }
    public UIManager UI { get; private set; }
    public AsteroidSpawner Spawner { get; private set; }

    int comboKills;
    float comboTimer;
    int nextExtraLifeAt;
    Coroutine hitStop;

    // ---------------------------------------------------------------- bootstrap

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (quitting || instance != null) return;

        instance = FindAnyObjectByType<GameManager>();
        if (instance != null) return;

        var go = new GameObject("~Game Systems");
        instance = go.AddComponent<GameManager>();
    }

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;

        HighScore = PlayerPrefs.GetInt(HighScoreKey, 0);
        Muted = PlayerPrefs.GetInt(MutedKey, 0) == 1;
        AudioListener.volume = Muted ? 0f : 1f;

        Player = FindAnyObjectByType<PlayerController>();

        UI = GetComponent<UIManager>();
        if (UI == null) UI = gameObject.AddComponent<UIManager>();

        Spawner = GetComponent<AsteroidSpawner>();
        if (Spawner == null) Spawner = gameObject.AddComponent<AsteroidSpawner>();

        Camera cam = Camera.main;
        if (cam != null && cam.GetComponent<CameraShake>() == null)
            cam.gameObject.AddComponent<CameraShake>();

        Time.timeScale = 1f;
    }

    void Start()
    {
        if (Player == null) Player = FindAnyObjectByType<PlayerController>();
        EnterMenu();
    }

    void OnApplicationQuit()
    {
        quitting = true;
        PersistHighScore();
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    // ---------------------------------------------------------------- loop

    void Update()
    {
        ReadGlobalInput();

        if (State != GameState.Playing) return;

        RunTime += Time.deltaTime;

        if (comboKills > 0)
        {
            comboTimer -= Time.deltaTime;
            if (comboTimer <= 0f) ResetCombo();
        }
    }

    void ReadGlobalInput()
    {
        var keyboard = Keyboard.current;
        var gamepad = Gamepad.current;

        bool submit = (keyboard != null && (keyboard.enterKey.wasPressedThisFrame ||
                                            keyboard.numpadEnterKey.wasPressedThisFrame ||
                                            keyboard.spaceKey.wasPressedThisFrame))
                   || (gamepad != null && gamepad.buttonSouth.wasPressedThisFrame);

        bool cancel = (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
                   || (gamepad != null && gamepad.startButton.wasPressedThisFrame);

        bool pauseKey = (keyboard != null && keyboard.pKey.wasPressedThisFrame) || cancel;
        bool restartKey = keyboard != null && keyboard.rKey.wasPressedThisFrame;
        bool muteKey = keyboard != null && keyboard.mKey.wasPressedThisFrame;

        if (muteKey) ToggleMute();

        switch (State)
        {
            case GameState.Menu:
                if (submit) StartRun();
                break;

            case GameState.Playing:
                if (pauseKey) SetPaused(true);
                break;

            case GameState.Paused:
                if (pauseKey) SetPaused(false);
                else if (restartKey) StartRun();
                break;

            case GameState.GameOver:
                if (submit || restartKey) StartRun();
                else if (cancel) EnterMenu();
                break;
        }
    }

    // ---------------------------------------------------------------- state changes

    public void EnterMenu()
    {
        Time.timeScale = 1f;
        PersistHighScore();

        ClearTransients();
        if (Player != null) Player.HideForMenu();
        if (Spawner != null) Spawner.BeginAttractMode();

        SetState(GameState.Menu);
    }

    public void StartRun()
    {
        Time.timeScale = 1f;

        Score = 0;
        Lives = startingLives;
        Wave = 0;
        AsteroidsDestroyed = 0;
        RunTime = 0f;
        BeatHighScore = false;
        nextExtraLifeAt = extraLifeEvery;
        ResetCombo();

        ClearTransients();

        ScoreChanged?.Invoke(Score);
        LivesChanged?.Invoke(Lives);

        if (Player != null) Player.ResetForNewRun();
        SetState(GameState.Playing);

        if (Spawner != null) Spawner.BeginRun();
    }

    public void SetPaused(bool paused)
    {
        if (paused && State != GameState.Playing) return;
        if (!paused && State != GameState.Paused) return;

        Time.timeScale = paused ? 0f : 1f;
        SetState(paused ? GameState.Paused : GameState.Playing);
        Sfx.Play(ProceduralAudio.UiClick, 0.35f);
    }

    void EndRun()
    {
        Time.timeScale = 1f;
        PersistHighScore();
        SetState(GameState.GameOver);
    }

    void SetState(GameState next)
    {
        if (State == next) return;
        State = next;
        StateChanged?.Invoke(State);
    }

    // ---------------------------------------------------------------- scoring

    /// <summary>Called by <see cref="Obstacle"/> when a rock is shot apart.</summary>
    public void ReportAsteroidDestroyed(int basePoints, Vector3 worldPosition)
    {
        if (State != GameState.Playing) return;

        AsteroidsDestroyed++;

        comboKills++;
        comboTimer = comboWindow;

        int multiplier = Mathf.Clamp(1 + comboKills / Mathf.Max(1, killsPerComboStep), 1, maxComboMultiplier);
        if (multiplier != ComboMultiplier)
        {
            ComboMultiplier = multiplier;
            ComboChanged?.Invoke(ComboMultiplier);
        }

        int points = basePoints * ComboMultiplier;
        AddScore(points);

        if (UI != null) UI.ShowScorePopup(worldPosition, points, ComboMultiplier);
    }

    public void AddScore(int points)
    {
        if (points <= 0) return;

        Score += points;
        ScoreChanged?.Invoke(Score);

        if (Score > HighScore)
        {
            HighScore = Score;
            if (!BeatHighScore && Score > 0)
            {
                BeatHighScore = true;
                if (State == GameState.Playing && UI != null)
                    UI.ShowBanner("NEW RECORD", "keep going!", 1.6f);
            }
        }

        while (extraLifeEvery > 0 && Score >= nextExtraLifeAt)
        {
            nextExtraLifeAt += extraLifeEvery;
            GrantExtraLife();
        }
    }

    public void GrantExtraLife()
    {
        if (Lives >= maxLives) return;

        Lives++;
        LivesChanged?.Invoke(Lives);
        Sfx.Play(ProceduralAudio.ExtraLife, 0.55f, 0f);

        if (UI != null) UI.ShowBanner("EXTRA LIFE", null, 1.2f);
    }

    void ResetCombo()
    {
        comboKills = 0;
        comboTimer = 0f;

        if (ComboMultiplier != 1)
        {
            ComboMultiplier = 1;
            ComboChanged?.Invoke(ComboMultiplier);
        }
    }

    // ---------------------------------------------------------------- waves

    public void OnWaveStarted(int wave)
    {
        Wave = wave;
        WaveChanged?.Invoke(Wave);

        if (UI != null && wave > 0)
            UI.ShowBanner("WAVE " + wave, wave == 1 ? "clear the field" : null, 1.4f);
    }

    public void OnWaveCleared(int wave)
    {
        if (State != GameState.Playing) return;

        int bonus = 100 * wave;
        AddScore(bonus);
        Sfx.Play(ProceduralAudio.WaveClear, 0.5f, 0f);

        if (UI != null) UI.ShowBanner("WAVE " + wave + " CLEARED", "+" + bonus, 1.6f);
    }

    // ---------------------------------------------------------------- damage

    /// <summary>The player took a hit that the shield did not absorb.</summary>
    public void ReportPlayerDestroyed()
    {
        if (State != GameState.Playing) return;

        ResetCombo();
        Lives = Mathf.Max(0, Lives - 1);
        LivesChanged?.Invoke(Lives);

        DoHitStop(0.14f, 0.05f);
        CameraShake.Shake(0.9f);
        CameraShake.Punch(0.05f);

        if (Lives <= 0)
        {
            StartCoroutine(EndRunAfter(1.1f));
            return;
        }

        if (Lives == 1) Sfx.Play(ProceduralAudio.Warning, 0.4f, 0f);
        if (Player != null) Player.ScheduleRespawn(respawnDelay, respawnInvulnerability);
    }

    IEnumerator EndRunAfter(float seconds)
    {
        yield return new WaitForSecondsRealtime(seconds);
        if (State == GameState.Playing) EndRun();
    }

    /// <summary>Freezes time briefly to punctuate an impact.</summary>
    public void DoHitStop(float duration, float scale)
    {
        if (hitStop != null) return;
        hitStop = StartCoroutine(HitStopRoutine(duration, scale));
    }

    IEnumerator HitStopRoutine(float duration, float scale)
    {
        Time.timeScale = scale;
        yield return new WaitForSecondsRealtime(duration);

        if (State != GameState.Paused) Time.timeScale = 1f;
        hitStop = null;
    }

    // ---------------------------------------------------------------- misc

    public void ToggleMute()
    {
        Muted = !Muted;
        AudioListener.volume = Muted ? 0f : 1f;
        PlayerPrefs.SetInt(MutedKey, Muted ? 1 : 0);
        PlayerPrefs.Save();

        if (!Muted) Sfx.Play(ProceduralAudio.UiClick, 0.4f);
        if (UI != null) UI.RefreshMuteButton();
    }

    /// <summary>Difficulty curve shared by the spawner: 1 on wave 1, ramping up from there.</summary>
    public float DifficultyScale => Mathf.Min(1f + (Wave - 1) * 0.07f, 2.2f);

    void PersistHighScore()
    {
        if (HighScore <= PlayerPrefs.GetInt(HighScoreKey, 0)) return;
        PlayerPrefs.SetInt(HighScoreKey, HighScore);
        PlayerPrefs.Save();
    }

    /// <summary>Wipes everything that belongs to a single run: rocks, bullets, pickups, effects.</summary>
    void ClearTransients()
    {
        foreach (Bullet bullet in FindObjectsByType<Bullet>())
            Destroy(bullet.gameObject);

        foreach (PowerUp powerUp in FindObjectsByType<PowerUp>())
            Destroy(powerUp.gameObject);

        if (Spawner != null) Spawner.DespawnAll();
    }
}
