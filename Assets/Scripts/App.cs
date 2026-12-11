using BrickGame.Core;
using BrickGame.Data;
using BrickGame.Game;
using BrickGame.Screens;
using BrickGame.UI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BrickGame
{
    /// <summary>
    /// Точка входу та перемикач екранів: головне меню, вибір рівня, налаштування, гра, редактор.
    /// Створюється автоматично під час запуску, тому сцена не потребує ручного налаштування.
    /// </summary>
    public class App : MonoBehaviour
    {
        public const string Title = "ARKANOID";
        public const string Subtitle = "аркада з редактором рівнів";

        public static App I { get; private set; }

        public GameConfig Config { get; private set; }
        public RecordTable Records { get; private set; }
        public AudioHub Audio { get; private set; }
        public Dialogs Dialogs { get; private set; }
        public Canvas Canvas { get; private set; }
        public Camera Cam { get; private set; }

        GameObject _screen;       // корінь поточного екрана інтерфейсу
        GameSession _session;     // активна гра, якщо є

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (I != null) return;
            var go = new GameObject("App");
            DontDestroyOnLoad(go);
            go.AddComponent<App>();
        }

        void Awake()
        {
            I = this;
            Application.targetFrameRate = 120;
            QualitySettings.vSyncCount = 1;

            SetupCamera();
            SetupPostFx();
            SetupBackdrop();
            SetupScanlines();
            Canvas = UIKit.CreateCanvas();
            DontDestroyOnLoad(Canvas.gameObject);
            Dialogs = Dialogs.Create(Canvas);

            Audio = gameObject.AddComponent<AudioHub>();
            UIKit.ClickSound = () => Audio.Play(Sfx.Click);

            Config = Storage.LoadConfig(out string warning);
            Records = Storage.LoadRecords(out string recordsWarning);
            if (recordsWarning != null) warning = warning == null ? recordsWarning : warning + "\n" + recordsWarning;
            ApplyConfig(false);

            ShowMainMenu();
            if (warning != null) Dialogs.Message("Помилка читання файлу", warning, true);
        }

        void SetupCamera()
        {
            Cam = Camera.main;
            if (Cam == null)
            {
                var go = new GameObject("Main Camera") { tag = "MainCamera" };
                Cam = go.AddComponent<Camera>();
                go.AddComponent<AudioListener>();
            }
            DontDestroyOnLoad(Cam.gameObject);
            Cam.orthographic = true;
            Cam.transform.position = new Vector3(0, 0, -10);
            Cam.clearFlags = CameraClearFlags.SolidColor;
            Cam.backgroundColor = Palette.Background;
            if (FindFirstObjectByType<AudioListener>() == null) Cam.gameObject.AddComponent<AudioListener>();

            // 2D-рендерер URP освітлює спрайти — потрібне глобальне джерело світла.
            // Загальне світло трохи приглушене, щоб точкові вогні (куля, лазери, бонуси) помітно підсвічували поле.
            var global = FindFirstObjectByType<Light2D>();
            if (global == null)
            {
                global = new GameObject("Global Light 2D").AddComponent<Light2D>();
                global.lightType = Light2D.LightType.Global;
            }
            global.intensity = MenuLight;
            GlobalLight = global;
            DontDestroyOnLoad(global.gameObject);
        }

        /// <summary>Загальне 2D-світло. Під час гри <see cref="GameSession"/> приглушує його (темне поле).</summary>
        public Light2D GlobalLight { get; private set; }
        public const float MenuLight = 0.7f;

        /// <summary>
        /// Пост-обробка URP — «сучасний шар» поверх піксельної графіки: світіння яскравих об'єктів (Bloom),
        /// сильна віньєтка, зерно плівки, легке розходження кольорів по краях і приглушена насиченість —
        /// разом це дає відчуття старого екрана. На інтерфейс не впливає (сканлайни для нього — окремий шар).
        /// </summary>
        void SetupPostFx()
        {
            Cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            var go = new GameObject("PostFx");
            DontDestroyOnLoad(go);
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.8f);
            bloom.intensity.Override(0.9f);
            bloom.scatter.Override(0.65f);
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.46f);
            vignette.smoothness.Override(0.42f);
            var grain = profile.Add<FilmGrain>(true);
            grain.type.Override(FilmGrainLookup.Medium3);
            grain.intensity.Override(0.35f);
            grain.response.Override(0.75f);
            var chroma = profile.Add<ChromaticAberration>(true);
            chroma.intensity.Override(0.18f);
            var color = profile.Add<ColorAdjustments>(true);
            color.saturation.Override(-12f);
            color.contrast.Override(12f);
            volume.sharedProfile = profile;
        }

        /// <summary>Сканлайни старого екрана поверх усього, включно з інтерфейсом (кліки не перехоплюють).</summary>
        void SetupScanlines()
        {
            var go = new GameObject("Scanlines");
            DontDestroyOnLoad(go);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000;
            var img = new GameObject("Lines").AddComponent<UnityEngine.UI.RawImage>();
            img.transform.SetParent(go.transform, false);
            img.texture = Gfx.Scanlines;
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            _scanlines = img;
        }

        UnityEngine.UI.RawImage _scanlines;

        // паралакс-фон: два шари піксельних зірок, що повільно пливуть вниз з різною швидкістю
        Transform[][] _starLayers;
        static readonly float[] StarSpeeds = { 0.12f, 0.32f };
        const float SkyHeight = 10.8f;

        void SetupBackdrop()
        {
            var root = new GameObject("Backdrop");
            DontDestroyOnLoad(root);
            _starLayers = new Transform[2][];
            for (int layer = 0; layer < 2; layer++)
            {
                var sprite = Gfx.Stars(17 + layer * 31, layer == 0 ? 160 : 60);
                // замість зірок — пил, що повільно осідає в темряві
                var tint = layer == 0 ? new Color(0.45f, 0.4f, 0.34f, 0.35f) : new Color(0.75f, 0.68f, 0.55f, 0.5f);
                _starLayers[layer] = new Transform[2];
                for (int copy = 0; copy < 2; copy++)
                {
                    var sr = Gfx.Sprite2D("Stars", root.transform, sprite, tint, new Vector2(19.2f, SkyHeight), -100 + layer);
                    _starLayers[layer][copy] = sr.transform;
                }
            }
        }

        void Update()
        {
            if (_starLayers == null) return;
            for (int layer = 0; layer < _starLayers.Length; layer++)
            {
                float offset = Time.unscaledTime * StarSpeeds[layer] % SkyHeight;
                // зсув кратний «пікселю» шару (0,1), щоб зірки не мерехтіли
                offset = Mathf.Round(offset * 10f) / 10f;
                _starLayers[layer][0].position = new Vector3(0, -offset, 0);
                _starLayers[layer][1].position = new Vector3(0, -offset + SkyHeight, 0);
            }
        }

        void LateUpdate()
        {
            // Поле шириною 19,2 та висотою 10,8 одиниці завжди повністю в кадрі.
            float aspect = Screen.width / (float)Mathf.Max(1, Screen.height);
            Cam.orthographicSize = Mathf.Max(5.4f, 9.6f / aspect);
            // темний сканлайн кожні 4 пікселі екрана (на 4K — кожні 8, щоб смуги не зливалися)
            if (_scanlines != null)
            {
                float s = Mathf.Max(1f, Mathf.Round(Screen.height / 1080f));
                _scanlines.uvRect = new Rect(0, 0, 1, Screen.height / (4f * s));
            }
        }

        // ---------- налаштування ----------

        public void ApplyConfig(bool video)
        {
            Audio.Apply(Config);
            if (!video || Application.isEditor) return;
            FullScreenMode mode;
            switch (Config.screenMode)
            {
                case 0: mode = FullScreenMode.ExclusiveFullScreen; break;
                case 1: mode = FullScreenMode.FullScreenWindow; break;
                default: mode = FullScreenMode.Windowed; break;
            }
            Screen.SetResolution(Config.width, Config.height, mode);
        }

        public void SaveConfig()
        {
            string error = Storage.SaveConfig(Config);
            if (error != null) Dialogs.Message("Помилка запису", "Налаштування не збережено: " + error, true);
        }

        public void SaveRecords()
        {
            string error = Storage.SaveRecords(Records);
            if (error != null) Dialogs.Message("Помилка запису", "Таблицю рекордів не збережено: " + error, true);
        }

        // ---------- навігація ----------

        void Clear()
        {
            Time.timeScale = 1f;
            if (_session != null) { Destroy(_session.gameObject); _session = null; }
            if (_screen != null) { Destroy(_screen); _screen = null; }
        }

        public RectTransform NewScreen(string name)
        {
            var rt = UIKit.Node(name, Canvas.transform);
            rt.Stretch();
            rt.SetAsFirstSibling(); // діалоги лишаються зверху
            _screen = rt.gameObject;
            return rt;
        }

        public void ShowMainMenu() { Clear(); MainMenuScreen.Build(this); }
        public void ShowLevelSelect(bool customTab = false) { Clear(); LevelSelectScreen.Build(this, customTab); }
        public void ShowSettings() { Clear(); SettingsScreen.Build(this); }
        public EditorScreen ShowEditor(LevelData level = null) { Clear(); return EditorScreen.Build(this, level); }

        /// <summary>Запуск рівня. <paramref name="returnToEditor"/> — режим Play Test із редактора.</summary>
        public void StartLevel(LevelData level, bool custom, int defaultIndex = -1, LevelData returnToEditor = null, SaveGame resume = null)
        {
            Clear();
            var go = new GameObject("GameSession");
            _session = go.AddComponent<GameSession>();
            _session.Begin(this, level, custom, defaultIndex, returnToEditor, resume);
        }

        /// <summary>Список збережень (Load): вибір файлу та продовження гри з нього.</summary>
        public void ContinueSavedGame()
        {
            Dialogs.Pick("Завантаження гри", Storage.ListSaves(), "Збережених ігор ще немає.", LoadSavedGame, DescribeSave);
        }

        public void LoadSavedGame(string name)
        {
            var r = Storage.LoadProgress(name);
            if (!r.Ok)
            {
                Dialogs.Message("Помилка читання файлу", $"Збереження «{name}» не завантажено: {r.Error}", true);
                return;
            }
            StartLevel(r.Value.level, r.Value.custom, r.Value.defaultIndex, null, r.Value);
        }

        /// <summary>Підпис збереження у списку: назва файлу та короткі відомості про прогрес.</summary>
        static string DescribeSave(string name)
        {
            var r = Storage.LoadProgress(name);
            if (!r.Ok) return $"{name}\n<color=#{ColorUtility.ToHtmlStringRGB(Palette.Danger)}>файл пошкоджено</color>";
            var s = r.Value;
            int t = Mathf.FloorToInt(s.time);
            // піксельний шрифт широкий, тому деталі — у два короткі рядки приглушеним кольором
            return $"{name}\n<color=#{ColorUtility.ToHtmlStringRGB(Palette.TextDim)}>{s.levelName} · рахунок {s.score}\nжиття {s.lives} · {t / 60:00}:{t % 60:00}" +
                   (string.IsNullOrEmpty(s.savedAt) ? "" : $" · {s.savedAt}") + "</color>";
        }

        public static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
