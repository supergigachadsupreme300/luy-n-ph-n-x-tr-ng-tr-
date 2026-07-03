using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

public class EnemyComponent : MonoBehaviour
{
    public int MaxHealth = 10000; // giảm máu tối đa xuống 10000
    public int CurrentHealth = 10000;
    public int minRandomDamage = 100;
    public int maxRandomDamage = 2000;
    public float minInterval = 1f;
    public float maxInterval = 1f; // tối đa 1 giây
    public Color damageColor = Color.red;

    private Coroutine _randomDamageRoutine;
    private Coroutine _damageImmunityRoutine;

    public void StartRandomDamageRoutine()
    {
        if (_randomDamageRoutine == null)
            _randomDamageRoutine = StartCoroutine(RandomDamageRoutine());
    }

    private IEnumerator RandomDamageRoutine()
    {
        while (CurrentHealth > 0)
        {
            float wait = Random.Range(0.1f, 1.5f);
            yield return new WaitForSeconds(wait);
            int dmg = Random.Range(1, 3000);
            
            // Lấy adaptive multiplier từ GameManager
            var gm = FindObjectOfType<GameManager>();
            if (gm != null)
            {
                float multiplier = gm.GetAdaptiveDamageMultiplier();
                dmg = Mathf.RoundToInt(dmg * multiplier);
            }
            
            TakeDamage(dmg, false);
            ShowDamagePopup(dmg, null, null);
        }
    }

    public bool IsDamageImmune { get; private set; }

    public void TakeDamage(int amount, bool isPlayerAttack = false)
    {
        if (amount <= 0) return;
        if (IsDamageImmune) return;

        CurrentHealth -= amount;
        if (CurrentHealth < 0) CurrentHealth = 0;
        if (CurrentHealth <= 0) Die(isPlayerAttack);
    }

    public void SetDamageImmunityForSeconds(float duration)
    {
        if (_damageImmunityRoutine != null)
            StopCoroutine(_damageImmunityRoutine);
        _damageImmunityRoutine = StartCoroutine(DamageImmunityRoutine(duration));
    }

    private IEnumerator DamageImmunityRoutine(float duration)
    {
        IsDamageImmune = true;
        yield return new WaitForSeconds(duration);
        IsDamageImmune = false;
        _damageImmunityRoutine = null;
    }

    public void StartHighFrequencyDamage(int baseDamage, float interval, int multiplier)
    {
        StartCoroutine(HighFrequencyDamageRoutine(baseDamage, interval, multiplier));
    }

    private IEnumerator HighFrequencyDamageRoutine(int baseDamage, float interval, int multiplier)
    {
        int pulses = 4;
        for (int i = 0; i < pulses && CurrentHealth > 0; i++)
        {
            int damage = baseDamage * multiplier;
            // This extra damage is environmental (not attributed to player's projectile),
            // so pass `isPlayerAttack = false` to avoid counting wins prematurely.
            TakeDamage(damage, false);
            ShowDamagePopup(damage, null, null);
            float nextInterval = interval;
            if (CurrentHealth <= 10000)
            {
                // Khi còn 10k máu, tăng tốc độ nhận sát thương theo tỷ lệ ngẫu nhiên.
                float speedRatio = Random.Range(0.45f, 0.8f);
                nextInterval = Mathf.Max(0.1f, interval * speedRatio);
                Debug.Log($"Low HP burst: interval shortened to {nextInterval:F2}s (ratio {speedRatio:F2})");
            }
            yield return new WaitForSeconds(nextInterval);
        }
    }

    private void Die(bool killedByPlayer)
    {
        Debug.Log($"{gameObject.name} died.");
        // Thông báo cho GameManager trước khi destroy để GameManager có thể xử lý Win
        var gm = FindObjectOfType<GameManager>();
        if (gm != null) gm.EnemyDied(killedByPlayer);
        Destroy(gameObject);
    }

    public void ShowDamagePopup(int damage, Canvas canvas = null, Font font = null)
    {
        if (canvas == null) return;
        GameObject popup = new GameObject("DamagePopup");
        popup.transform.SetParent(canvas.transform, false);
        var txt = popup.AddComponent<Text>();
        txt.text = $"-{damage}";
        txt.fontSize = 18;
        txt.color = damageColor;
        txt.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        Vector3 screenPos = Camera.main.WorldToScreenPoint(transform.position + Vector3.up * 1.2f);
        popup.transform.position = screenPos;

        popup.AddComponent<DamagePopupMover>().Init(txt, 1.0f);
        Destroy(popup, 1.1f);
    }

