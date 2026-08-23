using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Everything the player reads: HUD, menus, banners and floating score popups.
/// Binds to the UIDocument already in the scene and drives it from
/// <see cref="GameManager"/> events, so no references need to be assigned by hand.
/// </summary>
[DefaultExecutionOrder(-100)]
public class UIManager : MonoBehaviour
{
    [Tooltip("Left empty, the first UIDocument in the scene is used.")]
    public UIDocument uiDocument;

    // ---------------------------------------------------------------- elements

    VisualElement root;
    VisualElement hud, menuScreen, pauseScreen, gameOverScreen;
    VisualElement livesRow, powerUpRow, popupLayer, vignette, banner, comboChip, comboFill;
    Label scoreValue, bestValue, waveValue, comboValue;
    Label bannerTitle, bannerSubtitle;
    Label menuBestValue, recordBadge;
    Label finalScore, finalBest, finalWave, finalRocks, finalTime;
    Button playButton, pauseButton, resumeButton, pauseRestartButton, pauseMenuButton;
    Button retryButton, gameOverMenuButton, muteButton, fireButton;

    readonly List<VisualElement> lifePips = new List<VisualElement>();
    readonly List<VisualElement> autoFitPanels = new List<VisualElement>();
    VisualElement shieldChip, rapidChip, tripleChip;
    Label rapidChipTime, tripleChipTime;

    // ---------------------------------------------------------------- animation

    class Popup
    {
        public VisualElement element;
        public Vector2 origin;
        public float born;
        public float life;
        public float rise;
    }

    readonly List<Popup> popups = new List<Popup>();

    float displayedScore;
    float bannerUntil;
    float bannerStarted;
    float damageFlash;
    GameManager subscribedGame;
    Camera cam;
    bool bound;

    // ---------------------------------------------------------------- setup

    void Start()
    {
        cam = Camera.main;
        Bind();
    }

    void Bind()
    {
        if (bound) return;

        if (uiDocument == null) uiDocument = FindAnyObjectByType<UIDocument>();
        if (uiDocument == null)
        {
            Debug.LogWarning("[UIManager] No UIDocument found in the scene, the HUD will not appear.");
            enabled = false;
            return;
        }

        root = uiDocument.rootVisualElement;
        if (root == null) return;

        if (root.styleSheets.count == 0)
            Debug.LogWarning("[UIManager] UILayout.uxml did not load UIStyles.uss. " +
                             "Open the UXML and re-add the style sheet if the UI looks unstyled.");

        hud = root.Q<VisualElement>("Hud");
        menuScreen = root.Q<VisualElement>("MenuScreen");
        pauseScreen = root.Q<VisualElement>("PauseScreen");
        gameOverScreen = root.Q<VisualElement>("GameOverScreen");

        livesRow = root.Q<VisualElement>("LivesRow");
        powerUpRow = root.Q<VisualElement>("PowerUpRow");
        popupLayer = root.Q<VisualElement>("PopupLayer");
        vignette = root.Q<VisualElement>("Vignette");
        banner = root.Q<VisualElement>("Banner");
        comboChip = root.Q<VisualElement>("ComboChip");
        comboFill = root.Q<VisualElement>("ComboFill");

        scoreValue = root.Q<Label>("ScoreValue");
        bestValue = root.Q<Label>("BestValue");
        waveValue = root.Q<Label>("WaveValue");
        comboValue = root.Q<Label>("ComboValue");
        bannerTitle = root.Q<Label>("BannerTitle");
        bannerSubtitle = root.Q<Label>("BannerSubtitle");
        menuBestValue = root.Q<Label>("MenuBestValue");
        recordBadge = root.Q<Label>("RecordBadge");
        finalScore = root.Q<Label>("FinalScore");
        finalBest = root.Q<Label>("FinalBest");
        finalWave = root.Q<Label>("FinalWave");
        finalRocks = root.Q<Label>("FinalRocks");
        finalTime = root.Q<Label>("FinalTime");

        playButton = root.Q<Button>("PlayButton");
        pauseButton = root.Q<Button>("PauseButton");
        resumeButton = root.Q<Button>("ResumeButton");
        pauseRestartButton = root.Q<Button>("PauseRestartButton");
        pauseMenuButton = root.Q<Button>("PauseMenuButton");
        retryButton = root.Q<Button>("RetryButton");
        gameOverMenuButton = root.Q<Button>("GameOverMenuButton");
        muteButton = root.Q<Button>("MuteButton");
        fireButton = root.Q<Button>("FireButton");

        BuildPowerUpChips();
        WireButtons();
        SetupAutoFit();
        SubscribeToGame();

        bound = true;

        GameManager gm = GameManager.Instance;
        if (gm != null)
        {
            RefreshScore(gm.Score);
            RefreshLives(gm.Lives);
            RefreshWave(gm.Wave);
            RefreshCombo(gm.ComboMultiplier);
            ApplyState(gm.State);
            RefreshMuteButton();
            displayedScore = gm.Score;
        }
    }

