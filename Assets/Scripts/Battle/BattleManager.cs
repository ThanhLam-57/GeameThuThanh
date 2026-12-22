using System;
using System.Collections.Generic;
using GameThuThanh.Units;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using Random = UnityEngine.Random;

namespace GameThuThanh.Battle
{
    [Serializable]
    public class FormationRow
    {
        public string unitId = "Knight";
        public int count = 5;
    }

    [Serializable]
    public class ArmyConfig
    {
        public string name = "Army";
        public UnitFaction faction = UnitFaction.Alive;
        public Color teamColor = Color.blue;
        [Tooltip("Hàng đầu tiên đứng gần giữa sân nhất (tiền tuyến)")]
        public List<FormationRow> rows = new List<FormationRow>();
    }

    /// <summary>
    /// Spawn 2 đội quân theo đội hình ở 2 bên sân rồi cho đánh nhau.
    /// Phím: R = đánh lại, Space = tạm dừng / tiếp tục.
    /// </summary>
    public class BattleManager : MonoBehaviour
    {
        public UnitDatabase database;
        public ArmyConfig leftArmy = new ArmyConfig();
        public ArmyConfig rightArmy = new ArmyConfig();

        [Header("Đội hình")]
        [Tooltip("Khoảng cách từ giữa sân tới hàng đầu")]
        public float frontLineX = 3f;
        public float rowSpacing = 1.4f;
        public float unitSpacing = 1.0f;
        public float jitter = 0.15f;
        public float centerY = 0f;

        [Header("Trận đánh")]
        public float startDelay = 1.5f;
        [Tooltip("Nhân sát thương của mọi unit để trận đánh nhanh hơn")]
        public float damageMultiplier = 2f;
        public bool fitCamera = true;
        public float cameraPadding = 1.5f;

        [Header("Vai trò")]
        [Tooltip("Unit nào là healer")] public List<string> healerUnits = new List<string> { "Wizard" };

        [Header("Hiệu ứng")]
        public BattleFx fx;
        public BattleMap map;

        private readonly List<Unit> _spawned = new List<Unit>();
        private float _timer;
        private bool _started;
        private string _result;

        private void Start() => StartBattle();

        public void StartBattle()
        {
            foreach (var u in _spawned) if (u != null) Destroy(u.gameObject);
            _spawned.Clear();
            foreach (var p in FindObjectsByType<Projectile>(FindObjectsSortMode.None)) Destroy(p.gameObject);
            // Dọn xác, vết máu, hiệu ứng của trận trước
            foreach (var f in FindObjectsByType<FxFade>(FindObjectsSortMode.None)) Destroy(f.gameObject);
            foreach (var f in FindObjectsByType<FxFlipbook>(FindObjectsSortMode.None)) Destroy(f.gameObject);
            foreach (var f in FindObjectsByType<FxDebris>(FindObjectsSortMode.None)) Destroy(f.gameObject);

            _result = null;
            _started = false;
            _timer = 0f;
            Time.timeScale = 1f;

            SpawnArmy(leftArmy, 0, -1f);
            SpawnArmy(rightArmy, 1, 1f);
            if (fitCamera) FitCamera();
            if (fx != null)
            {
                fx.StartBackground(map != null ? map.season : MapSeason.Spring);
                fx.OnBattleStart();
            }
        }

        private void SpawnArmy(ArmyConfig army, int team, float side)
        {
            if (database == null)
            {
                Debug.LogError("[Battle] Chưa gán UnitDatabase.");
                return;
            }

            for (int r = 0; r < army.rows.Count; r++)
            {
                var row = army.rows[r];
                var def = database.Get(row.unitId);
                if (def == null)
                {
                    Debug.LogWarning($"[Battle] Không có unit '{row.unitId}'.");
                    continue;
                }
                if (!def.HasFaction(army.faction))
                    Debug.LogWarning($"[Battle] {row.unitId} không có bản {army.faction}, dùng bản khác.");

                float x = side * (frontLineX + r * rowSpacing);
                for (int i = 0; i < row.count; i++)
                {
                    float y = centerY + (i - (row.count - 1) * 0.5f) * unitSpacing;
                    var pos = new Vector3(x + Random.Range(-jitter, jitter), y + Random.Range(-jitter, jitter), 0f);
                    var unit = database.Spawn(row.unitId, army.faction, pos, army.teamColor, transform);
                    if (unit == null) continue;

                    unit.team = team;
                    unit.name = $"{army.name}_{row.unitId}_{i}";
                    unit.Animator.SetFacing(side > 0f); // quay mặt vào giữa sân
                    SetupAI(unit, army);
                    unit.gameObject.AddComponent<HealthBar>().Init(unit, army.teamColor);
                    _spawned.Add(unit);
                }
            }
        }

