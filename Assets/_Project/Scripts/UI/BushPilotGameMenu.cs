// BushPilotGameMenu_Styled.cs - Unity 6 / Input System / uGUI
// Replace your previous BushPilotGameMenu.cs with this file.
// Put it in Assets/_Project/Scripts/UI (NOT in Editor).
using System;
using System.Collections.Generic;
using BushPilot.Input;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BushPilot.UI
{
    [DefaultExecutionOrder(-100)]
    public sealed class BushPilotGameMenu : MonoBehaviour
    {
        private enum Screen { None, Pause, Main, Levels }

        private static BushPilotGameMenu instance;
        private Screen screen = Screen.None;

        private FlightInputAdapter flightInput;
        private Canvas canvas;
        private GameObject modalRoot;
        private GameObject pauseChip;
        private Text sceneCaption;
        private Text levelCounter;
        private Text levelName;
        private Button playSelectedButton;
        private readonly List<int> missionBuildIndexes = new List<int>();
        private int selectedLevel;
        private int lastGameplayBuildIndex = -1;
        private Font font;
        private CursorLockMode previousCursorLock;
        private bool previousCursorVisible;

        // Palette tuned to the existing HUD: light blue / steel blue / soft navy.
        private static readonly Color Overlay = RGBA(8, 22, 38, 178);
        private static readonly Color Card = RGBA(31, 54, 78, 246);
        private static readonly Color CardDark = RGBA(22, 39, 58, 250);
        private static readonly Color Accent = RGBA(142, 225, 255, 255);
        private static readonly Color AccentSoft = RGBA(112, 200, 235, 255);
        private static readonly Color AccentMute = RGBA(144, 183, 211, 255);
        private static readonly Color PrimaryButton = RGBA(136, 220, 248, 255);
        private static readonly Color PrimaryButtonHover = RGBA(169, 233, 255, 255);
        private static readonly Color SecondaryButton = RGBA(44, 73, 103, 245);
        private static readonly Color SecondaryButtonHover = RGBA(67, 103, 140, 255);
        private static readonly Color Line = RGBA(141, 218, 255, 255);
        private static readonly Color White = RGBA(242, 248, 255, 255);
        private static readonly Color TextDark = RGBA(18, 38, 55, 255);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (instance != null) return;
            GameObject go = new GameObject("BushPilot_GameMenu_Persistent");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<BushPilotGameMenu>();
        }

        private static Color RGBA(byte r, byte g, byte b, byte a = 255) => new Color32(r, g, b, a);

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }

            instance = this;
            DontDestroyOnLoad(gameObject);
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            BuildUi();
            SceneManager.sceneLoaded += OnSceneLoaded;
            EnsureEventSystem();
            RebindFlightInput();
            RefreshMissions();
            UpdateChip();
        }

        private void OnDestroy()
        {
            if (instance != this) return;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            UnbindFlightInput();
            Time.timeScale = 1f;
            AudioListener.pause = false;
            instance = null;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            CloseMenu(false);

            if (scene.buildIndex >= 0 && scene.name.StartsWith("Mission", StringComparison.OrdinalIgnoreCase))
                lastGameplayBuildIndex = scene.buildIndex;

            RefreshMissions();
            EnsureEventSystem();
            RebindFlightInput();
            UpdateChip();
        }

        private void Update()
        {
            if (flightInput == null && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                TogglePause();
        }

        private void RebindFlightInput()
        {
            UnbindFlightInput();
            flightInput = FindFirstObjectByType<FlightInputAdapter>();
            if (flightInput != null) flightInput.OnPauseTriggered += TogglePause;
        }

        private void UnbindFlightInput()
        {
            if (flightInput != null) flightInput.OnPauseTriggered -= TogglePause;
            flightInput = null;
        }

        private void EnsureEventSystem()
        {
            EventSystem es = FindFirstObjectByType<EventSystem>();
            if (es == null)
            {
                GameObject eventGo = new GameObject("GameMenu_EventSystem", typeof(EventSystem));
                es = eventGo.GetComponent<EventSystem>();
            }

            if (es.GetComponent<InputSystemUIInputModule>() == null)
            {
                StandaloneInputModule legacy = es.GetComponent<StandaloneInputModule>();
                if (legacy != null)
                {
                    legacy.enabled = false;
                    Destroy(legacy);
                }
                InputSystemUIInputModule uiInput = es.gameObject.AddComponent<InputSystemUIInputModule>();
                uiInput.AssignDefaultActions();
            }
        }

        private void TogglePause()
        {
            if (screen == Screen.None) Show(Screen.Pause);
            else if (screen == Screen.Pause) CloseMenu();
            else if (screen == Screen.Levels) Show(Screen.Main);
            else if (screen == Screen.Main) CloseMenu();
        }

        private void Show(Screen requested)
        {
            if (screen == Screen.None)
            {
                previousCursorLock = Cursor.lockState;
                previousCursorVisible = Cursor.visible;
            }

            screen = requested;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            RenderScreen();
            UpdateChip();
        }

        private void CloseMenu(bool restoreCursor = true)
        {
            bool wasOpen = screen != Screen.None;
            screen = Screen.None;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            if (modalRoot != null) modalRoot.SetActive(false);
            if (restoreCursor && wasOpen)
            {
                Cursor.lockState = previousCursorLock;
                Cursor.visible = previousCursorVisible;
            }
            UpdateChip();
        }

        private void RestartLevel()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.buildIndex < 0)
            {
                Debug.LogWarning("[BushPilot Menu] Add the current scene to Build Profiles before using Restart.");
                return;
            }
            LoadLevel(scene.buildIndex);
        }

        private void LoadLevel(int buildIndex)
        {
            if (buildIndex < 0 || buildIndex >= SceneManager.sceneCountInBuildSettings)
            {
                Debug.LogWarning("[BushPilot Menu] Scene not in Build Profiles.");
                return;
            }

            lastGameplayBuildIndex = buildIndex;
            CloseMenu();
            SceneManager.LoadScene(buildIndex);
        }

        private void StartOrContinue()
        {
            if (lastGameplayBuildIndex >= 0)
            {
                LoadLevel(lastGameplayBuildIndex);
                return;
            }
            if (missionBuildIndexes.Count > 0)
            {
                LoadLevel(missionBuildIndexes[0]);
                return;
            }
            Debug.LogWarning("[BushPilot Menu] No Mission scenes found. Add Mission01_TrainingValley to Build Profiles.");
        }

        private void QuitGame()
        {
            CloseMenu();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void RefreshMissions()
        {
            missionBuildIndexes.Clear();
            for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
            {
                string path = SceneUtility.GetScenePathByBuildIndex(i);
                string name = System.IO.Path.GetFileNameWithoutExtension(path);
                if (name.StartsWith("Mission", StringComparison.OrdinalIgnoreCase))
                    missionBuildIndexes.Add(i);
            }
            selectedLevel = Mathf.Clamp(selectedLevel, 0, Mathf.Max(0, missionBuildIndexes.Count - 1));
        }

        private void UpdateChip()
        {
            if (pauseChip != null) pauseChip.SetActive(screen == Screen.None);
        }

        private void BuildUi()
        {
            GameObject canvasGo = new GameObject("GameMenu_Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000;

            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            // Pause button positioned bottom-right above the existing HUD controls.
            pauseChip = CreateHudButton(canvasGo.transform, "PauseChip", "ПАУЗА", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-38f, 88f), new Vector2(170f, 48f), true, () => Show(Screen.Pause)).gameObject;

            modalRoot = CreatePanel("FullScreenOverlay", canvasGo.transform, Overlay);
            Stretch(modalRoot.GetComponent<RectTransform>());
            modalRoot.SetActive(false);
        }

        private void RenderScreen()
        {
            modalRoot.SetActive(true);
            for (int i = modalRoot.transform.childCount - 1; i >= 0; i--)
                Destroy(modalRoot.transform.GetChild(i).gameObject);

            GameObject cardShadow = CreatePanel("MenuShadow", modalRoot.transform, RGBA(10, 17, 27, 120));
            RectTransform shadowRt = cardShadow.GetComponent<RectTransform>();
            shadowRt.anchorMin = shadowRt.anchorMax = new Vector2(0.5f, 0.5f);
            shadowRt.pivot = new Vector2(0.5f, 0.5f);
            shadowRt.anchoredPosition = new Vector2(0, -8);
            shadowRt.sizeDelta = screen == Screen.Levels ? new Vector2(650, 610) : new Vector2(650, 560);

            GameObject card = CreatePanel("MenuCard", modalRoot.transform, Card);
            RectTransform rt = card.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = screen == Screen.Levels ? new Vector2(650, 610) : new Vector2(650, 560);

            AddBorder(card.transform, rt.sizeDelta, Line);

            GameObject header = CreatePanel("HeaderStrip", card.transform, CardDark);
            RectTransform headerRt = header.GetComponent<RectTransform>();
            headerRt.anchorMin = new Vector2(0f, 1f);
            headerRt.anchorMax = new Vector2(1f, 1f);
            headerRt.pivot = new Vector2(0.5f, 1f);
            headerRt.anchoredPosition = Vector2.zero;
            headerRt.sizeDelta = new Vector2(0, 74);

            CreateLabel(header.transform, "Brand", "BUSH PILOT", 23, Accent, new Vector2(0.5f, 0.5f), new Vector2(0, 0), new Vector2(250, 30), TextAnchor.MiddleCenter, FontStyle.Bold);
            sceneCaption = CreateLabel(card.transform, "SceneCaption", HumanizeSceneName(SceneManager.GetActiveScene().name), 17, AccentMute, new Vector2(0.5f, 1f), new Vector2(0, -99), new Vector2(520, 28), TextAnchor.MiddleCenter, FontStyle.Normal);

            string title = screen == Screen.Pause ? "Пауза" : screen == Screen.Main ? "Главное меню" : "Выбор уровня";
            string subtitle = screen == Screen.Pause ? "Полёт приостановлен" : screen == Screen.Main ? "Управление полётами и миссиями" : "Выбери доступную миссию";

            CreateLabel(card.transform, "Title", title, 42, White, new Vector2(0.5f, 1f), new Vector2(0, -152), new Vector2(560, 56), TextAnchor.MiddleCenter, FontStyle.Bold);
            CreateLabel(card.transform, "SubTitle", subtitle, 20, AccentMute, new Vector2(0.5f, 1f), new Vector2(0, -196), new Vector2(540, 30), TextAnchor.MiddleCenter, FontStyle.Normal);

            Button closeX = CreateHudButton(card.transform, "CloseX", "×", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-20, -18), new Vector2(44, 36), false, () => CloseMenu());
            Text closeLabel = closeX.GetComponentInChildren<Text>();
            if (closeLabel != null) closeLabel.fontSize = 24;

            if (screen == Screen.Pause)
            {
                CreateMenuButton(card.transform, "Продолжить", new Vector2(0, -280), true, () => CloseMenu());
                CreateMenuButton(card.transform, "Начать заново", new Vector2(0, -350), false, RestartLevel);
                CreateMenuButton(card.transform, "Главное меню", new Vector2(0, -420), false, () => Show(Screen.Main));
                CreateMenuButton(card.transform, "Выход из игры", new Vector2(0, -490), false, QuitGame);
            }
            else if (screen == Screen.Main)
            {
                CreateMenuButton(card.transform, "Играть", new Vector2(0, -280), true, StartOrContinue);
                CreateMenuButton(card.transform, "Выбор уровней", new Vector2(0, -350), false, () => { RefreshMissions(); Show(Screen.Levels); });
                CreateMenuButton(card.transform, "Вернуться в игру", new Vector2(0, -420), false, () => CloseMenu());
                CreateMenuButton(card.transform, "Выход из игры", new Vector2(0, -490), false, QuitGame);
            }
            else
            {
                levelName = CreateLabel(card.transform, "LevelName", "", 28, White, new Vector2(0.5f, 1f), new Vector2(0, -285), new Vector2(520, 70), TextAnchor.MiddleCenter, FontStyle.Bold);
                levelCounter = CreateLabel(card.transform, "LevelCounter", "", 18, AccentMute, new Vector2(0.5f, 1f), new Vector2(0, -335), new Vector2(350, 24), TextAnchor.MiddleCenter, FontStyle.Normal);

                CreateLevelArrow(card.transform, "Prev", "‹", new Vector2(-135, -400), () => ChangeLevel(-1));
                CreateLevelArrow(card.transform, "Next", "›", new Vector2(135, -400), () => ChangeLevel(1));
                playSelectedButton = CreateMenuButton(card.transform, "Начать миссию", new Vector2(0, -475), true, () =>
                {
                    if (missionBuildIndexes.Count > 0)
                        LoadLevel(missionBuildIndexes[selectedLevel]);
                });
                CreateMenuButton(card.transform, "Назад", new Vector2(0, -545), false, () => Show(Screen.Main), new Vector2(250, 52));
                RefreshLevelPicker();
            }
        }

        private void ChangeLevel(int delta)
        {
            if (missionBuildIndexes.Count == 0) return;
            selectedLevel = (selectedLevel + delta + missionBuildIndexes.Count) % missionBuildIndexes.Count;
            RefreshLevelPicker();
        }

        private void RefreshLevelPicker()
        {
            if (levelName == null || levelCounter == null) return;

            if (missionBuildIndexes.Count == 0)
            {
                levelName.text = "Сцены миссий ещё не добавлены";
                levelCounter.text = "Добавь Mission01_TrainingValley в Build Profiles";
                if (playSelectedButton != null) playSelectedButton.interactable = false;
                return;
            }

            int build = missionBuildIndexes[selectedLevel];
            string path = SceneUtility.GetScenePathByBuildIndex(build);
            string rawName = System.IO.Path.GetFileNameWithoutExtension(path).Replace('_', ' ');
            levelName.text = rawName;
            levelCounter.text = $"Миссия {selectedLevel + 1} / {missionBuildIndexes.Count}";
            if (playSelectedButton != null) playSelectedButton.interactable = true;
        }

        private string HumanizeSceneName(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "TRAINING FLIGHT • MOUNTAIN VALLEY";

            string name = raw.Replace('_', ' ').Trim();
            if (name.StartsWith("Mission01", StringComparison.OrdinalIgnoreCase))
                return "TRAINING FLIGHT • MOUNTAIN VALLEY";
            if (name.StartsWith("Mission02", StringComparison.OrdinalIgnoreCase))
                return "MISSION 02 • NEXT ROUTE";
            return name.ToUpperInvariant();
        }

        private GameObject CreatePanel(string name, Transform parent, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Image img = go.GetComponent<Image>();
            img.color = color;
            return go;
        }

        private void AddBorder(Transform parent, Vector2 size, Color color)
        {
            float thickness = 2f;
            CreateEdge(parent, "Top", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, 0), new Vector2(size.x, thickness), color);
            CreateEdge(parent, "Bottom", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 0), new Vector2(size.x, thickness), color);
            CreateEdge(parent, "Left", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0, 0), new Vector2(thickness, size.y), color);
            CreateEdge(parent, "Right", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0, 0), new Vector2(thickness, size.y), color);
        }

        private void CreateEdge(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size, Color color)
        {
            GameObject go = CreatePanel(name, parent, color);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        private Button CreateMenuButton(Transform parent, string text, Vector2 anchoredPos, bool primary, Action callback, Vector2? sizeOverride = null)
        {
            Vector2 size = sizeOverride ?? new Vector2(430, 54);
            GameObject buttonObj = CreatePanel("Button_" + text, parent, primary ? PrimaryButton : SecondaryButton);
            RectTransform rt = buttonObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            if (!primary)
                AddBorder(buttonObj.transform, size, Line);

            Button button = buttonObj.AddComponent<Button>();
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = primary ? PrimaryButtonHover : SecondaryButtonHover;
            colors.pressedColor = primary ? AccentSoft : RGBA(76, 114, 150, 255);
            colors.selectedColor = colors.highlightedColor;
            colors.disabledColor = RGBA(88, 104, 117, 255);
            button.colors = colors;
            button.targetGraphic = buttonObj.GetComponent<Image>();
            button.onClick.AddListener(() => callback());

            CreateLabel(buttonObj.transform, "Label", text, 22, primary ? TextDark : White, new Vector2(0.5f, 0.5f), Vector2.zero, size, TextAnchor.MiddleCenter, FontStyle.Bold);
            return button;
        }

        private Button CreateLevelArrow(Transform parent, string name, string arrow, Vector2 anchoredPos, Action callback)
        {
            GameObject buttonObj = CreatePanel(name, parent, SecondaryButton);
            RectTransform rt = buttonObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = new Vector2(90, 52);
            AddBorder(buttonObj.transform, new Vector2(90, 52), Line);

            Button button = buttonObj.AddComponent<Button>();
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = SecondaryButtonHover;
            colors.pressedColor = RGBA(76, 114, 150, 255);
            colors.selectedColor = SecondaryButtonHover;
            colors.disabledColor = RGBA(88, 104, 117, 255);
            button.colors = colors;
            button.targetGraphic = buttonObj.GetComponent<Image>();
            button.onClick.AddListener(() => callback());

            CreateLabel(buttonObj.transform, "Arrow", arrow, 28, White, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(90, 52), TextAnchor.MiddleCenter, FontStyle.Bold);
            return button;
        }

        private Button CreateHudButton(Transform parent, string name, string text, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 size, bool primary, Action callback)
        {
            GameObject buttonObj = CreatePanel(name, parent, primary ? RGBA(120, 210, 240, 230) : RGBA(42, 63, 87, 228));
            RectTransform rt = buttonObj.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = anchorMin == anchorMax ? new Vector2(anchorMin.x, anchorMin.y) : new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            AddBorder(buttonObj.transform, size, primary ? RGBA(226, 247, 255, 255) : Line);

            Button button = buttonObj.AddComponent<Button>();
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = primary ? PrimaryButtonHover : SecondaryButtonHover;
            colors.pressedColor = primary ? AccentSoft : RGBA(76, 114, 150, 255);
            colors.selectedColor = colors.highlightedColor;
            colors.disabledColor = RGBA(88, 104, 117, 255);
            button.colors = colors;
            button.targetGraphic = buttonObj.GetComponent<Image>();
            button.onClick.AddListener(() => callback());

            CreateLabel(buttonObj.transform, "Text", text, 20, primary ? TextDark : White, new Vector2(0.5f, 0.5f), Vector2.zero, size, TextAnchor.MiddleCenter, FontStyle.Bold);
            return button;
        }

        private Text CreateLabel(Transform parent, string name, string content, int size, Color color, Vector2 anchor, Vector2 anchoredPos, Vector2 dims, TextAnchor alignment, FontStyle style)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = dims;

            Text txt = go.GetComponent<Text>();
            txt.font = font;
            txt.text = content;
            txt.fontSize = size;
            txt.color = color;
            txt.alignment = alignment;
            txt.fontStyle = style;
            txt.raycastTarget = false;
            txt.resizeTextForBestFit = true;
            txt.resizeTextMinSize = Mathf.Max(13, size - 6);
            txt.resizeTextMaxSize = size;
            return txt;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}