    private class DamagePopupMover : MonoBehaviour
    {
        private Text _text;
        private float _duration;
        private float _elapsed;

        public void Init(Text text, float duration)
        {
            _text = text;
            _duration = duration;
            _elapsed = 0f;
        }

        void Update()
        {
            if (_text == null) return;
            _elapsed += Time.deltaTime;
            float t = _elapsed / _duration;
            transform.position += Vector3.up * Time.deltaTime * 30f;
            Color c = _text.color;
            c.a = Mathf.Lerp(1f, 0f, t);
            _text.color = c;
        }
    }
}

// ==============================================
// GAME MANAGER
// ==============================================

public class GameManager : MonoBehaviour
{
    [Header("Sprites")]
    public Sprite playerSprite;
    public Sprite enemySprite;
    public Sprite buttonShootSprite;
    public Sprite buttonSkillSprite;
    public Sprite projectileSprite;

    [Header("Positions")]
    public Vector2 playerPosition = new Vector2(-3f, 0f);
    public Vector2 enemyPosition = new Vector2(3f, 0f);

    [Header("Projectile settings")]
    public float projectileSpeed = 10f;
    public float projectileLifeTime = 5f;
    public int projectileDamage = 3000;
    public float spawnDelay = 0.8f;

    [Header("Skill settings")]
    public int skillDamage = 3500;
    public float skillCooldownTime = 5f; // cooldown cho skill (có thể chỉnh)

    [Header("Enemy settings")]
    public int enemyMaxHealth = 10000; // giảm máu tối đa xuống 10000
    public int minRandomDamage = 100;
    public int maxRandomDamage = 2000;
    public float minInterval = 1f;
    public float maxInterval = 1f; // tối đa 1 giây

    [Header("UI")]
    public Canvas existingCanvas;
    public Font uiFont;

    [Header("Low Health Settings")]
    public float lowHealthCountdown = 0.001f;

    private Canvas _canvas;
    private GameObject _playerGO;
    private GameObject _enemyGO;
    private EnemyComponent _enemyComp;
    private GameObject _projectileContainer;

    private Image _healthFillImage;
    private Image _healthBorderImage;
    private Text _hpTextOnBar;
    private RectTransform _healthBarBgRect;
    private RectTransform _markerRect;

    private Button _shootButton;
    private float _shootCooldownTime = 5f;
    private float _nextShootTime = -999f;

    private Button _skillButton;
    private float _nextSkillTime = -999f;

    private GameObject _winPanel;
    private GameObject _losePanel;

    private float _skillThresholdNormalized;
    private bool _isInLowHealthCountdown = false;
    private float _lowHealthTimer = 0f;
    private bool _gameEnded = false;

    // Win streak và timing analysis
    private const string WinStreakPlayerPrefKey = "WinStreak";
    private static int _cachedWinStreak = -1;
    private int _winStreak = 0;
    private Text _winStreakText;
    private double _lastSkillPressTime = -999d;
    private System.Collections.Generic.List<float> _skillTimingIntervals = new System.Collections.Generic.List<float>();
    private System.Collections.Generic.List<float> _highFrequencyEvents = new System.Collections.Generic.List<float>();
    private float _highFrequencyEventMemorySeconds = 12f;
    private float _skillTimingThreshold = 3.0f;

    private void Start()
    {
        if (_cachedWinStreak < 0)
            _cachedWinStreak = PlayerPrefs.GetInt(WinStreakPlayerPrefKey, 0);
        _winStreak = _cachedWinStreak;

        SetupCanvas();
        EnsureEventSystem();
        _projectileContainer = new GameObject("Projectiles");

        CreatePlayer();
        CreateEnemy();
        CreateHealthBarUI();
        CreateWinStreakUI();
        CreateButtons();

        // Tạo panel nhưng KHỞI TẠO ở trạng thái ẩn (CreateResultPanel đã setActive(false))
        _winPanel = CreateResultPanel("WinPanel", new Color(0f, 0.7f, 0f, 0.95f), "YOU WIN!", Color.white);
        _losePanel = CreateResultPanel("LosePanel", new Color(0.8f, 0f, 0f, 0.95f), "YOU LOSE", Color.white);

        // đảm bảo vẫn ẩn (an extra safety)
        if (_winPanel != null) _winPanel.SetActive(false);
        if (_losePanel != null) _losePanel.SetActive(false);

        // Ensure the win streak UI shows the persisted value after scene load
        UpdateWinStreakDisplay();
        UpdateHealthBarUI();

        StartCoroutine(DelayedUpdateMarker());
    }

