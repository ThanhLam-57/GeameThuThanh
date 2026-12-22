using System.Collections.Generic;
using System.Linq;
using GameThuThanh.Battle;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace GameThuThanh.Game
{
    /// <summary>
    /// Điều khiển luồng game và vẽ toàn bộ giao diện (IMGUI, khung tham chiếu 1920×1080 tự co giãn).
    /// Menu chính → chọn màn → trận → kết quả → học viện (cây nâng cấp).
    /// </summary>
    public class GameUI : MonoBehaviour
    {
        public enum Screen { Menu, Levels, Talents, Battle, Result }

        public GameConfig config;
        public BattleController battle;
        public BattleFx fx;
        public BattleMap map;
        public float cameraSize = 9f;
        public Vector3 cameraPosition = new Vector3(1f, 0.6f, -10f);
        [Tooltip("Nửa bề ngang chiến trường phải luôn thấy được (tường → mép địch)")]
        public float cameraHalfWidth = 16.5f;

        private const float RefH = 1080f;
        private Screen _screen = Screen.Menu;
        private SaveData _save;
        private bool _paused;
        private float _speed = 1f;
        private int _selectedSlot = -1;
        private bool _buildMenu;
        private bool _aimingRain;
        private bool _confirmReset, _confirmPrestige;
        private string _toast;
        private float _toastTime;
        private TalentDef _hoverTalent;
        private Vector2 _mouse;

        // style
        private bool _stylesReady;
        private GUIStyle _label, _labelCenter, _title, _small, _smallCenter, _btn, _big;
        private float W => UnityEngine.Screen.width / Scale;
        private static float Scale => UnityEngine.Screen.height / RefH;

        private const float TopBarH = 92f;
        private const float BottomH = 300f;

        private void Start()
        {
            _save = SaveData.Load();
            if (fx != null) fx.playMusic = _save.music;
            if (battle != null) battle.Ended += OnBattleEnded;
            var cam = Camera.main;
            if (cam != null)
            {
                cam.orthographic = true;
                cam.orthographicSize = cameraSize;
                cam.transform.position = cameraPosition;
            }
            GoMenu();
        }

        // ================================================================ luồng

        private void GoMenu()
        {
            Time.timeScale = 1f;
            _paused = false;
            if (battle != null) battle.Cleanup();
            _screen = Screen.Menu;
            if (map != null) { map.season = MapSeason.Spring; map.Build(); }
            if (fx != null && fx.library != null)
            {
                fx.StopAmbience();
                fx.PlayMusic(fx.library.menuMusic);
            }
        }

        public void StartLevel(int level)
        {
            level = Mathf.Clamp(level, 1, config.levelCount);
            _save = SaveData.Load(); // đọc lại phòng khi tiến độ bị đổi từ nơi khác (vd. bot thử nghiệm)
            _selectedSlot = -1;
            _buildMenu = false;
            _aimingRain = false;
            _paused = false;
            _speed = 1f;
            Time.timeScale = 1f;
            _screen = Screen.Battle;
            battle.Begin(level, _save);
        }

        private void OnBattleEnded(bool victory)
        {
            _screen = Screen.Result;
            _aimingRain = false;
            _buildMenu = false;
            _selectedSlot = -1;
        }

        /// <summary>Mở một màn hình menu (dùng cho thử nghiệm / nút ngoài).</summary>
        public void Open(Screen screen)
        {
            if (screen == Screen.Battle || screen == Screen.Result) return;
            _save = SaveData.Load();
            _screen = screen;
        }

        private int NextLevel => Mathf.Min(config.levelCount, _save.highestCleared + 1);

        private void Toast(string text)
        {
            _toast = text;
            _toastTime = 2.2f;
        }

        // ================================================================ input

        private void FitCamera()
        {
            var cam = Camera.main;
            if (cam == null) return;
            cam.orthographicSize = Mathf.Max(cameraSize, cameraHalfWidth / Mathf.Max(0.1f, cam.aspect));
            cam.transform.position = cameraPosition;
        }

        private void Update()
        {
            FitCamera();
            if (_toastTime > 0f) _toastTime -= Time.unscaledDeltaTime;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb != null)
            {
                if (kb.mKey.wasPressedThisFrame && fx != null)
                {
                    fx.ToggleMusic();
                    _save.music = fx.playMusic;
                    _save.Save();
                }
                if (_screen == Screen.Battle)
                {
                    if (kb.spaceKey.wasPressedThisFrame) SetPaused(!_paused);
                    if (kb.escapeKey.wasPressedThisFrame)
                    {
                        if (_aimingRain || _buildMenu || _selectedSlot >= 0) { _aimingRain = false; _buildMenu = false; _selectedSlot = -1; }
                        else SetPaused(!_paused);
                    }
                    if (kb.digit1Key.wasPressedThisFrame) SetSpeed(1f);
                    if (kb.digit2Key.wasPressedThisFrame) SetSpeed(2f);
                    if (kb.digit3Key.wasPressedThisFrame) SetSpeed(3f);
                    if (kb.qKey.wasPressedThisFrame && battle.RainReady) _aimingRain = true;
                    if (kb.wKey.wasPressedThisFrame) battle.CastHorn();
                }
            }

            if (_screen == Screen.Battle && _aimingRain && mouse != null && !_paused)
            {
                if (mouse.rightButton.wasPressedThisFrame) _aimingRain = false;
                else if (mouse.leftButton.wasPressedThisFrame)
                {
                    Vector2 sp = mouse.position.ReadValue();
                    float guiY = (UnityEngine.Screen.height - sp.y) / Scale;
                    if (guiY > TopBarH && guiY < RefH - BottomH)
                    {
                        var cam = Camera.main;
                        var wp = cam.ScreenToWorldPoint(new Vector3(sp.x, sp.y, -cam.transform.position.z));
                        wp.z = 0f;
                        battle.CastRain(wp);
                        _aimingRain = false;
                    }
                }
            }
#endif
        }

        private void SetPaused(bool paused)
        {
            _paused = paused;
            Time.timeScale = paused ? 0f : _speed;
        }

        private void SetSpeed(float s)
        {
            _speed = s;
            if (!_paused) Time.timeScale = s;
        }

        // ================================================================ vẽ

        private void OnGUI()
        {
            if (config == null) return;
            InitStyles();
            GUI.matrix = Matrix4x4.Scale(new Vector3(Scale, Scale, 1f));
            _mouse = Event.current.mousePosition;

            switch (_screen)
            {
                case Screen.Menu: DrawMenu(); break;
                case Screen.Levels: DrawLevels(); break;
                case Screen.Talents: DrawTalents(); break;
                case Screen.Battle: DrawBattle(); break;
                case Screen.Result:
                    GUI.enabled = false;
                    DrawBattle();
                    GUI.enabled = true;
                    DrawResult();
                    break;
            }

            if (_toastTime > 0f && !string.IsNullOrEmpty(_toast))
            {
                var r = new Rect(W * 0.5f - 400f, RefH * 0.5f - 200f, 800f, 60f);
                Panel(r, 0.85f);
                GUI.Label(r, _toast, _labelCenter);
            }
        }

        private void InitStyles()
        {
            if (_stylesReady) return;
            _stylesReady = true;
            _label = new GUIStyle(GUI.skin.label) { fontSize = 26, richText = true, wordWrap = false };
            _label.normal.textColor = Color.white;
            _labelCenter = new GUIStyle(_label) { alignment = TextAnchor.MiddleCenter, wordWrap = true };
            _small = new GUIStyle(_label) { fontSize = 20, wordWrap = true };
            _smallCenter = new GUIStyle(_small) { alignment = TextAnchor.MiddleCenter };
            _title = new GUIStyle(_labelCenter) { fontSize = 110, fontStyle = FontStyle.Bold };
            _big = new GUIStyle(_labelCenter) { fontSize = 64, fontStyle = FontStyle.Bold };
            _btn = new GUIStyle(_labelCenter) { fontSize = 28, fontStyle = FontStyle.Bold };
        }

        // ---------------------------------------------------------------- helper vẽ

        private UiTextures T => config.ui;

        private void Tex(Rect r, Texture2D t, float alpha = 1f, ScaleMode mode = ScaleMode.StretchToFill)
        {
            if (t == null) return;
            var old = GUI.color;
            GUI.color = new Color(old.r, old.g, old.b, old.a * alpha);
            GUI.DrawTexture(r, t, mode, true);
            GUI.color = old;
        }

        /// <summary>Vẽ texture 9 mảnh: góc giữ nguyên tỉ lệ, cạnh và giữa giãn ra.</summary>
        private void NineSlice(Rect r, Texture2D t, float texBorderFrac, float border)
        {
            if (t == null) return;
            border = Mathf.Min(border, r.width * 0.5f, r.height * 0.5f);
            float bu = texBorderFrac, bv = texBorderFrac * t.width / t.height;
            float[] xs = { r.xMin, r.xMin + border, r.xMax - border, r.xMax };
            float[] ys = { r.yMin, r.yMin + border, r.yMax - border, r.yMax };
            float[] us = { 0f, bu, 1f - bu, 1f };
            float[] vs = { 1f, 1f - bv, bv, 0f };
            for (int i = 0; i < 3; i++)
            for (int j = 0; j < 3; j++)
            {
                var dst = new Rect(xs[i], ys[j], xs[i + 1] - xs[i], ys[j + 1] - ys[j]);
                var uv = new Rect(us[i], vs[j + 1], us[i + 1] - us[i], vs[j] - vs[j + 1]);
                GUI.DrawTextureWithTexCoords(dst, t, uv, true);
            }
        }

        private void Panel(Rect r, float alpha = 1f)
        {
            var old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            if (T.panel != null) NineSlice(r, T.panel, 0.06f, 46f);
            else GUI.Box(r, GUIContent.none);
            GUI.color = old;
        }

        private bool Hover(Rect r) => r.Contains(_mouse);

        private bool Button(Rect r, string text, Texture2D bg = null, bool enabled = true, GUIStyle style = null)
        {
            bg ??= T.plate;
            var old = GUI.color;
            GUI.color = !enabled ? new Color(0.55f, 0.55f, 0.55f, 0.9f) : Hover(r) ? new Color(1.15f, 1.15f, 1.15f) : Color.white;
            if (bg != null) NineSlice(r, bg, 0.08f, Mathf.Min(28f, r.height * 0.4f));
            else GUI.Box(r, GUIContent.none);
            GUI.color = old;
            Shadowed(r, text, style ?? _btn);
            bool clicked = GUI.Button(r, GUIContent.none, GUIStyle.none) && enabled;
            if (clicked) Click();
            return clicked;
        }

        private void Click()
        {
            if (fx != null && fx.library != null) fx.PlayUi(fx.library.uiClick);
        }

        private void Shadowed(Rect r, string text, GUIStyle style)
        {
            var c = style.normal.textColor;
            style.normal.textColor = new Color(0f, 0f, 0f, 0.7f);
            GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), text, style);
            style.normal.textColor = c;
            GUI.Label(r, text, style);
        }

        private void IconValue(Rect r, Texture2D icon, string text, GUIStyle style = null)
        {
            Tex(new Rect(r.x, r.y + (r.height - r.height * 0.9f) * 0.5f, r.height * 0.9f, r.height * 0.9f), icon, 1f, ScaleMode.ScaleToFit);
            Shadowed(new Rect(r.x + r.height, r.y, r.width - r.height, r.height), text, style ?? _label);
        }

        private void Bar(Rect r, float pct, Color color, string text)
        {
            if (T.barTrack != null) NineSlice(r, T.barTrack, 0.05f, r.height * 0.5f);
            else GUI.Box(r, GUIContent.none);
            var inner = new Rect(r.x + 6f, r.y + 6f, (r.width - 12f) * Mathf.Clamp01(pct), r.height - 12f);
            var old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(inner, Texture2D.whiteTexture);
            GUI.color = old;
            Shadowed(r, text, new GUIStyle(_smallCenter) { wordWrap = false, clipping = TextClipping.Clip, fontSize = 19 });
        }

        private void Dim(float a)
        {
            var old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, a);
            GUI.DrawTexture(new Rect(0, 0, W, RefH), Texture2D.whiteTexture);
            GUI.color = old;
        }

        private void Currencies(float y)
        {
            float x = W - 420f;
            IconValue(new Rect(x, y, 200f, 54f), T.soul, $"{_save.souls:N0}");
            if (_save.crowns > 0) IconValue(new Rect(x + 210f, y, 180f, 54f), T.crown, $"{_save.crowns}");
        }

        // ================================================================ menu

        private void DrawMenu()
        {
            GUI.enabled = !(_confirmReset || _confirmPrestige);
            Dim(0.3f);
            Shadowed(new Rect(0, 120, W, 140), "GIỮ THÀNH", _title);
            Shadowed(new Rect(0, 250, W, 50), "Xây thành, luyện quân, đẩy lùi đạo quân xác sống", _labelCenter);
            Currencies(30f);

            float bw = 560f, bh = 92f, x = W * 0.5f - bw * 0.5f, y = 360f;
            string play = _save.highestCleared >= config.levelCount ? "Chơi lại màn cuối" : $"Vào trận — Màn {NextLevel}";
            if (Button(new Rect(x, y, bw, bh), play, T.plateGold)) StartLevel(NextLevel);
            y += bh + 18f;
            if (Button(new Rect(x, y, bw, bh), "Chọn màn")) _screen = Screen.Levels;
            y += bh + 18f;
            if (Button(new Rect(x, y, bw, bh), "Học viện (nâng cấp)")) OpenTalents();
            y += bh + 18f;
            bool canPrestige = _save.highestCleared >= config.levelCount;
            if (Button(new Rect(x, y, bw, bh), canPrestige ? "Tái thiết vương quốc" : "Tái thiết (thắng màn cuối để mở)", T.plate, canPrestige))
                _confirmPrestige = true;
            y += bh + 18f;
            if (Button(new Rect(x, y, bw * 0.48f, bh * 0.8f), "Xoá tiến độ", T.plateRed)) _confirmReset = true;
            if (Button(new Rect(x + bw * 0.52f, y, bw * 0.48f, bh * 0.8f), "Thoát", T.plate)) Application.Quit();

            Shadowed(new Rect(0, RefH - 60f, W, 40f),
                $"Đã thắng {_save.highestCleared}/{config.levelCount} màn   ·   M: bật/tắt nhạc", _smallCenter);

            GUI.enabled = true;
            if (_confirmReset) Confirm("Xoá toàn bộ tiến độ, Linh hồn, nâng cấp và Vương miện?", () =>
            {
                SaveData.Delete();
                _save = new SaveData();
                Toast("Đã xoá tiến độ.");
            }, () => _confirmReset = false);

            if (_confirmPrestige) Confirm(
                $"Tái thiết: mất Linh hồn, nâng cấp và tiến độ màn; nhận 1 Vương miện (+{config.crownBonus:P0} sát thương, máu lính, vàng vĩnh viễn).",
                () =>
                {
                    _save.crowns++;
                    _save.souls = 0;
                    _save.highestCleared = 0;
                    _save.talents.Clear();
                    _save.Save();
                    Toast($"Vương quốc được tái thiết! Vương miện: {_save.crowns}");
                }, () => _confirmPrestige = false);
        }

        private void Confirm(string message, System.Action yes, System.Action close)
        {
            Dim(0.5f);
            var r = new Rect(W * 0.5f - 480f, 330f, 960f, 380f);
            Panel(r);
            GUI.Label(new Rect(r.x + 60f, r.y + 50f, r.width - 120f, 170f), message, _labelCenter);
            if (Button(new Rect(r.x + 120f, r.yMax - 130f, 320f, 84f), "Đồng ý", T.plateRed)) { yes(); close(); }
            if (Button(new Rect(r.xMax - 440f, r.yMax - 130f, 320f, 84f), "Huỷ")) close();
        }

        // ================================================================ chọn màn

        private void DrawLevels()
        {
            Dim(0.55f);
            Shadowed(new Rect(0, 40, W, 90), "CHỌN MÀN", _big);
            Currencies(30f);
            int cols = 5;
            float cw = 250f, ch = 150f, gap = 26f;
            float startX = W * 0.5f - (cols * cw + (cols - 1) * gap) * 0.5f, startY = 170f;
            for (int i = 1; i <= config.levelCount; i++)
            {
                int c = (i - 1) % cols, r = (i - 1) / cols;
                var rect = new Rect(startX + c * (cw + gap), startY + r * (ch + gap), cw, ch);
                bool unlocked = i <= _save.highestCleared + 1;
                bool cleared = i <= _save.highestCleared;
                bool boss = config.IsBossLevel(i);
                string season = config.Season(i) switch { MapSeason.Autumn => "Thu", MapSeason.Winter => "Đông", _ => "Xuân" };
                string label = $"Màn {i}\n<size=20>{season}{(boss ? " · <color=#ff8a7a>BOSS</color>" : "")}{(cleared ? " · ✓" : "")}</size>";
                if (Button(rect, unlocked ? label : $"Màn {i}\n<size=20>Chưa mở</size>",
                        boss ? T.plateRed : cleared ? T.plateGold : T.plate, unlocked))
                    StartLevel(i);
            }
            if (Button(new Rect(60f, RefH - 130f, 300f, 84f), "← Quay lại")) _screen = Screen.Menu;
        }

        // ================================================================ cây nâng cấp

        private void OpenTalents()
        {
            _screen = Screen.Talents;
            if (fx != null && fx.library != null) fx.PlayUi(fx.library.uiClick);
        }

        private bool TalentAvailable(TalentDef t) => string.IsNullOrEmpty(t.requires) || _save.Rank(t.requires) > 0;

        private void DrawTalents()
        {
            Dim(0.65f);
            Shadowed(new Rect(0, 30, W, 90), "HỌC VIỆN", _big);
            Currencies(30f);

            var branches = config.talents.Select(t => t.branch).Distinct().ToList();
            float colW = Mathf.Min(340f, (W - 120f) / branches.Count);
            float startX = W * 0.5f - colW * branches.Count * 0.5f;
            const float cardH = 88f, gap = 8f;
            _hoverTalent = null;

            for (int b = 0; b < branches.Count; b++)
            {
                float x = startX + b * colW;
                Shadowed(new Rect(x, 120f, colW - 16f, 44f), branches[b].ToUpper(), _labelCenter);
                var list = config.talents.Where(t => t.branch == branches[b]).ToList();
                for (int i = 0; i < list.Count; i++)
                {
                    var rect = new Rect(x, 172f + i * (cardH + gap), colW - 16f, cardH);
                    DrawTalentCard(rect, list[i]);
                }
            }

            if (_hoverTalent != null) DrawTalentTooltip(_hoverTalent);

            if (Button(new Rect(60f, RefH - 120f, 300f, 84f), "← Menu")) _screen = Screen.Menu;
            if (Button(new Rect(W - 420f, RefH - 120f, 360f, 84f), $"Vào trận — Màn {NextLevel}", T.plateGold)) StartLevel(NextLevel);
        }

        private void DrawTalentCard(Rect r, TalentDef t)
        {
            int rank = _save.Rank(t.id);
            bool maxed = rank >= t.maxRank;
            bool available = TalentAvailable(t);
            int cost = t.CostForRank(rank);
            bool affordable = _save.souls >= cost;

            var old = GUI.color;
            Color tint = maxed ? new Color(1f, 0.9f, 0.6f) : !available ? new Color(0.5f, 0.5f, 0.55f) : affordable ? Color.white : new Color(0.8f, 0.7f, 0.75f);
            if (Hover(r)) tint *= 1.15f;
            GUI.color = tint;
            NineSlice(r, maxed ? T.plateGold : T.plate, 0.06f, 18f);
            GUI.color = old;

            var iconRect = new Rect(r.x + 8f, r.y + 8f, r.height - 16f, r.height - 16f);
            GUI.color = available ? Color.white : new Color(0.45f, 0.45f, 0.45f);
            Tex(iconRect, t.icon, 1f, ScaleMode.ScaleToFit);
            GUI.color = old;
            if (!available) Tex(new Rect(iconRect.x + iconRect.width * 0.45f, iconRect.y + iconRect.height * 0.45f,
                iconRect.width * 0.55f, iconRect.height * 0.55f), T.lockIcon, 1f, ScaleMode.ScaleToFit);

            var name = new GUIStyle(_small) { fontSize = 19, wordWrap = false, clipping = TextClipping.Clip, fontStyle = FontStyle.Bold };
            var line = new GUIStyle(_small) { fontSize = 17, wordWrap = false };
            float tx = iconRect.xMax + 8f, tw = r.xMax - tx - 14f;
            Shadowed(new Rect(tx, r.y + 8f, tw, 26f), t.displayName, name);
            string rankText = t.maxRank == 1 ? (maxed ? "Đã mở" : "Chưa mở") : $"Bậc {rank}/{t.maxRank}";
            Shadowed(new Rect(tx, r.y + 33f, tw, 24f), rankText, line);
            if (maxed) Shadowed(new Rect(tx, r.y + 56f, tw, 24f), "<color=#ffd36b>Tối đa</color>", line);
            else IconValue(new Rect(tx, r.y + 56f, tw, 26f), T.soul,
                affordable && available ? $"{cost:N0}" : $"<color=#ff8a7a>{cost:N0}</color>", line);

            if (Hover(r)) _hoverTalent = t;
            if (GUI.Button(r, GUIContent.none, GUIStyle.none)) BuyTalent(t);
        }

        private void BuyTalent(TalentDef t)
        {
            int rank = _save.Rank(t.id);
            int cost = t.CostForRank(rank);
            var lib = fx != null ? fx.library : null;
            if (rank >= t.maxRank) return;
            if (!TalentAvailable(t))
            {
                Toast($"Cần mở «{config.Talent(t.requires)?.displayName}» trước.");
                if (lib != null) fx.PlayUi(lib.talentFail);
                return;
            }
            if (_save.souls < cost)
            {
                Toast("Không đủ Linh hồn.");
                if (lib != null) fx.PlayUi(lib.talentFail);
                return;
            }
            _save.souls -= cost;
            _save.SetRank(t.id, rank + 1);
            _save.Save();
            if (lib != null) fx.PlayUi(lib.talentBuy);
        }

        private void DrawTalentTooltip(TalentDef t)
        {
            float w = 520f, h = 210f;
            float x = Mathf.Min(_mouse.x + 24f, W - w - 10f), y = Mathf.Min(_mouse.y + 24f, RefH - h - 10f);
            var r = new Rect(x, y, w, h);
            Panel(r, 0.97f);
            GUI.Label(new Rect(x + 28f, y + 20f, w - 56f, 36f), $"<b>{t.displayName}</b>", _label);
            GUI.Label(new Rect(x + 28f, y + 60f, w - 56f, 100f), t.description, _small);
            if (!TalentAvailable(t))
                GUI.Label(new Rect(x + 28f, y + h - 50f, w - 56f, 30f),
                    $"<color=#ff8a7a>Cần: {config.Talent(t.requires)?.displayName}</color>", _small);
        }

        // ================================================================ trận

        private void DrawBattle()
        {
            if (battle == null || battle.Wall == null) return;
            bool blocked = _paused && _screen == Screen.Battle;
            bool wasEnabled = GUI.enabled;
            if (blocked) GUI.enabled = false;
            DrawTopBar();
            DrawBottomPanel();
            if (battle.Boss != null && !battle.Boss.IsDead) DrawBossBar();
            GUI.enabled = wasEnabled;

            if (_aimingRain)
            {
                Shadowed(new Rect(0, TopBarH + 20f, W, 40f), "Bấm vào chiến trường để thả Mưa tên (chuột phải để huỷ)", _labelCenter);
                var p = _mouse;
                var cam = Camera.main;
                float px = config.rainRadius / (cam.orthographicSize * 2f) * RefH;
                var old = GUI.color;
                GUI.color = new Color(1f, 0.85f, 0.3f, 0.35f);
                GUI.DrawTexture(new Rect(p.x - px, p.y - px, px * 2f, px * 2f), T.talentIconBg != null ? T.talentIconBg : Texture2D.whiteTexture);
                GUI.color = old;
            }

            if (_paused && _screen == Screen.Battle) DrawPause();
        }

        private void DrawTopBar()
        {
            var bar = new Rect(-20f, -20f, W + 40f, TopBarH + 20f);
            Panel(bar, 0.92f);

            IconValue(new Rect(24f, 18f, 260f, 56f), T.coin,
                $"<b>{Mathf.FloorToInt(battle.Gold):N0}</b> <size=18>+{battle.Mods.income * battle.Mods.goldMultiplier:0.#}/s</size>");

            float midX = 290f, midW = Mathf.Max(300f, W - 490f - midX);
            float barW = (midW - 20f) * 0.5f;
            float wallPct = battle.Wall.Health / battle.Wall.maxHealth;
            Bar(new Rect(midX, 22f, barW, 48f), wallPct, Color.Lerp(new Color(0.85f, 0.2f, 0.15f), new Color(0.35f, 0.75f, 0.35f), wallPct),
                $"Tường thành {Mathf.CeilToInt(battle.Wall.Health)}/{Mathf.CeilToInt(battle.Wall.maxHealth)}");

            float prog = battle.TotalEnemies > 0 ? battle.SpawnedEnemies / (float)battle.TotalEnemies : 1f;
            Bar(new Rect(midX + barW + 20f, 22f, barW, 48f), prog, new Color(0.75f, 0.3f, 0.3f),
                $"Màn {battle.Level}{(battle.IsBossLevel ? " BOSS" : "")} · địch {battle.SpawnedEnemies}/{battle.TotalEnemies} · còn {battle.EnemiesAlive}");

            IconValue(new Rect(24f, TopBarH + 8f, 220f, 44f), T.soul, $"+{battle.SoulsEarned:N0}", _small);

            float bx = W - 470f;
            foreach (var s in new[] { 1f, 2f, 3f })
            {
                if (Button(new Rect(bx, 16f, 100f, 60f), $"{s:0}×", Mathf.Approximately(_speed, s) ? T.plateGold : T.plate))
                    SetSpeed(s);
                bx += 108f;
            }
            if (Button(new Rect(bx + 6f, 16f, 130f, 60f), _paused ? "▶" : "II", T.plate)) SetPaused(!_paused);
        }

        private void DrawBossBar()
        {
            var b = battle.Boss;
            float pct = b.CurrentHealth / (float)b.MaxHealth;
            var r = new Rect(W * 0.5f - 450f, TopBarH + 70f, 900f, 60f);
            var inner = new Rect(r.x + 60f, r.y + 16f, (r.width - 120f) * pct, r.height - 32f);
            if (T.bossBarFill != null)
                GUI.DrawTextureWithTexCoords(inner, T.bossBarFill, new Rect(0.06f, 0f, 0.88f * pct, 1f));
            else { var o = GUI.color; GUI.color = Color.red; GUI.DrawTexture(inner, Texture2D.whiteTexture); GUI.color = o; }
            Tex(r, T.bossBarFrame);
            Shadowed(new Rect(r.x, r.y - 40f, r.width, 40f), $"{config.bossName}  {b.CurrentHealth:N0}", _labelCenter);
        }

        private Rect GridRect(int slot)
        {
            int cols = config.gridColumns;
            int c = slot % cols, r = slot / cols;
            const float size = 86f, gap = 8f;
            return new Rect(30f + c * (size + gap), RefH - BottomH + 22f + r * (size + gap), size, size);
        }

        private void DrawBottomPanel()
        {
            var panel = new Rect(-20f, RefH - BottomH, W + 40f, BottomH + 20f);
            Panel(panel, 0.94f);

            // Lưới công trình: hàng = làn trên chiến trường, cột phải = đứng trước
            for (int i = 0; i < battle.Slots.Length; i++)
            {
                var r = GridRect(i);
                var b = battle.Slots[i];
                var old = GUI.color;
                GUI.color = i == _selectedSlot ? new Color(1.3f, 1.2f, 0.7f) : Hover(r) ? new Color(1.12f, 1.12f, 1.12f) : Color.white;
                NineSlice(r, T.slot, 0.1f, 18f);
                GUI.color = old;
                if (b != null)
                {
                    Tex(new Rect(r.x + 6f, r.y + 4f, r.width - 12f, r.height - 12f), b.def.icon, 1f, ScaleMode.ScaleToFit);
                    Shadowed(new Rect(r.x, r.yMax - 30f, r.width - 6f, 28f), $"<b>{b.level}</b>",
                        new GUIStyle(_small) { alignment = TextAnchor.LowerRight });
                }
                else Shadowed(r, "+", new GUIStyle(_labelCenter) { fontSize = 40 });

                if (GUI.Button(r, GUIContent.none, GUIStyle.none) && battle.Running)
                {
                    Click();
                    _selectedSlot = i == _selectedSlot ? -1 : i;
                    _buildMenu = _selectedSlot >= 0 && battle.Slots[_selectedSlot] == null;
                    _aimingRain = false;
                }
            }
            Shadowed(new Rect(30f, RefH - 26f, 380f, 24f), "Hàng = làn · cột phải đứng trước", new GUIStyle(_small) { fontSize = 16 });

            // Thông tin công trình đã chọn / danh sách xây
            var info = new Rect(420f, RefH - BottomH + 20f, W - 420f - 520f, BottomH - 40f);
            if (_selectedSlot >= 0 && battle.Running)
            {
                if (battle.Slots[_selectedSlot] == null) DrawBuildList(info);
                else DrawBuildingInfo(info, battle.Slots[_selectedSlot]);
            }
            else
            {
                GUI.Label(new Rect(info.x + 20f, info.y + 20f, info.width - 40f, info.height - 40f),
                    "Bấm một ô để xây công trình. Mỗi đợt, mọi công trình cùng xuất quân; số lính = cấp công trình.\n" +
                    "<size=18>Space: tạm dừng · 1/2/3: tốc độ · Q: Mưa tên · W: Kèn xung trận · Esc: menu</size>", _small);
            }

            // Đợt quân + kỹ năng
            float rx = W - 500f;
            float wavePct = 1f - Mathf.Clamp01(battle.WaveTimer / Mathf.Max(0.1f, battle.Mods.waveInterval));
            Bar(new Rect(rx, RefH - BottomH + 26f, 470f, 48f), wavePct, new Color(0.3f, 0.55f, 0.95f),
                $"Đợt quân sau: {Mathf.CeilToInt(battle.WaveTimer)}s · quân ta {battle.AlliesAlive}");

            DrawSkill(new Rect(rx, RefH - BottomH + 94f, 228f, 150f), "Mưa tên (Q)", battle.Mods.rainRank, battle.RainCooldown,
                config.rainCooldown, battle.RainReady, () => _aimingRain = true, "Mở ở Học viện");
            DrawSkill(new Rect(rx + 242f, RefH - BottomH + 94f, 228f, 150f), "Kèn xung trận (W)", battle.Mods.hornRank, battle.HornCooldown,
                config.hornCooldown, battle.HornReady, battle.CastHorn, battle.HornTimeLeft > 0f ? $"Đang thổi {battle.HornTimeLeft:0}s" : "Mở ở Học viện");
        }

        private void DrawSkill(Rect r, string name, int rank, float cd, float maxCd, bool ready, System.Action cast, string lockedText)
        {
            bool unlocked = rank > 0;
            string label = !unlocked ? $"{name}\n<size=18>{lockedText}</size>"
                : ready ? $"{name}\n<size=18>Bậc {rank} · Sẵn sàng</size>"
                : $"{name}\n<size=18>{(lockedText.StartsWith("Đang") ? lockedText : $"Hồi {Mathf.CeilToInt(cd)}s")}</size>";
            if (Button(r, label, ready ? T.plateGold : T.plate, ready, _small)) cast();
            if (unlocked && !ready && maxCd > 0f)
            {
                var old = GUI.color;
                GUI.color = new Color(0f, 0f, 0f, 0.35f);
                GUI.DrawTexture(new Rect(r.x + 8f, r.y + 8f, (r.width - 16f) * (cd / maxCd), r.height - 16f), Texture2D.whiteTexture);
                GUI.color = old;
            }
        }

        private void DrawBuildList(Rect area)
        {
            var defs = config.buildings;
            int perRow = 4;
            float cw = (area.width - (perRow - 1) * 10f) / perRow, ch = (area.height - 10f) / 2f;
            for (int i = 0; i < defs.Count; i++)
            {
                var d = defs[i];
                var r = new Rect(area.x + (i % perRow) * (cw + 10f), area.y + (i / perRow) * (ch + 10f), cw, ch);
                bool unlocked = battle.IsUnlocked(d);
                int cost = battle.BuildCost(d);
                bool afford = battle.Gold >= cost;
                var old = GUI.color;
                GUI.color = !unlocked ? new Color(0.45f, 0.45f, 0.45f) : Hover(r) ? new Color(1.15f, 1.15f, 1.15f) : afford ? Color.white : new Color(0.8f, 0.7f, 0.7f);
                NineSlice(r, T.slot, 0.1f, 16f);
                GUI.color = old;
                Tex(new Rect(r.x + 6f, r.y + 6f, r.height - 12f, r.height - 12f), d.icon, unlocked ? 1f : 0.4f, ScaleMode.ScaleToFit);
                float tx = r.x + r.height;
                GUI.Label(new Rect(tx, r.y + 6f, r.width - r.height - 4f, 30f), $"<b>{d.displayName}</b>", new GUIStyle(_small) { fontSize = 19 });
                GUI.Label(new Rect(tx, r.y + 34f, r.width - r.height - 4f, 26f), d.unitName, new GUIStyle(_small) { fontSize = 17 });
                if (unlocked)
                    IconValue(new Rect(tx, r.y + 62f, r.width - r.height - 4f, 30f), T.coin,
                        afford ? $"{cost:N0}" : $"<color=#ff8a7a>{cost:N0}</color>", new GUIStyle(_small) { fontSize = 19 });
                else GUI.Label(new Rect(tx, r.y + 62f, r.width - r.height - 4f, 30f), "<color=#aaaaaa>Chưa mở</color>", new GUIStyle(_small) { fontSize = 17 });

                if (GUI.Button(r, GUIContent.none, GUIStyle.none))
                {
                    if (!unlocked) Toast("Mở công trình này ở Học viện.");
                    else if (!battle.Build(_selectedSlot, d)) Toast("Không đủ vàng.");
                    else { _buildMenu = false; }
                }
            }
        }

        private void DrawBuildingInfo(Rect area, PlacedBuilding b)
        {
            Tex(new Rect(area.x + 10f, area.y + 10f, 170f, 170f), b.def.icon, 1f, ScaleMode.ScaleToFit);
            float tx = area.x + 200f;
            GUI.Label(new Rect(tx, area.y + 6f, 600f, 40f), $"<b>{b.def.displayName}</b>  ·  cấp {b.level}/{config.maxBuildingLevel}", _label);
            GUI.Label(new Rect(tx, area.y + 48f, 600f, 34f), $"Mỗi đợt: {b.level} {b.def.unitName.ToLower()}", _small);
            int slot = _selectedSlot;
            int lane = slot / config.gridColumns + 1, col = slot % config.gridColumns;
            GUI.Label(new Rect(tx, area.y + 80f, 600f, 34f),
                $"Làn {lane} · {(col == config.gridColumns - 1 ? "hàng đầu" : col == 0 ? "hàng cuối" : "hàng giữa")}", _small);

            bool canUp = b.level < config.maxBuildingLevel;
            int upCost = battle.UpgradeCost(b);
            if (Button(new Rect(tx, area.y + 130f, 330f, 90f),
                    canUp ? $"Nâng cấp  {upCost:N0} vàng" : "Cấp tối đa", T.plateGold, canUp && battle.Gold >= upCost, _small))
                battle.Upgrade(slot);
            if (Button(new Rect(tx + 345f, area.y + 130f, 250f, 90f), $"Phá bỏ  +{battle.RefundOf(b):N0}", T.plateRed, true, _small))
            {
                battle.Demolish(slot);
                _buildMenu = true;
            }
        }

        private void DrawPause()
        {
            Dim(0.5f);
            var r = new Rect(W * 0.5f - 330f, 250f, 660f, 520f);
            Panel(r);
            Shadowed(new Rect(r.x, r.y + 40f, r.width, 80f), "TẠM DỪNG", _big);
            if (Button(new Rect(r.x + 130f, r.y + 160f, 400f, 88f), "Tiếp tục", T.plateGold)) SetPaused(false);
            if (Button(new Rect(r.x + 130f, r.y + 265f, 400f, 88f), "Đầu hàng", T.plateRed))
            {
                SetPaused(false);
                battle.Surrender();
            }
            if (Button(new Rect(r.x + 130f, r.y + 370f, 400f, 88f), fx != null && fx.playMusic ? "Tắt nhạc" : "Bật nhạc"))
            {
                fx.ToggleMusic();
                _save.music = fx.playMusic;
                _save.Save();
            }
        }

        // ================================================================ kết quả

        private void DrawResult()
        {
            Dim(0.45f);
            var r = new Rect(W * 0.5f - 520f, 170f, 1040f, 700f);
            Panel(r);
            bool win = battle.Victory;
            Shadowed(new Rect(r.x, r.y + 50f, r.width, 90f), win ? "<color=#ffd36b>CHIẾN THẮNG!</color>" : "<color=#ff8a7a>THÀNH ĐÃ THẤT THỦ</color>", _big);
            Shadowed(new Rect(r.x, r.y + 140f, r.width, 40f), $"Màn {battle.Level}", _labelCenter);

            float y = r.y + 210f;
            IconValue(new Rect(r.x + 330f, y, 500f, 56f), T.soul, $"Linh hồn thu được: <b>{battle.SoulsEarned:N0}</b>");
            y += 64f;
            if (battle.FirstClearBonus > 0)
            {
                IconValue(new Rect(r.x + 330f, y, 500f, 56f), T.soul, $"Thưởng lần đầu thắng: <b>{battle.FirstClearBonus:N0}</b>");
                y += 64f;
            }
            Shadowed(new Rect(r.x, y, r.width, 44f), $"Hạ {battle.Kills} địch · {battle.Waves} đợt quân · tổng Linh hồn: {_save.souls:N0}", _labelCenter);

            float by = r.yMax - 150f, bw = 300f;
            bool hasNext = win && battle.Level < config.levelCount;
            if (hasNext)
            {
                if (Button(new Rect(r.x + 40f, by, bw, 90f), $"Màn {battle.Level + 1} →", T.plateGold)) StartLevel(battle.Level + 1);
            }
            else if (Button(new Rect(r.x + 40f, by, bw, 90f), "Đánh lại", T.plateGold)) StartLevel(battle.Level);
            if (Button(new Rect(r.x + 370f, by, bw, 90f), "Học viện")) { battle.Cleanup(); GoMenu(); OpenTalents(); }
            if (Button(new Rect(r.x + 700f, by, bw, 90f), "Menu")) GoMenu();
        }
    }
}