    void WireButtons()
    {
        Hook(playButton, () => GameManager.Instance?.StartRun());
        Hook(pauseButton, () => GameManager.Instance?.SetPaused(true));
        Hook(resumeButton, () => GameManager.Instance?.SetPaused(false));
        Hook(pauseRestartButton, () => GameManager.Instance?.StartRun());
        Hook(pauseMenuButton, () => GameManager.Instance?.EnterMenu());
        Hook(retryButton, () => GameManager.Instance?.StartRun());
        Hook(gameOverMenuButton, () => GameManager.Instance?.EnterMenu());
        Hook(muteButton, () => GameManager.Instance?.ToggleMute());

        if (fireButton != null)
        {
            fireButton.focusable = false;

            // Held, not clicked: the ship should keep firing while the finger is down.
            fireButton.RegisterCallback<PointerDownEvent>(_ => SetFireHeld(true));
            fireButton.RegisterCallback<PointerUpEvent>(_ => SetFireHeld(false));
            fireButton.RegisterCallback<PointerLeaveEvent>(_ => SetFireHeld(false));
        }
    }

    static void Hook(Button button, System.Action action)
    {
        if (button == null) return;

        // Keyboard is handled globally; a focused button would fire a second time on SPACE.
        button.focusable = false;

        button.clicked += () =>
        {
            Sfx.Play(ProceduralAudio.UiClick, 0.4f);
            action();
        };

        button.RegisterCallback<PointerEnterEvent>(_ => Sfx.Play(ProceduralAudio.UiHover, 0.18f));
    }

    void SetFireHeld(bool held)
    {
        GameManager gm = GameManager.Instance;
        PlayerController player = gm != null ? gm.Player : null;

        if (player != null && player.mobileControls != null)
            player.mobileControls.SetFireButtonHeld(held);
    }