    void Update()
    {
        // Không xử lý nếu enemy chưa sẵn sàng, UI chưa sẵn sàng, hoặc game đã kết thúc
        if (_enemyComp == null || _healthFillImage == null || _gameEnded) return;

        UpdateHealthBarUI();

        if (_hpTextOnBar != null)
            _hpTextOnBar.text = $"{_enemyComp.CurrentHealth} / {_enemyComp.MaxHealth}";

        bool isLowHealth = (_enemyComp.CurrentHealth <= skillDamage && _enemyComp.CurrentHealth > 0);

        if (_healthBorderImage != null)
            _healthBorderImage.color = isLowHealth ? Color.yellow : Color.white;

        // Chỉ bắt đầu countdown khi enemy còn sống và thực sự ở trạng thái low health
        if (isLowHealth)
            HandleLowHealthCountdown(isLowHealth);
        else
        {
            // Nếu máu tăng trở lại trên ngưỡng, reset countdown
            if (_isInLowHealthCountdown && !_gameEnded)
            {
                _isInLowHealthCountdown = false;
                _lowHealthTimer = 0f;
            }
        }
    }

    private void HandleLowHealthCountdown(bool isLowHealth)
    {
        if (isLowHealth && !_isInLowHealthCountdown)
        {
            _isInLowHealthCountdown = true;
            _lowHealthTimer = lowHealthCountdown;
            Debug.Log("Thanh máu chuyển vàng → Bắt đầu countdown 0.01s");
        }

        if (!isLowHealth && _isInLowHealthCountdown)
        {
            _isInLowHealthCountdown = false;
            _lowHealthTimer = 0f;
        }

        if (_isInLowHealthCountdown && !_gameEnded)
        {
            _lowHealthTimer -= Time.deltaTime;

            if (_lowHealthTimer <= 0f)
            {
                LoseGame();
            }
        }
    }

    private void WinGame()
    {
        if (_gameEnded) return;
        _gameEnded = true;
        _winStreak++;
        SaveWinStreak();

        if (_winPanel != null)
        {
            _winPanel.SetActive(true);
            Transform titleTransform = _winPanel.transform.Find("Title");
            if (titleTransform != null)
            {
                Text titleText = titleTransform.GetComponent<Text>();
                if (titleText != null)
                    titleText.text = $"YOU WIN!\nStreak: {_winStreak}";
            }
        }
        Debug.Log($"<color=green>=== YOU WIN! Streak: {_winStreak} ===" );
        UpdateWinStreakDisplay();
        Time.timeScale = 0f;
    }

    private void LoseGame()
    {
        if (_gameEnded) return;
        _gameEnded = true;
        _winStreak = 0;
        SaveWinStreak();

        if (_losePanel != null) _losePanel.SetActive(true);
        Debug.Log("<color=red>=== YOU LOSE! Streak reset to 0 ===" );
        UpdateWinStreakDisplay();
        Time.timeScale = 0f;
    }

    // Public wrapper để EnemyComponent gọi khi enemy chết
    public void EnemyDied(bool killedByPlayer)
    {
        if (_gameEnded) return;

        if (_isInLowHealthCountdown)
        {
            if (killedByPlayer)
                WinGame();
            else
                LoseGame();
            return;
        }

        if (killedByPlayer)
            WinGame();
        else
            LoseGame();
    }