        private void SetupAI(Unit unit, ArmyConfig army)
        {
            var ai = unit.gameObject.AddComponent<BattleUnitAI>();
            ai.damageMultiplier = damageMultiplier;
            string id = unit.definition.unitId;

            if (healerUnits.Contains(id)) ai.role = CombatRole.Healer;
            else ai.role = unit.definition.stats.attackRange >= 2f ? CombatRole.Ranged : CombatRole.Melee;

            if (fx != null) fx.Register(unit);
        }

        private void Update()
        {
            HandleInput();

            if (!_started)
            {
                _timer += Time.deltaTime;
                if (_timer >= startDelay)
                {
                    _started = true;
                    if (fx != null) fx.OnFightBegins();
                    foreach (var u in _spawned)
                        if (u != null && u.TryGetComponent(out BattleUnitAI ai)) ai.fighting = true;
                }
                return;
            }

            if (_result == null)
            {
                int left = CountAlive(0), right = CountAlive(1);
                if (left == 0 || right == 0)
                {
                    _result = left == right ? "Hoà!" : $"{(left > 0 ? leftArmy.name : rightArmy.name)} thắng!";
                    if (fx != null) fx.OnBattleEnd(left > 0);
                    Debug.Log($"[Battle] {_result} ({leftArmy.name}: {left}, {rightArmy.name}: {right})");
                }
            }
        }

        public int CountAlive(int team)
        {
            int n = 0;
            foreach (var u in Unit.AllAlive) if (u.team == team && !u.IsDead) n++;
            return n;
        }

        private void HandleInput()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.rKey.wasPressedThisFrame) StartBattle();
            if (kb.spaceKey.wasPressedThisFrame) Time.timeScale = Time.timeScale > 0f ? 0f : 1f;
            if (kb.mKey.wasPressedThisFrame && fx != null) fx.ToggleMusic();
#endif
        }

        private void FitCamera()
        {
            var cam = Camera.main;
            if (cam == null || !cam.orthographic) return;

            int maxRows = Mathf.Max(leftArmy.rows.Count, rightArmy.rows.Count);
            int maxCount = 1;
            foreach (var r in leftArmy.rows) maxCount = Mathf.Max(maxCount, r.count);
            foreach (var r in rightArmy.rows) maxCount = Mathf.Max(maxCount, r.count);

            float halfW = frontLineX + (maxRows - 1) * rowSpacing + 0.8f + cameraPadding;
            float halfH = (maxCount - 1) * unitSpacing * 0.5f + 1.3f + cameraPadding;
            cam.orthographicSize = Mathf.Max(halfH, halfW / Mathf.Max(0.01f, cam.aspect));
            cam.transform.position = new Vector3(0f, centerY + 0.8f, cam.transform.position.z);
        }

        private void OnGUI()
        {
            var style = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold };
            style.normal.textColor = Color.white;
            GUI.Label(new Rect(12, 8, 900, 24),
                $"{leftArmy.name}: {CountAlive(0)}    vs    {rightArmy.name}: {CountAlive(1)}", style);
            GUI.Label(new Rect(12, 30, 900, 22), "R: đánh lại   Space: tạm dừng   M: bật/tắt nhạc", GUI.skin.label);

            string center = !_started ? "Chuẩn bị..." : _result;
            if (!string.IsNullOrEmpty(center))
            {
                var big = new GUIStyle(style) { fontSize = 36, alignment = TextAnchor.MiddleCenter };
                GUI.Label(new Rect(0, Screen.height * 0.4f, Screen.width, 60), center, big);
            }
        }
    }
}