    void SubscribeToGame()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null) return;

        subscribedGame = gm;
        gm.StateChanged += ApplyState;
        gm.ScoreChanged += RefreshScore;
        gm.LivesChanged += OnLivesChanged;
        gm.WaveChanged += RefreshWave;
        gm.ComboChanged += RefreshCombo;
    }

    void OnDestroy()
    {
        // Deliberately not GameManager.Instance: that would rebuild one during teardown.
        GameManager gm = subscribedGame;
        if (gm == null) return;

        gm.StateChanged -= ApplyState;
        gm.ScoreChanged -= RefreshScore;
        gm.LivesChanged -= OnLivesChanged;
        gm.WaveChanged -= RefreshWave;
        gm.ComboChanged -= RefreshCombo;
    }

    // ---------------------------------------------------------------- per frame

    void Update()
    {
        if (!bound)
        {
            Bind();
            return;
        }

        GameManager gm = GameManager.Instance;
        if (gm == null) return;

        TickScoreRollUp(gm);
        TickCombo(gm);
        TickPowerUpChips(gm);
        TickBanner();
        TickPopups();
        TickVignette(gm);
    }

    /// <summary>Counts the score up instead of snapping, which reads as a reward.</summary>
    void TickScoreRollUp(GameManager gm)
    {
        if (scoreValue == null) return;

        if (Mathf.Abs(displayedScore - gm.Score) < 0.5f)
        {
            displayedScore = gm.Score;
        }
        else
        {
            displayedScore = Mathf.MoveTowards(displayedScore, gm.Score,
                Mathf.Max(40f, Mathf.Abs(gm.Score - displayedScore) * 4f) * Time.unscaledDeltaTime);
        }

        scoreValue.text = Mathf.RoundToInt(displayedScore).ToString();
        if (bestValue != null) bestValue.text = gm.HighScore.ToString();
    }

    void TickCombo(GameManager gm)
    {
        if (comboChip == null) return;

        bool active = gm.ComboMultiplier > 1 && gm.State == GameState.Playing;
        comboChip.EnableInClassList("combo--visible", active);

        if (!active) return;

        if (comboValue != null) comboValue.text = "x" + gm.ComboMultiplier;
        if (comboFill != null) comboFill.style.width = Length.Percent(gm.ComboTimeLeft01 * 100f);
    }

    void TickPowerUpChips(GameManager gm)
    {
        PlayerController player = gm.Player;
        bool playing = gm.State == GameState.Playing && player != null;

        SetChipVisible(shieldChip, playing && player.HasShield);

        bool rapid = playing && player.RapidFireRemaining > 0f;
        SetChipVisible(rapidChip, rapid);
        if (rapid && rapidChipTime != null) rapidChipTime.text = Mathf.CeilToInt(player.RapidFireRemaining) + "s";

        bool triple = playing && player.TripleShotRemaining > 0f;
        SetChipVisible(tripleChip, triple);
        if (triple && tripleChipTime != null) tripleChipTime.text = Mathf.CeilToInt(player.TripleShotRemaining) + "s";
    }

    static void SetChipVisible(VisualElement chip, bool visible)
    {
        if (chip == null) return;

        chip.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
    }

    void TickBanner()
    {
        if (banner == null) return;

        float now = Time.unscaledTime;
        if (now > bannerUntil)
        {
            banner.style.opacity = 0f;
            return;
        }

        float total = Mathf.Max(0.01f, bannerUntil - bannerStarted);
        float k = (now - bannerStarted) / total;

        // Snap in, hold, fade out.
        float opacity = k < 0.12f ? k / 0.12f : (k > 0.7f ? 1f - (k - 0.7f) / 0.3f : 1f);
        float scale = k < 0.18f ? Mathf.Lerp(1.35f, 1f, k / 0.18f) : 1f;

        banner.style.opacity = Mathf.Clamp01(opacity);
        banner.style.scale = new Scale(new Vector2(scale, scale));
    }

    void TickPopups()
    {
        float now = Time.unscaledTime;

        for (int i = popups.Count - 1; i >= 0; i--)
        {
            Popup popup = popups[i];
            float k = (now - popup.born) / popup.life;

            if (k >= 1f)
            {
                popup.element.RemoveFromHierarchy();
                popups.RemoveAt(i);
                continue;
            }

            popup.element.style.top = popup.origin.y - popup.rise * Mathf.SmoothStep(0f, 1f, k);
            popup.element.style.opacity = k < 0.15f ? k / 0.15f : 1f - Mathf.SmoothStep(0f, 1f, (k - 0.4f) / 0.6f);

            float pop = k < 0.2f ? Mathf.Lerp(1.5f, 1f, k / 0.2f) : 1f;
            popup.element.style.scale = new Scale(new Vector2(pop, pop));
        }
    }

    void TickVignette(GameManager gm)
    {
        if (vignette == null) return;

        if (damageFlash > 0f)
            damageFlash = Mathf.Max(0f, damageFlash - Time.unscaledDeltaTime * 1.6f);

        // A steady heartbeat once you are down to your last life.
        float lowLife = gm.State == GameState.Playing && gm.Lives == 1
            ? 0.12f + Mathf.Sin(Time.unscaledTime * 3.4f) * 0.06f
            : 0f;

        float alpha = Mathf.Max(damageFlash, lowLife);
        var color = new Color(1f, 0.24f, 0.24f, alpha);

        vignette.style.borderTopColor = color;
        vignette.style.borderBottomColor = color;
        vignette.style.borderLeftColor = color;
        vignette.style.borderRightColor = color;
    }

    // ---------------------------------------------------------------- fitting

    /// <summary>
    /// The panel settings scale the UI on width, so a wide window leaves very little
    /// vertical room (900 / aspect reference units). Panels are laid out at their
    /// natural height and scaled down as a whole when that does not fit, instead of
    /// letting flexbox crush individual rows until their text overlaps.
    /// </summary>
    void SetupAutoFit()
    {
        RegisterAutoFit(menuScreen);
        RegisterAutoFit(pauseScreen);
        RegisterAutoFit(gameOverScreen);

        if (root != null) root.RegisterCallback<GeometryChangedEvent>(_ => FitAllPanels());
    }

    void RegisterAutoFit(VisualElement screen)
    {
        VisualElement panel = screen?.Q<VisualElement>(className: "panel");
        if (panel == null) return;

        autoFitPanels.Add(panel);

        // Fires when the panel is first laid out, and again each time its screen is shown.
        panel.RegisterCallback<GeometryChangedEvent>(_ => FitPanel(panel));
    }

    void FitAllPanels()
    {
        foreach (VisualElement panel in autoFitPanels) FitPanel(panel);
    }

    void FitPanel(VisualElement panel)
    {
        if (panel == null || root == null) return;

        float available = root.resolvedStyle.height - 32f;
        float needed = panel.resolvedStyle.height;

        // A hidden screen has no layout yet; it gets fitted the moment it is shown.
        if (available <= 0f || needed <= 0f) return;

        // scale is a visual transform, so this never feeds back into layout.
        float factor = Mathf.Clamp(available / needed, 0.4f, 1f);
        panel.style.scale = new Scale(new Vector2(factor, factor));
    }

    // ---------------------------------------------------------------- state

    void ApplyState(GameState state)
    {
        Show(menuScreen, state == GameState.Menu);
        Show(pauseScreen, state == GameState.Paused);
        Show(gameOverScreen, state == GameState.GameOver);
        Show(hud, state == GameState.Playing || state == GameState.Paused);

        bool touch = IsTouchActive();
        Show(fireButton, touch && state == GameState.Playing);
        if (!touch || state != GameState.Playing) SetFireHeld(false);

        GameManager gm = GameManager.Instance;
        if (gm == null) return;

        if (state == GameState.Menu && menuBestValue != null)
            menuBestValue.text = gm.HighScore.ToString();

        if (state == GameState.GameOver) FillSummary(gm);
        if (state == GameState.Playing) displayedScore = gm.Score;
    }

    bool IsTouchActive()
    {
        GameManager gm = GameManager.Instance;
        PlayerController player = gm != null ? gm.Player : null;
        return player != null && player.mobileControls != null && player.mobileControls.IsActive;
    }

    void FillSummary(GameManager gm)
    {
        if (finalScore != null) finalScore.text = gm.Score.ToString();
        if (finalBest != null) finalBest.text = gm.HighScore.ToString();
        if (finalWave != null) finalWave.text = Mathf.Max(1, gm.Wave).ToString();
        if (finalRocks != null) finalRocks.text = gm.AsteroidsDestroyed.ToString();

        if (finalTime != null)
        {
            int seconds = Mathf.FloorToInt(gm.RunTime);
            finalTime.text = seconds / 60 + ":" + (seconds % 60).ToString("00");
        }

        if (recordBadge != null)
            recordBadge.style.display = gm.BeatHighScore ? DisplayStyle.Flex : DisplayStyle.None;
    }

    static void Show(VisualElement element, bool visible)
    {
        if (element == null) return;
        element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
    }

    // ---------------------------------------------------------------- events

    void RefreshScore(int score)
    {
        GameManager gm = GameManager.Instance;
        if (bestValue != null && gm != null) bestValue.text = gm.HighScore.ToString();
    }

    void OnLivesChanged(int lives)
    {
        GameManager gm = GameManager.Instance;

        // Losing one flashes the screen; gaining one should not.
        if (gm != null && lives < CountActivePips()) damageFlash = 0.85f;

        RefreshLives(lives);
    }

    int CountActivePips()
    {
        int count = 0;
        foreach (VisualElement pip in lifePips)
            if (!pip.ClassListContains("life-pip--lost")) count++;

        return count;
    }

    void RefreshLives(int lives)
    {
        if (livesRow == null) return;

        GameManager gm = GameManager.Instance;
        int slots = gm != null ? Mathf.Max(gm.maxLives, lives) : Mathf.Max(3, lives);

        while (lifePips.Count < slots)
        {
            var pip = new VisualElement();
            pip.AddToClassList("life-pip");
            livesRow.Add(pip);
            lifePips.Add(pip);
        }

        for (int i = 0; i < lifePips.Count; i++)
        {
            bool filled = i < lives;
            lifePips[i].EnableInClassList("life-pip--lost", !filled);

            // Slots beyond the current maximum stay hidden entirely.
            lifePips[i].style.display = i < slots ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }

    void RefreshWave(int wave)
    {
        if (waveValue != null) waveValue.text = Mathf.Max(1, wave).ToString();
    }

    void RefreshCombo(int multiplier)
    {
        if (comboValue != null) comboValue.text = "x" + multiplier;
    }

    public void RefreshMuteButton()
    {
        GameManager gm = GameManager.Instance;
        if (muteButton == null || gm == null) return;

        muteButton.text = gm.Muted ? "AUDIO: OFF" : "AUDIO: ON";
    }

    // ---------------------------------------------------------------- feedback

    public void ShowBanner(string title, string subtitle, float duration)
    {
        if (banner == null) return;

        if (bannerTitle != null) bannerTitle.text = title ?? string.Empty;

        if (bannerSubtitle != null)
        {
            bannerSubtitle.text = subtitle ?? string.Empty;
            bannerSubtitle.style.display = string.IsNullOrEmpty(subtitle) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        bannerStarted = Time.unscaledTime;
        bannerUntil = bannerStarted + duration;
    }

    public void ShowScorePopup(Vector3 worldPosition, int points, int multiplier)
    {
        Color color = multiplier > 1 ? new Color(1f, 0.78f, 0.34f) : new Color(0.86f, 0.95f, 1f);
        string text = multiplier > 1 ? "+" + points + "  x" + multiplier : "+" + points;

        SpawnPopup(worldPosition, text, color, 20f + Mathf.Min(multiplier, 6) * 2.5f, 0.85f, 44f);
    }

    public void ShowPickupToast(Vector3 worldPosition, string label, Color color)
    {
        SpawnPopup(worldPosition, label, color, 20f, 1.1f, 62f);
    }

    void SpawnPopup(Vector3 worldPosition, string text, Color color, float fontSize, float life, float rise)
    {
        if (popupLayer == null || root == null || root.panel == null) return;
        if (cam == null) cam = Camera.main;
        if (cam == null) return;

        Vector2 panelPosition = RuntimePanelUtils.CameraTransformWorldToPanel(root.panel, worldPosition, cam);

        var label = new Label(text);
        label.AddToClassList("popup");
        label.pickingMode = PickingMode.Ignore;
        label.style.color = color;
        label.style.fontSize = fontSize;
        label.style.left = panelPosition.x;
        label.style.top = panelPosition.y;
        label.style.translate = new Translate(Length.Percent(-50f), Length.Percent(-50f));
        label.style.textShadow = new TextShadow
        {
            offset = Vector2.zero,
            blurRadius = 10f,
            color = new Color(color.r, color.g, color.b, 0.8f)
        };

        popupLayer.Add(label);
        popups.Add(new Popup
        {
            element = label,
            origin = panelPosition,
            born = Time.unscaledTime,
            life = life,
            rise = rise
        });

        // Keep the layer from growing without bound during heavy chains.
        if (popups.Count > 40)
        {
            popups[0].element.RemoveFromHierarchy();
            popups.RemoveAt(0);
        }
    }

    // ---------------------------------------------------------------- chips

    void BuildPowerUpChips()
    {
        if (powerUpRow == null) return;

        shieldChip = CreateChip(PowerUpType.Shield, "SHIELD", out _);
        rapidChip = CreateChip(PowerUpType.RapidFire, "RAPID", out rapidChipTime);
        tripleChip = CreateChip(PowerUpType.TripleShot, "TRIPLE", out tripleChipTime);
    }

    VisualElement CreateChip(PowerUpType type, string caption, out Label timeLabel)
    {
        Color color = PowerUp.ColorOf(type);

        var chip = new VisualElement();
        chip.AddToClassList("powerup-chip");
        chip.pickingMode = PickingMode.Ignore;
        chip.style.borderTopColor = color;
        chip.style.borderBottomColor = color;
        chip.style.borderLeftColor = color;
        chip.style.borderRightColor = color;
        chip.style.display = DisplayStyle.None;

        var label = new Label(caption);
        label.AddToClassList("powerup-chip__label");
        label.style.color = color;
        chip.Add(label);

        timeLabel = new Label(string.Empty);
        timeLabel.AddToClassList("powerup-chip__time");
        chip.Add(timeLabel);

        powerUpRow.Add(chip);
        return chip;
    }
}