    private GameObject CreateResultPanel(string name, Color bgColor, string title, Color textColor)
    {
        GameObject panel = new GameObject(name);
        panel.transform.SetParent(_canvas.transform, false);
        RectTransform rt = panel.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.sizeDelta = Vector2.zero;
        rt.SetAsLastSibling();

        var img = panel.AddComponent<Image>();
        img.color = bgColor;

        // Title
        GameObject titleGO = new GameObject("Title");
        titleGO.transform.SetParent(panel.transform, false);
        Text txt = titleGO.AddComponent<Text>();
        txt.text = title;
        txt.fontSize = 85;
        txt.fontStyle = FontStyle.Bold;
        txt.alignment = TextAnchor.MiddleCenter;
        txt.color = textColor;
        txt.font = uiFont != null ? uiFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        RectTransform titleRt = titleGO.GetComponent<RectTransform>();
        titleRt.anchorMin = new Vector2(0.5f, 0.65f);
        titleRt.anchorMax = new Vector2(0.5f, 0.65f);
        titleRt.sizeDelta = new Vector2(900, 200);

        // Restart Button (Image + Button) và Text là child
        GameObject btnGO = new GameObject("RestartBtn");
        btnGO.transform.SetParent(panel.transform, false);
        RectTransform btnRt = btnGO.AddComponent<RectTransform>();
        btnRt.anchorMin = new Vector2(0.5f, 0.35f);
        btnRt.anchorMax = new Vector2(0.5f, 0.35f);
        btnRt.sizeDelta = new Vector2(320, 85);

        var btnImg = btnGO.AddComponent<Image>();
        btnImg.color = Color.white;
        Button btn = btnGO.AddComponent<Button>();

        // Child text for button
        GameObject btnTextGO = new GameObject("Text");
        btnTextGO.transform.SetParent(btnGO.transform, false);
        Text btnText = btnTextGO.AddComponent<Text>();
        btnText.text = "RESTART";
        btnText.fontSize = 38;
        btnText.fontStyle = FontStyle.Bold;
        btnText.alignment = TextAnchor.MiddleCenter;
        btnText.color = Color.black;
        btnText.font = uiFont != null ? uiFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        RectTransform textRt = btnTextGO.GetComponent<RectTransform>();
        textRt.anchorMin = Vector2.zero;
        textRt.anchorMax = Vector2.one;
        textRt.offsetMin = Vector2.zero;
        textRt.offsetMax = Vector2.zero;

        btn.onClick.AddListener(RestartGame);

        // đảm bảo panel KHỞI TẠO là ẩn
        panel.SetActive(false);

        return panel;
    }

