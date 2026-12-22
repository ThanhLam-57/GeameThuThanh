using System.Linq;
using GameThuThanh.Units;
using UnityEngine;

namespace GameThuThanh.Game.Testing
{
    /// <summary>
    /// Bot tự chơi để thử độ khó: tự xây / nâng cấp hành động rẻ nhất, tự dùng kỹ năng,
    /// tự mua nâng cấp giữa các màn và chơi tiếp. Gắn vào scene Game khi cần cân bằng số liệu.
    /// </summary>
    public class AutoPlayBot : MonoBehaviour
    {
        public GameUI ui;
        public float thinkInterval = 0.5f;
        public float timeScale = 4f;
        public bool buyTalents = true;
        public int stopAfterLevel = 20;
        [Tooltip("Thua thì đánh lại tối đa bao nhiêu lần trước khi dừng")]
        public int maxRetries = 3;

        private float _timer;
        private int _retries;
        private bool _waitingNext;
        private float _nextTimer;

        private BattleController B => ui.battle;

        private void Start()
        {
            if (ui == null) ui = FindFirstObjectByType<GameUI>();
            B.Ended += OnEnded;
        }

        public void Begin(int level)
        {
            ui.StartLevel(level);
            Time.timeScale = timeScale;
        }

        private void Update()
        {
            if (_waitingNext)
            {
                _nextTimer -= Time.unscaledDeltaTime;
                if (_nextTimer <= 0f) Continue();
                return;
            }
            if (!B.Running) return;
            if (!Mathf.Approximately(Time.timeScale, timeScale) && Time.timeScale > 0f) Time.timeScale = timeScale;
            _timer -= Time.deltaTime;
            if (_timer > 0f) return;
            _timer = thinkInterval;
            Spend();
            UseSkills();
        }

        private void Spend()
        {
            var cfg = B.config;
            for (int guard = 0; guard < 20; guard++)
            {
                int bestSlot = -1, bestCost = int.MaxValue;
                BuildingDef bestDef = null;

                // Nâng cấp
                for (int i = 0; i < B.Slots.Length; i++)
                {
                    var s = B.Slots[i];
                    if (s == null || s.level >= cfg.maxBuildingLevel) continue;
                    // lính mạnh đáng nâng hơn: chia giá theo giá xây gốc
                    int c = B.UpgradeCost(s);
                    if (c < bestCost) { bestCost = c; bestSlot = i; bestDef = null; }
                }
                // Xây mới: ưu tiên công trình đắt nhất mua được, cận chiến cột trước, đánh xa cột sau
                foreach (var d in cfg.buildings.Where(B.IsUnlocked).OrderByDescending(d => d.buildCost))
                {
                    int slot = FreeSlot(d);
                    if (slot < 0) break;
                    int c = B.BuildCost(d);
                    if (B.Gold >= c && c <= bestCost * 3) { bestCost = c; bestSlot = slot; bestDef = d; break; }
                }

                if (bestSlot < 0 || B.Gold < bestCost) return;
                if (bestDef != null) B.Build(bestSlot, bestDef);
                else B.Upgrade(bestSlot);
            }
        }

        private int FreeSlot(BuildingDef d)
        {
            int cols = B.config.gridColumns;
            bool ranged = d.unitId == "Archer" || d.unitId == "Mage" || d.unitId == "Archmage" || d.unitId == "Wizard";
            var order = Enumerable.Range(0, B.Slots.Length)
                .Where(i => B.Slots[i] == null)
                .OrderBy(i => ranged ? i % cols : cols - i % cols);
            return order.DefaultIfEmpty(-1).First();
        }

        private void UseSkills()
        {
            if (B.HornReady && B.EnemiesAlive >= 6) B.CastHorn();
            if (!B.RainReady) return;
            var enemies = Unit.AllAlive.Where(u => u.team == 1 && !u.IsDead).ToList();
            if (enemies.Count < 4) return;
            Unit best = null;
            int bestN = 0;
            foreach (var e in enemies)
            {
                int n = enemies.Count(o => (o.transform.position - e.transform.position).sqrMagnitude <= B.config.rainRadius * B.config.rainRadius);
                if (n > bestN) { bestN = n; best = e; }
            }
            if (best != null && bestN >= 3) B.CastRain(best.transform.position);
        }

        private void OnEnded(bool victory)
        {
            var save = SaveData.Load();
            Debug.Log($"[Bot] Màn {B.Level}: {(victory ? "THẮNG" : "THUA")} · t={B.Elapsed:0}s · tường {B.Wall.Health:0}/{B.Wall.maxHealth:0} · " +
                      $"hạ {B.Kills}/{B.TotalEnemies} · linh hồn +{B.SoulsEarned + B.FirstClearBonus} (tổng {save.souls}) · " +
                      $"công trình [{string.Join(",", B.Slots.Where(s => s != null).Select(s => $"{s.def.unitId}{s.level}"))}]");
            _retries = victory ? 0 : _retries + 1;
            _waitingNext = true;
            _nextTimer = 1.5f;
        }

        private void Continue()
        {
            _waitingNext = false;
            int level = B.Level;
            bool won = B.Victory;
            if (buyTalents) BuyTalents();
            if (won) level++;
            if (level > stopAfterLevel || _retries > maxRetries)
            {
                Debug.Log($"[Bot] Dừng ở màn {level} (thua liên tiếp {_retries}).");
                Time.timeScale = 1f;
                enabled = false;
                return;
            }
            Begin(level);
        }

        /// <summary>Mua nâng cấp rẻ nhất có thể, lặp tới khi hết Linh hồn.</summary>
        private void BuyTalents()
        {
            var save = SaveData.Load();
            var cfg = B.config;
            for (int guard = 0; guard < 100; guard++)
            {
                var options = cfg.talents.Where(t => save.Rank(t.id) < t.maxRank &&
                                                     (string.IsNullOrEmpty(t.requires) || save.Rank(t.requires) > 0)).ToList();
                if (options.Count == 0) break;
                // Ưu tiên mở công trình, sau đó rẻ nhất
                var pick = options.OrderBy(t => t.effect == TalentEffect.Unlock ? 0 : 1).ThenBy(t => t.CostForRank(save.Rank(t.id))).First();
                int cost = pick.CostForRank(save.Rank(pick.id));
                if (save.souls < cost)
                {
                    pick = options.OrderBy(t => t.CostForRank(save.Rank(t.id))).First();
                    cost = pick.CostForRank(save.Rank(pick.id));
                    if (save.souls < cost) break;
                }
                save.souls -= cost;
                save.SetRank(pick.id, save.Rank(pick.id) + 1);
            }
            save.Save();
            Debug.Log($"[Bot] Nâng cấp: {string.Join(", ", save.talents.Select(t => $"{t.id}:{t.rank}"))} · còn {save.souls} linh hồn");
        }
    }
}
