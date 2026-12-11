using BushPilot.Cargo;
using BushPilot.Flight;
using BushPilot.Input;
using BushPilot.Missions;
using BushPilot.Progression;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BushPilot.UI
{
    /// <summary>
    /// Minimalist Title Screen + Interactive Sectional Dispatch Map + Hangar Upgrades + Pause Menu.
    /// Starts the game on a live 3D golden-hour orbit of the Cessna 172 with razor-sharp typography.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class BushPilotGameMenu : MonoBehaviour
    {
        private enum Screen { None, Title, Dispatch, Hangar, Controls, Pause }

        private static BushPilotGameMenu _instance;
        private Screen _screen = Screen.None;

        private AircraftController _aircraft;
        private FlightCameraController _camController;
        private FlightInputAdapter _flightInput;
        private PrototypeHUD _hud;
        private CargoBay _cargoBay;
        private FuelSystem _fuel;
        private MissionManager _missionManager;

        private GameObject _menuRoot;
        private GameObject _pauseChip;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (_instance != null) return;
            GameObject go = new GameObject("BushPilot_GameMenu_Persistent");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<BushPilotGameMenu>();
        }

        private void Awake()
        {
            if (_instance != null && _instance != this) { Destroy(gameObject); return; }
            _instance = this;
            DontDestroyOnLoad(gameObject);

            BuildBaseCanvas();
            SceneManager.sceneLoaded += OnSceneLoaded;
            PilotProgression.OnProgressionChanged += RefreshIfOpen;
        }

        private void Start() => BindSceneAndOpenTitle();

        private void OnDestroy()
        {
            if (_instance != this) return;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            PilotProgression.OnProgressionChanged -= RefreshIfOpen;
            if (_flightInput != null) _flightInput.OnPauseTriggered -= TogglePause;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            _instance = null;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => BindSceneAndOpenTitle();

        private void BindSceneAndOpenTitle()
        {
            EnsureEventSystem();
            if (_flightInput != null) _flightInput.OnPauseTriggered -= TogglePause;

            _aircraft = FindFirstObjectByType<AircraftController>();
            _camController = FindFirstObjectByType<FlightCameraController>();
            _hud = FindFirstObjectByType<PrototypeHUD>();
            _missionManager = FindFirstObjectByType<MissionManager>();
            if (_aircraft != null)
            {
                _cargoBay = _aircraft.GetComponent<CargoBay>();
                _fuel = _aircraft.GetComponent<FuelSystem>();
                _flightInput = _aircraft.Input;
            }
            if (_flightInput == null) _flightInput = FindFirstObjectByType<FlightInputAdapter>();
            if (_flightInput != null) _flightInput.OnPauseTriggered += TogglePause;

            Show(Screen.Title);
        }

        private void Update()
        {
            if (_flightInput == null && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                TogglePause();
        }

        public void OpenMainMenu() => Show(Screen.Title);
        public void OpenDispatchMap() => Show(Screen.Dispatch);

        private void TogglePause()
        {
            if (_screen == Screen.None) Show(Screen.Pause);
            else if (_screen == Screen.Pause) ResumeFlight();
            else if (_screen != Screen.Title) Show(Screen.Title);
        }

        private void Show(Screen target)
        {
            _screen = target;
            bool isPause = target == Screen.Pause;
            bool isOrbit = !isPause && target != Screen.None;

            Time.timeScale = isPause ? 0f : 1f;
            AudioListener.pause = isPause;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (_aircraft != null) _aircraft.IsControlsLocked = true;
            if (_camController != null) _camController.IsMenuOrbitMode = isOrbit;
            if (_hud != null) _hud.SetHudVisible(false);
            if (_pauseChip != null) _pauseChip.SetActive(false);

            RenderScreen();
        }

        private void ResumeFlight()
        {
            _screen = Screen.None;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            if (_menuRoot != null) _menuRoot.SetActive(false);
            if (_pauseChip != null) _pauseChip.SetActive(true);
            if (_aircraft != null) _aircraft.IsControlsLocked = false;
            if (_camController != null) _camController.IsMenuOrbitMode = false;
            if (_hud != null) _hud.SetHudVisible(true);
        }

        private void LaunchContractToAirstrip(int destAirstripIndex)
        {
            _missionManager?.LaunchSelectedContract(destAirstripIndex);
            ResumeFlight();
        }

        private void RefreshIfOpen()
        {
            if (_screen == Screen.Dispatch || _screen == Screen.Hangar) RenderScreen();
        }

        private void BuildBaseCanvas()
        {
            Canvas canvas = HudElementFactory.CreateOverlayCanvas(transform, "GameMenu_Canvas", 1000);
            _pauseChip = MenuUiFactory.CreateButton(
                canvas.transform, "MENU [ESC]", new Vector2(1f, 1f),
                new Vector2(-84f, -28f), new Vector2(132f, 34f), false, () => Show(Screen.Pause), 13).gameObject;
            _pauseChip.SetActive(false);

            _menuRoot = MenuUiFactory.CreatePanel("MenuRoot", canvas.transform, Color.clear);
            MenuUiFactory.Stretch(_menuRoot.GetComponent<RectTransform>());
            _menuRoot.SetActive(false);
        }

        private void RenderScreen()
        {
            _menuRoot.SetActive(true);
            for (int i = _menuRoot.transform.childCount - 1; i >= 0; i--)
                Destroy(_menuRoot.transform.GetChild(i).gameObject);

            _menuRoot.GetComponent<Image>().color = _screen == Screen.Title ? Color.clear : MenuUiFactory.Scrim;

            if (_screen == Screen.Title) RenderMinimalistTitle();
            else if (_screen == Screen.Dispatch)
                DispatchMapView.Render(_menuRoot.transform, _missionManager?.Network, _cargoBay, _fuel,
                    LaunchContractToAirstrip, RenderScreen, () => Show(Screen.Title));
            else if (_screen == Screen.Hangar) RenderHangar();
            else if (_screen == Screen.Controls) RenderControls();
            else RenderPause();
        }

        private void RenderMinimalistTitle()
        {
            // Clean Firewatch/MSFS style: floating HD Winged Logo + 4 crisp buttons, NO heavy dark box!
            Vector2 leftMid = new Vector2(0f, 0.5f);
            MenuUiFactory.CreateSpriteRect(_menuRoot.transform, "BushPilotLogo", MenuUiFactory.LoadMenuSprite("menu_logo_bushpilot"),
                leftMid, new Vector2(300f, 195f), new Vector2(540f, 170f));

            MenuUiFactory.CreateButton(_menuRoot.transform, "PLAY  •  DISPATCH MAP", leftMid, new Vector2(260f, 30f), new Vector2(360f, 56f), true, () => Show(Screen.Dispatch), 18);
            MenuUiFactory.CreateButton(_menuRoot.transform, $"HANGAR UPGRADES  (${PilotProgression.BankBalance})", leftMid, new Vector2(260f, -40f), new Vector2(360f, 48f), false, () => Show(Screen.Hangar), 16);
            MenuUiFactory.CreateButton(_menuRoot.transform, "FLIGHT CONTROLS", leftMid, new Vector2(260f, -100f), new Vector2(360f, 48f), false, () => Show(Screen.Controls), 16);
            MenuUiFactory.CreateButton(_menuRoot.transform, "QUIT TO DESKTOP", leftMid, new Vector2(260f, -160f), new Vector2(360f, 46f), false, QuitGame, 15);
        }

        private void RenderHangar()
        {
            RectTransform card = CreateCenterModal(560f, 460f, $"HANGAR UPGRADES  •  BANK ${PilotProgression.BankBalance}");
            HangarUpgradeType[] types = { HangarUpgradeType.TurboProp, HangarUpgradeType.CargoStraps, HangarUpgradeType.AuxFuelTank };
            Vector2 top = new Vector2(0.5f, 1f);

            for (int i = 0; i < types.Length; i++)
            {
                HangarUpgradeType u = types[i];
                bool owned = PilotProgression.IsOwned(u);
                string tag = owned ? "<color=#55FF88>[INSTALLED]</color>" : $"<color=#FFCC44>BUY ${PilotProgression.GetCost(u)}</color>";
                Color bg = owned ? new Color(0.09f, 0.28f, 0.16f, 0.95f) : MenuUiFactory.CardBg;
                MenuUiFactory.CreateButton(card, $"{PilotProgression.GetTitle(u)}   {tag}", top,
                    new Vector2(0f, -140f - i * 74f), new Vector2(480f, 58f), false, () => PilotProgression.TryPurchase(u), 15, TextAnchor.MiddleLeft, bg);
            }
            MenuUiFactory.CreateButton(card, "◀  BACK", top, new Vector2(0f, -395f), new Vector2(260f, 48f), true, () => Show(Screen.Title), 16);
        }

        private void RenderControls()
        {
            RectTransform card = CreateCenterModal(600f, 490f, "PILOT CONTROLS (KEYBOARD / LOGITECH 3D PRO)");
            string body =
                "• Pitch (Nose Down / Up):     W / S   or  Stick Y\n" +
                "• Roll (Bank Left / Right):   A / D   or  Stick X\n" +
                "• Yaw / Ground Steering:      Q / E   or  Stick Twist\n" +
                "• Throttle (Eco = 65%):       R / F   or  Base Slider\n" +
                "• Flaps (0° / 15° / 30°):     V       or  Button 2\n" +
                "• Parachute Cargo Drop:       G       or  Button 4\n" +
                "• Switch Camera (4 Views):    C       or  Button 3\n" +
                "• Wheel Brakes:               SPACE   or  Trigger\n" +
                "• Quick Reset / Menu:         T  /  ESC";

            MenuUiFactory.CreateCrispText(card, "Body", body, 15, MenuUiFactory.Cream,
                new Vector2(0.5f, 1f), new Vector2(0f, -245f), new Vector2(520f, 290f), FontStyle.Normal, TextAnchor.UpperLeft, false);
            MenuUiFactory.CreateButton(card, "◀  BACK", new Vector2(0.5f, 1f), new Vector2(0f, -430f), new Vector2(260f, 48f), true, () => Show(Screen.Title), 16);
        }

        private void RenderPause()
        {
            RectTransform card = CreateCenterModal(440f, 380f, "FLIGHT PAUSED");
            Vector2 top = new Vector2(0.5f, 1f);
            MenuUiFactory.CreateButton(card, "RESUME FLIGHT", top, new Vector2(0f, -125f), new Vector2(360f, 50f), true, ResumeFlight, 16);
            MenuUiFactory.CreateButton(card, "DISPATCH MAP / NEW LEG", top, new Vector2(0f, -188f), new Vector2(360f, 46f), false, () => Show(Screen.Dispatch), 15);
            MenuUiFactory.CreateButton(card, "TITLE SCREEN", top, new Vector2(0f, -246f), new Vector2(360f, 46f), false, () => Show(Screen.Title), 15);
            MenuUiFactory.CreateButton(card, "QUIT", top, new Vector2(0f, -304f), new Vector2(360f, 46f), false, QuitGame, 15);
        }

        private RectTransform CreateCenterModal(float w, float h, string title)
        {
            RectTransform rt = MenuUiFactory.CreatePanel("Modal", _menuRoot.transform, MenuUiFactory.GlassDark).GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(w, h);
            Outline o = rt.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0.95f, 0.68f, 0.20f, 0.5f);
            o.effectDistance = new Vector2(2f, -2f);
            MenuUiFactory.CreateCrispText(rt, "Title", title, 20, MenuUiFactory.Gold, new Vector2(0.5f, 1f), new Vector2(0f, -44f), new Vector2(w - 48f, 34f), FontStyle.Bold, TextAnchor.MiddleCenter);
            return rt;
        }

        private static void EnsureEventSystem()
        {
            EventSystem es = FindFirstObjectByType<EventSystem>();
            if (es == null) es = new GameObject("GameMenu_EventSystem", typeof(EventSystem)).GetComponent<EventSystem>();
            if (es.GetComponent<InputSystemUIInputModule>() == null)
            {
                StandaloneInputModule legacy = es.GetComponent<StandaloneInputModule>();
                if (legacy != null) Destroy(legacy);
                es.gameObject.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }
        }

        private void QuitGame()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