    private void RestartGame()
    {
        // Ensure the current streak is persisted before scene reload.
        SaveWinStreak();
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    private void SaveWinStreak()
    {
        _cachedWinStreak = _winStreak;
        PlayerPrefs.SetInt(WinStreakPlayerPrefKey, _winStreak);
        PlayerPrefs.Save();
    }

    // ==================== Các hàm còn lại ====================
    private void SetupCanvas()
    {
        if (existingCanvas != null) { _canvas = existingCanvas; return; }
        var found = FindObjectOfType<Canvas>();
        if (found != null) { _canvas = found; return; }

        GameObject go = new GameObject("HUD_Canvas");
        _canvas = go.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        // Ensure canvas rect matches screen size on device
        var canvasRect = _canvas.GetComponent<RectTransform>();
        canvasRect.anchorMin = Vector2.zero;
        canvasRect.anchorMax = Vector2.one;
        canvasRect.sizeDelta = new Vector2(Screen.width, Screen.height);

        // Add CanvasScaler and GraphicRaycaster with sensible defaults for mobile
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        go.AddComponent<GraphicRaycaster>();

        // Force update so RectTransforms and layout are correct before we position UI
        Canvas.ForceUpdateCanvases();
    }

    private void EnsureEventSystem()
    {
        if (FindObjectOfType<EventSystem>() == null)
        {
            GameObject es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();
        }
    }

    private void CreatePlayer()
    {
        _playerGO = new GameObject("Player");
        _playerGO.transform.position = playerPosition;
        var sr = _playerGO.AddComponent<SpriteRenderer>();
        if (playerSprite != null) sr.sprite = playerSprite;
        _playerGO.transform.localScale = Vector3.one * 0.1f;
    }

    private void CreateEnemy()
    {
        _enemyGO = new GameObject("Enemy");
        _enemyGO.transform.position = enemyPosition;
        var sr = _enemyGO.AddComponent<SpriteRenderer>();
        if (enemySprite != null) sr.sprite = enemySprite;
        _enemyGO.AddComponent<BoxCollider2D>();
        var rb = _enemyGO.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        _enemyGO.transform.localScale = Vector3.one * 2f;

        _enemyComp = _enemyGO.AddComponent<EnemyComponent>();
        _enemyComp.MaxHealth = 50000;
        _enemyComp.CurrentHealth = 50000;
        _enemyComp.minRandomDamage = minRandomDamage;
        _enemyComp.maxRandomDamage = maxRandomDamage;
        _enemyComp.minInterval = minInterval;
        _enemyComp.maxInterval = maxInterval;
        _enemyComp.StartRandomDamageRoutine();
        _enemyGO.tag = "Enemy";
    }

    private void CreateHealthBarUI()
    {
        GameObject hbParent = new GameObject("HealthBarUI");
        hbParent.transform.SetParent(_canvas.transform, false);
        RectTransform parentRt = hbParent.AddComponent<RectTransform>();
        parentRt.anchorMin = new Vector2(0.5f, 1f);
        parentRt.anchorMax = new Vector2(0.5f, 1f);
        parentRt.pivot = new Vector2(0.5f, 1f);
        parentRt.anchoredPosition = new Vector2(0f, -80f);
        parentRt.sizeDelta = new Vector2(400f, 50f);

        GameObject borderGO = new GameObject("HealthBorder");
        borderGO.transform.SetParent(hbParent.transform, false);
        _healthBorderImage = borderGO.AddComponent<Image>();
        _healthBorderImage.color = Color.white;
        RectTransform borderRt = borderGO.GetComponent<RectTransform>();
        borderRt.anchorMin = Vector2.zero;
        borderRt.anchorMax = Vector2.one;

        GameObject bgGO = new GameObject("HealthBackground");
        bgGO.transform.SetParent(borderGO.transform, false);
        var bgImg = bgGO.AddComponent<Image>();
        bgImg.color = new Color(0.12f, 0.12f, 0.12f, 1f);
        RectTransform bgRt = bgGO.GetComponent<RectTransform>();
        bgRt.anchorMin = Vector2.zero;
        bgRt.anchorMax = Vector2.one;
        bgRt.offsetMin = new Vector2(8f, 8f);
        bgRt.offsetMax = new Vector2(-8f, -8f);
        _healthBarBgRect = bgRt;

        GameObject fillGO = new GameObject("HealthFill");
        fillGO.transform.SetParent(bgGO.transform, false);
        _healthFillImage = fillGO.AddComponent<Image>();
        _healthFillImage.sprite = Resources.GetBuiltinResource<Sprite>("UI/Skin/UISprite.psd");
        _healthFillImage.color = Color.green;
        _healthFillImage.type = Image.Type.Filled;
        _healthFillImage.fillMethod = Image.FillMethod.Horizontal;
        _healthFillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
        _healthFillImage.fillAmount = 1f;

        RectTransform fillRt = fillGO.GetComponent<RectTransform>();
        fillRt.anchorMin = Vector2.zero;
        fillRt.anchorMax = Vector2.one;
        fillRt.offsetMin = new Vector2(10f, 10f);
        fillRt.offsetMax = new Vector2(-10f, -10f);

        GameObject hpTextGO = new GameObject("HP_Text");
        hpTextGO.transform.SetParent(bgGO.transform, false);
        _hpTextOnBar = hpTextGO.AddComponent<Text>();
        _hpTextOnBar.fontSize = 24;
        _hpTextOnBar.color = Color.white;
        _hpTextOnBar.alignment = TextAnchor.MiddleCenter;
        _hpTextOnBar.fontStyle = FontStyle.Bold;
        _hpTextOnBar.font = uiFont != null ? uiFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        var outline = hpTextGO.AddComponent<Outline>();
        outline.effectColor = Color.black;
        outline.effectDistance = new Vector2(2, -2);

        RectTransform textRt = hpTextGO.GetComponent<RectTransform>();
        textRt.anchorMin = Vector2.zero;
        textRt.anchorMax = Vector2.one;
        textRt.offsetMin = new Vector2(15, 0);
        textRt.offsetMax = new Vector2(-15, 0);

        GameObject markerGO = new GameObject("SkillThresholdMarker");
        markerGO.transform.SetParent(bgGO.transform, false);
        var markerImg = markerGO.AddComponent<Image>();
        markerImg.color = Color.red;
        _markerRect = markerGO.GetComponent<RectTransform>();
        _markerRect.sizeDelta = new Vector2(6f, bgRt.rect.height - 20f);
        _markerRect.anchorMin = new Vector2(0.5f, 0.5f);
        _markerRect.anchorMax = new Vector2(0.5f, 0.5f);
        _markerRect.pivot = new Vector2(0.5f, 0.5f);

        _skillThresholdNormalized = Mathf.Clamp01((float)skillDamage / enemyMaxHealth);

        // Ensure UI layout is updated so marker sizing/positions are correct
        Canvas.ForceUpdateCanvases();
    }

    private IEnumerator DelayedUpdateMarker()
    {
        yield return null;
        Canvas.ForceUpdateCanvases();
        UpdateHealthBarUI();
    }

    private void CreateButtons()
    {
        GameObject uiParent = new GameObject("UI_Buttons");
        uiParent.transform.SetParent(_canvas.transform, false);
        var parentRt = uiParent.AddComponent<RectTransform>();
        parentRt.anchorMin = Vector2.zero;
        parentRt.anchorMax = Vector2.one;
        parentRt.sizeDelta = Vector2.zero;

        // ====== CHỖ ĐÃ SỬA: dời hai nút sang bên phải bằng cách dùng Screen.width ======
        // Trước đây: new Vector2(500, 300) và new Vector2(800, 300)
        // Bây giờ: tính toán vị trí dựa trên Screen.width để đặt gần mép phải màn hình
        float rightMargin = 160f; // khoảng cách từ mép phải
        float spacing = 160f;    // khoảng cách giữa hai nút theo trục X
        Vector2 shootPos = new Vector2(Screen.width + Screen.width/6, Screen.height-Screen.height/4);
        Vector2 skillPos = new Vector2(Screen.width + Screen.width/6 - spacing, Screen.height - Screen.height/3);
        // ==============================================================================

        GameObject btnShoot = CreateUIButtonWithBorder("Button_Shoot", buttonShootSprite, shootPos);
        btnShoot.transform.SetParent(uiParent.transform, false);
        _shootButton = btnShoot.GetComponent<Button>();
        if (_shootButton != null) _shootButton.onClick.AddListener(OnShootButtonPressed);

        GameObject btnSkill = CreateUIButtonWithBorder("Button_Skill", buttonSkillSprite, skillPos);
        btnSkill.transform.SetParent(uiParent.transform, false);
        _skillButton = btnSkill.GetComponent<Button>();
        if (_skillButton != null) _skillButton.onClick.AddListener(OnSkillButtonPressed);

        // Ensure buttons are interactable initially
        if (_shootButton != null) _shootButton.interactable = true;
        if (_skillButton != null) _skillButton.interactable = true;

        // Debug logs to help diagnose missing buttons on device
        Debug.Log($"Buttons created. ShootButton: {_shootButton != null}, SkillButton: {_skillButton != null}");
    }

    private GameObject CreateUIButtonWithBorder(string name, Sprite sprite, Vector2 anchoredScreenPos)
    {
        GameObject root = new GameObject(name);
        var rtRoot = root.AddComponent<RectTransform>();
        rtRoot.sizeDelta = new Vector2(140, 80);
        rtRoot.anchorMin = new Vector2(0f, 0f);
        rtRoot.anchorMax = new Vector2(0f, 0f);
        rtRoot.pivot = new Vector2(0.5f, 0.5f);

        // Ensure canvas layout is up-to-date before converting screen point
        Canvas.ForceUpdateCanvases();
        RectTransform canvasRect = _canvas.GetComponent<RectTransform>();

        // Choose camera based on render mode
        Camera cam = (_canvas.renderMode == RenderMode.ScreenSpaceOverlay) ? null : _canvas.worldCamera;

        // Convert anchored screen position to local point in canvas
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, anchoredScreenPos, cam, out Vector2 localPoint);
        rtRoot.anchoredPosition = localPoint;

        GameObject border = new GameObject("Border");
        border.transform.SetParent(root.transform, false);
        var rtBorder = border.AddComponent<RectTransform>();
        rtBorder.anchorMin = Vector2.zero;
        rtBorder.anchorMax = Vector2.one;
        rtBorder.sizeDelta = Vector2.zero;
        var borderImg = border.AddComponent<Image>();
        borderImg.color = new Color(0.12f, 0.12f, 0.12f, 1f);
        borderImg.raycastTarget = true;

        GameObject inner = new GameObject("Icon");
        inner.transform.SetParent(border.transform, false);
        var rtInner = inner.AddComponent<RectTransform>();
        float padding = 10f;
        rtInner.anchorMin = Vector2.zero;
        rtInner.anchorMax = Vector2.one;
        rtInner.offsetMin = new Vector2(padding, padding);
        rtInner.offsetMax = new Vector2(-padding, -padding);
        var iconImg = inner.AddComponent<Image>();
        iconImg.sprite = sprite;
        iconImg.preserveAspect = true;
        iconImg.raycastTarget = false;

        var btn = root.AddComponent<Button>();
        btn.targetGraphic = borderImg;

        // Ensure the Image component used for the button graphic is enabled
        if (borderImg != null) borderImg.enabled = true;

        return root;
    }

