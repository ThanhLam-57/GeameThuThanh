using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace GameThuThanh.Units.Testing
{
    /// <summary>
    /// Scene test: spawn mọi unit trong UnitDatabase thành 2 hàng (Alive / Undead)
    /// và cho chúng đổi hoạt ảnh Idle -> Walk -> Attack theo vòng.
    /// Phím: 1 = Idle, 2 = Walk, 3 = Attack, Space = bật/tắt tự đổi, R = spawn lại,
    ///       M = bật/tắt lớp Mask, F = quay mặt.
    /// </summary>
    public class UnitTestSpawner : MonoBehaviour
    {
        public UnitDatabase database;
        public float spacingX = 2.2f;
        public float rowSpacingY = 3f;
        public Color aliveTeamColor = new Color(0.2f, 0.45f, 1f, 0.75f);
        public Color undeadTeamColor = new Color(0.9f, 0.2f, 0.2f, 0.75f);

        [Header("Tự đổi hoạt ảnh")]
        public bool autoCycle = true;
        public float stateDuration = 2f;
        [Tooltip("Khoảng đi qua lại khi ở trạng thái Walk")]
        public float walkDistance = 0.6f;

        [Header("Camera")]
        [Tooltip("Tự chỉnh camera để thấy hết unit, kể cả khi Game view hẹp")]
        public bool fitCamera = true;
        public float cameraMargin = 0.8f;

        private readonly List<Unit> _units = new List<Unit>();
        private readonly Dictionary<Unit, Vector3> _home = new Dictionary<Unit, Vector3>();
        private UnitAnimState _state = UnitAnimState.Idle;
        private float _timer;
        private bool _faceLeft;
        private bool _showMask;

        public IReadOnlyList<Unit> Units => _units;
        public UnitAnimState CurrentState => _state;

        private void Start() => SpawnAll();

        public void SpawnAll()
        {
            foreach (var u in _units) if (u != null) Destroy(u.gameObject);
            _units.Clear();
            _home.Clear();
            if (database == null)
            {
                Debug.LogError("[UnitTest] Chưa gán UnitDatabase.");
                return;
            }

            int count = database.units.Count;
            float startX = -(count - 1) * spacingX * 0.5f;
            var factions = new[] { UnitFaction.Alive, UnitFaction.Undead };

            for (int row = 0; row < factions.Length; row++)
            {
                var faction = factions[row];
                for (int i = 0; i < count; i++)
                {
                    var def = database.units[i];
                    if (def == null || !def.HasFaction(faction)) continue;

                    var pos = new Vector3(startX + i * spacingX, -row * rowSpacingY, 0f);
                    var color = faction == UnitFaction.Alive ? aliveTeamColor : undeadTeamColor;
                    var unit = database.Spawn(def.unitId, faction, pos, color, transform);
                    if (unit == null) continue;
                    unit.name = $"{def.unitId}_{faction}";
                    _units.Add(unit);
                    _home[unit] = pos;
                }
            }
            Debug.Log($"[UnitTest] Đã spawn {_units.Count} unit.");
            SetState(UnitAnimState.Idle);
        }

        public void SetState(UnitAnimState state)
        {
            _state = state;
            _timer = 0f;
            foreach (var u in _units)
            {
                if (u == null) continue;
                u.transform.position = _home[u];
                u.Animator.SetFacing(_faceLeft);
                u.Animator.Play(state, true);
            }
        }

        private void Update()
        {
            HandleInput();

            if (autoCycle)
            {
                _timer += Time.deltaTime;
                if (_timer >= stateDuration)
                    SetState((UnitAnimState)(((int)_state + 1) % 3));
            }

            // Attack không lặp: đánh lại liên tục để dễ xem
            foreach (var u in _units)
            {
                if (u == null) continue;
                if (_state == UnitAnimState.Attack && u.Animator.State == UnitAnimState.Idle)
                    u.Animator.Play(UnitAnimState.Attack, true);

                if (_state == UnitAnimState.Walk)
                {
                    float offset = Mathf.Sin(Time.time * 1.5f) * walkDistance;
                    u.transform.position = _home[u] + new Vector3(offset, 0f, 0f);
                    u.Animator.SetFacing(Mathf.Cos(Time.time * 1.5f) < 0f);
                }
            }
        }

        private void LateUpdate()
        {
            if (!fitCamera || _home.Count == 0) return;
            var cam = Camera.main;
            if (cam == null || !cam.orthographic) return;

            // Mỗi unit cao ~2.56 (sprite 256px, PPU 100), gốc ở chân
            const float spriteSize = 2.56f;
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            foreach (var p in _home.Values)
            {
                minX = Mathf.Min(minX, p.x - spriteSize * 0.5f - walkDistance);
                maxX = Mathf.Max(maxX, p.x + spriteSize * 0.5f + walkDistance);
                minY = Mathf.Min(minY, p.y);
                maxY = Mathf.Max(maxY, p.y + spriteSize);
            }
            float halfW = (maxX - minX) * 0.5f + cameraMargin;
            float halfH = (maxY - minY) * 0.5f + cameraMargin;
            cam.orthographicSize = Mathf.Max(halfH, halfW / Mathf.Max(0.01f, cam.aspect));
            var c = cam.transform.position;
            cam.transform.position = new Vector3((minX + maxX) * 0.5f, (minY + maxY) * 0.5f, c.z);
        }

        private void HandleInput()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.digit1Key.wasPressedThisFrame) { autoCycle = false; SetState(UnitAnimState.Idle); }
            if (kb.digit2Key.wasPressedThisFrame) { autoCycle = false; SetState(UnitAnimState.Walk); }
            if (kb.digit3Key.wasPressedThisFrame) { autoCycle = false; SetState(UnitAnimState.Attack); }
            if (kb.spaceKey.wasPressedThisFrame) autoCycle = !autoCycle;
            if (kb.rKey.wasPressedThisFrame) SpawnAll();
            if (kb.fKey.wasPressedThisFrame)
            {
                _faceLeft = !_faceLeft;
                foreach (var u in _units) if (u != null) u.Animator.SetFacing(_faceLeft);
            }
            if (kb.mKey.wasPressedThisFrame)
            {
                _showMask = !_showMask;
                foreach (var u in _units)
                {
                    if (u == null) continue;
                    u.Animator.showMask = _showMask;
                    u.Animator.Play(_state, true);
                }
            }
#endif
        }

        private void OnGUI()
        {
            GUI.Label(new Rect(10, 10, 900, 22),
                $"Trạng thái: {_state}   Tự đổi: {(autoCycle ? "Bật" : "Tắt")}   Unit: {_units.Count}");
            GUI.Label(new Rect(10, 30, 900, 22),
                "1 Idle | 2 Walk | 3 Attack | Space tự đổi | F quay mặt | M mask | R spawn lại");
        }
    }
}