    private void OnShootButtonPressed()
    {
        if (Time.time <= _nextShootTime || _gameEnded) return;
        _nextShootTime = Time.time + _shootCooldownTime;
        if (_shootButton != null) _shootButton.interactable = false;

        StartCoroutine(SpawnProjectileAfterDelay());
        if (_shootButton != null) StartCoroutine(ShootCooldownVisual());
        ProcessShootButtonEffect();
    }

    private void ProcessShootButtonEffect()
    {
        if (_enemyComp == null) return;

        int combinedThreshold = projectileDamage + skillDamage;
        if (_enemyComp.CurrentHealth > combinedThreshold)
        {
            Debug.Log($"Enemy HP is high ({_enemyComp.CurrentHealth}), temporary immunity activated after Shoot.");
        }
        else
        {
            // Giảm tốc độ để người chơi có thể nhìn thấy và phản ứng được
            _enemyComp.StartHighFrequencyDamage(Random.Range(100,200), 0.6f, 2);
            RecordHighFrequencyEvent();
            Debug.Log($"Enemy HP is low ({_enemyComp.CurrentHealth}), slower extra damage started after Shoot.");
        }
    }

    private void RecordHighFrequencyEvent()
    {
        float now = Time.time;
        _highFrequencyEvents.Add(now);
        _highFrequencyEvents.RemoveAll(evt => now - evt > _highFrequencyEventMemorySeconds);
    }

    private void CreateWinStreakUI()
    {
        GameObject streakGO = new GameObject("WinStreakDisplay");
        streakGO.transform.SetParent(_canvas.transform, false);
        RectTransform streakRt = streakGO.AddComponent<RectTransform>();
        streakRt.anchorMin = new Vector2(0.5f, 0f);
        streakRt.anchorMax = new Vector2(0.5f, 0f);
        streakRt.pivot = new Vector2(0.5f, 0f);
        streakRt.anchoredPosition = new Vector2(0f, 50f);
        streakRt.sizeDelta = new Vector2(400f, 60f);

        _winStreakText = streakGO.AddComponent<Text>();
        _winStreakText.text = "Streak: 0";
        _winStreakText.fontSize = 40;
        _winStreakText.fontStyle = FontStyle.Bold;
        _winStreakText.alignment = TextAnchor.MiddleCenter;
        _winStreakText.color = Color.white;
        _winStreakText.font = uiFont != null ? uiFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        var outline = streakGO.AddComponent<Outline>();
        outline.effectColor = Color.black;
        outline.effectDistance = new Vector2(2, -2);
    }

    private void UpdateWinStreakDisplay()
    {
        if (_winStreakText != null)
            _winStreakText.text = $"Streak: {_winStreak}";
    }

    private void UpdateHealthBarUI()
    {
        if (_enemyComp == null || _healthFillImage == null || _healthBarBgRect == null || _markerRect == null) return;

        _healthFillImage.fillAmount = Mathf.Clamp01((float)_enemyComp.CurrentHealth / _enemyComp.MaxHealth);

        float usableWidth = _healthBarBgRect.rect.width - 20f;
        float xFromLeft = _skillThresholdNormalized * usableWidth;
        float leftOffset = -_healthBarBgRect.rect.width * 0.5f + 10f;
        _markerRect.anchoredPosition = new Vector2(leftOffset + xFromLeft, 0f);
    }

    public float GetAdaptiveDamageMultiplier()
    {
        float averageInterval = 0f;
        if (_skillTimingIntervals.Count > 0)
        {
            foreach (float interval in _skillTimingIntervals)
                averageInterval += interval;
            averageInterval /= _skillTimingIntervals.Count;
        }
        else
        {
            averageInterval = _skillTimingThreshold;
        }

        float recentHighFreqCount = 0f;
        float now = Time.time;
        foreach (float evt in _highFrequencyEvents)
        {
            if (now - evt <= _highFrequencyEventMemorySeconds)
                recentHighFreqCount += 1f;
        }
        float highFreqPenalty = Mathf.Clamp01(recentHighFreqCount / 4f);
        float multiplier = 2.5f - (averageInterval / 1.5f) + highFreqPenalty * 0.5f;
        multiplier = Mathf.Clamp(multiplier, 1.0f, 2.0f);
        Debug.Log($"Adaptive multiplier: {multiplier:F2}x (avg interval: {averageInterval:F2}s, highfreq: {recentHighFreqCount})");
        return multiplier;
    }

    private IEnumerator ShootCooldownVisual()
    {
        _shootButton.interactable = false;
        yield return new WaitForSeconds(_shootCooldownTime);
        if (!_gameEnded) _shootButton.interactable = true;
    }

    private IEnumerator SpawnProjectileAfterDelay()
    {
        yield return new WaitForSeconds(spawnDelay);
        if (_playerGO == null || _enemyGO == null || _gameEnded) yield break;

        Vector3 spawnPos = _playerGO.transform.position;
        GameObject proj = new GameObject("Projectile_Runtime");
        proj.transform.SetParent(_projectileContainer.transform, false);
        proj.transform.position = spawnPos;

        var sr = proj.AddComponent<SpriteRenderer>();
        if (projectileSprite != null) sr.sprite = projectileSprite;
        else sr.color = new Color(1f, 0.5f, 0.5f, 1f);

        proj.AddComponent<BoxCollider2D>().isTrigger = true;
        var rb = proj.AddComponent<Rigidbody2D>();
        rb.gravityScale = 0f;
        rb.bodyType = RigidbodyType2D.Dynamic;

        var pb = proj.AddComponent<ProjectileBehaviour>();
        pb.damage = projectileDamage;
        pb.lifeTime = projectileLifeTime;
        pb.owner = this;
        pb.targetTag = "Enemy";

        Vector3 dir = (_enemyGO.transform.position - spawnPos).normalized;
        rb.linearVelocity = dir * projectileSpeed;
    }

    private void OnSkillButtonPressed()
    {
        if (_enemyComp == null || _gameEnded) return;
        if (Time.time <= _nextSkillTime) return; // kiểm tra cooldown
        _nextSkillTime = Time.time + skillCooldownTime;
        if (_skillButton != null) _skillButton.interactable = false;

        // Ghi lại thời gian bấm skill
        float timeSinceLastSkill = (float)(Time.timeAsDouble - _lastSkillPressTime);
        _lastSkillPressTime = Time.timeAsDouble;
        
        if (timeSinceLastSkill < _skillTimingThreshold && timeSinceLastSkill > 0.1f)
        {
            _skillTimingIntervals.Add(timeSinceLastSkill);
            if (_skillTimingIntervals.Count > 10)
                _skillTimingIntervals.RemoveAt(0);
            Debug.Log($"Skill timing interval: {timeSinceLastSkill:F2}s, pattern count: {_skillTimingIntervals.Count}");
        }

        _enemyComp.TakeDamage(skillDamage, true);
        _enemyComp.ShowDamagePopup(skillDamage, _canvas, uiFont);

        if (_skillButton != null) StartCoroutine(SkillCooldownVisual());
    }

    private IEnumerator SkillCooldownVisual()
    {
        _skillButton.interactable = false;
        yield return new WaitForSeconds(skillCooldownTime);
        if (!_gameEnded) _skillButton.interactable = true;
    }

    private class ProjectileBehaviour : MonoBehaviour
    {
        public int damage = 4000;
        public float lifeTime = 5f;
        public GameManager owner;
        public string targetTag = "Enemy";

        void Start() => StartCoroutine(AutoDestroy());

        private IEnumerator AutoDestroy()
        {
            yield return new WaitForSeconds(lifeTime);
            if (gameObject != null) Destroy(gameObject);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other.CompareTag(targetTag))
            {
                var enemy = other.GetComponent<EnemyComponent>();
                if (enemy != null)
                {
                    enemy.TakeDamage(damage, true);
                    enemy.ShowDamagePopup(damage, owner?._canvas, owner?.uiFont);
                }
                Destroy(gameObject);
            }
        }
    }
}
