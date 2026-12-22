using System;
using System.Collections.Generic;
using System.Linq;
using GameThuThanh.Battle;
using GameThuThanh.Units;
using UnityEngine;

namespace GameThuThanh.Game
{
    public class PlacedBuilding
    {
        public BuildingDef def;
        public int level = 1;
        public int spent;
    }

    /// <summary>
    /// Một trận giữ thành: vàng, lưới công trình, đợt quân của người chơi, lịch thả địch, tường, kỹ năng, thắng / thua.
    /// </summary>
    public class BattleController : MonoBehaviour
    {
        public GameConfig config;
        public UnitDatabase database;
        public BattleFx fx;
        public BattleMap map;

        public Color allyColor = new Color(0.25f, 0.55f, 1f);
        public Color enemyColor = new Color(1f, 0.3f, 0.3f);

        // ------------------------------------------------------------ trạng thái cho giao diện
        public int Level { get; private set; }
        public RunModifiers Mods { get; private set; }
        public float Gold { get; private set; }
        public CastleWall Wall { get; private set; }
        public PlacedBuilding[] Slots { get; private set; }
        public float WaveTimer { get; private set; }
        public float Elapsed { get; private set; }
        public float Duration { get; private set; }
        public int TotalEnemies => _schedule.Count + (_hasBoss ? 1 : 0);
        public int SpawnedEnemies => _next + (_bossSpawned ? 1 : 0);
        public Unit Boss { get; private set; }
        public bool IsBossLevel => _hasBoss;
        public bool Running { get; private set; }
        public bool Finished { get; private set; }
        public bool Victory { get; private set; }
        public int SoulsEarned { get; private set; }
        public int FirstClearBonus { get; private set; }
        public int Kills { get; private set; }
        public int Waves { get; private set; }
        public float RainCooldown { get; private set; }
        public float HornCooldown { get; private set; }
        public float HornTimeLeft { get; private set; }

        public event Action<bool> Ended;

        private readonly List<(float time, string unitId, float y)> _schedule = new List<(float, string, float)>();
        private bool _allOut;
        private int _next;
        private bool _hasBoss, _bossSpawned;
        private SaveData _save;
        private float _enemyScale;
        private readonly List<Unit> _units = new List<Unit>();

        public int EnemiesAlive => Unit.AllAlive.Count(u => u.team == 1 && !u.IsDead);
        public int AlliesAlive => Unit.AllAlive.Count(u => u.team == 0 && !u.IsDead);

        // ================================================================ bắt đầu / dọn

        public void Begin(int level, SaveData save)
        {
            Cleanup();
            Level = level;
            _save = save;
            Mods = RunModifiers.From(config, save);
            Gold = Mods.startGold;
            Slots = new PlacedBuilding[config.gridColumns * config.gridRows];
            Elapsed = 0f;
            Duration = config.LevelDuration(level);
            WaveTimer = config.firstWaveDelay;
            Waves = 0;
            Kills = 0;
            SoulsEarned = 0;
            FirstClearBonus = 0;
            RainCooldown = 0f;
            HornCooldown = 0f;
            HornTimeLeft = 0f;
            Finished = false;
            Victory = false;
            Running = true;
            for (int i = 0; i < 2; i++) BattleUnitAI.TeamDamageBuff[i] = BattleUnitAI.TeamSpeedBuff[i] = 1f;

            _enemyScale = 1f + config.enemyScalePerLevel * (level - 1);
            BuildSchedule(level);

            var wallGo = new GameObject("CastleWall");
            wallGo.transform.SetParent(transform, false);
            wallGo.transform.position = new Vector3(config.wallX, 0f, 0f);
            Wall = wallGo.AddComponent<CastleWall>();
            Wall.bottomY = config.fieldMinY - 3f;
            Wall.topY = config.fieldMaxY + 3f;
            Wall.Init(Mods.wallHealth);
            Wall.Collapsed += () => { if (fx != null && fx.library != null) fx.PlayUi(fx.library.wallDestroy); };

            if (map != null)
            {
                map.season = config.Season(level);
                map.Build();
            }
            if (fx != null)
            {
                fx.StartBackground(config.Season(level));
                fx.OnBattleStart();
            }

            SpawnWallArchers();
        }

        public void Cleanup()
        {
            Running = false;
            foreach (var u in _units) if (u != null) Destroy(u.gameObject);
            _units.Clear();
            for (int i = transform.childCount - 1; i >= 0; i--) Destroy(transform.GetChild(i).gameObject);
            foreach (var p in FindObjectsByType<Projectile>(FindObjectsSortMode.None)) Destroy(p.gameObject);
            foreach (var f in FindObjectsByType<FxFade>(FindObjectsSortMode.None)) Destroy(f.gameObject);
            foreach (var f in FindObjectsByType<FxFlipbook>(FindObjectsSortMode.None)) Destroy(f.gameObject);
            foreach (var f in FindObjectsByType<FxDebris>(FindObjectsSortMode.None)) Destroy(f.gameObject);
            Boss = null;
            Wall = null;
            _schedule.Clear();
            _next = 0;
            _hasBoss = _bossSpawned = false;
            _allOut = false;
            for (int i = 0; i < 2; i++) BattleUnitAI.TeamDamageBuff[i] = BattleUnitAI.TeamSpeedBuff[i] = 1f;
        }

        // ================================================================ lịch thả địch

        private void BuildSchedule(int level)
        {
            _schedule.Clear();
            _next = 0;
            var rnd = new System.Random(level * 7919 + 13);
            float budget = config.powerBudgetBase * Mathf.Pow(config.powerBudgetGrowth, level - 1);
            var pool = config.enemies.Where(e => e.fromLevel <= level && e.power > 0).ToList();
            if (pool.Count == 0) return;

            var picks = new List<EnemyDef>();
            int minPower = pool.Min(e => e.power);
            int guard = 0;
            while (budget >= minPower && guard++ < 5000)
            {
                var options = pool.Where(e => e.power <= budget).ToList();
                float bias = -0.5f + config.strongBiasPerLevel * (level - 1);
                float total = options.Sum(e => Mathf.Pow(e.power, bias));
                float roll = (float)rnd.NextDouble() * total;
                var pick = options[options.Count - 1];
                foreach (var e in options)
                {
                    roll -= Mathf.Pow(e.power, bias);
                    if (roll <= 0f) { pick = e; break; }
                }
                picks.Add(pick);
                budget -= pick.power;
            }

            // Lính mạnh có xu hướng ra muộn hơn
            float maxLog = Mathf.Log(Mathf.Max(2, pool.Max(e => e.power)));
            picks = picks.OrderBy(e => rnd.NextDouble() + 0.5 * Mathf.Log(e.power) / maxLog).ToList();

            // Gom thành từng toán (cùng lúc, cùng một làn) để địch tạo áp lực thật
            float packPower = config.packPowerBase + config.packPowerPerLevel * (level - 1);
            var packs = new List<List<EnemyDef>>();
            var cur = new List<EnemyDef>();
            float curPower = 0f;
            foreach (var e in picks)
            {
                cur.Add(e);
                curPower += e.power;
                if (curPower >= packPower) { packs.Add(cur); cur = new List<EnemyDef>(); curPower = 0f; }
            }
            if (cur.Count > 0) packs.Add(cur);

            // Nhịp thả tăng tuyến tính: mật độ s → 2 − s
            float s = Mathf.Clamp(config.enemyStartRate, 0.05f, 0.99f);
            int n = packs.Count;
            for (int i = 0; i < n; i++)
            {
                float u = (i + 0.5f) / n;
                float x = (-s + Mathf.Sqrt(s * s + 4f * (1f - s) * u)) / (2f * (1f - s));
                float t = 1.5f + x * (Duration - 1.5f);
                float packY = Mathf.Lerp(config.fieldMinY + 1f, config.fieldMaxY - 1f, (float)rnd.NextDouble());
                for (int k = 0; k < packs[i].Count; k++)
                {
                    float y = Mathf.Clamp(packY + ((float)rnd.NextDouble() - 0.5f) * config.packSpread,
                        config.fieldMinY + 0.3f, config.fieldMaxY - 0.3f);
                    _schedule.Add((t + k * 0.12f, packs[i][k].unitId, y));
                }
            }
            _schedule.Sort((a, b) => a.time.CompareTo(b.time));

            _hasBoss = config.IsBossLevel(level);
            _bossSpawned = false;
        }

        // ================================================================ vòng lặp

        private void Update()
        {
            if (!Running || Wall == null) return;
            float dt = Time.deltaTime;
            Elapsed += dt;

            Gold += Mods.income * Mods.goldMultiplier * dt;
            if (Mods.wallRegenPercent > 0f) Wall.Repair(Wall.maxHealth * Mods.wallRegenPercent * dt);

            WaveTimer -= dt;
            if (WaveTimer <= 0f)
            {
                WaveTimer += Mods.waveInterval;
                SpawnPlayerWave();
            }

            while (_next < _schedule.Count && _schedule[_next].time <= Elapsed)
            {
                SpawnEnemy(_schedule[_next].unitId, false, _schedule[_next].y);
                _next++;
            }
            if (_hasBoss && !_bossSpawned && Elapsed >= Duration * config.bossSpawnAt)
            {
                _bossSpawned = true;
                Boss = SpawnEnemy(config.bossUnitId, true);
            }

            UpdateSkills(dt);

            // Địch đã ra hết: hai bên tự tìm nhau trên toàn bản đồ để trận không bị kẹt
            if (!_allOut && _next >= _schedule.Count && (!_hasBoss || _bossSpawned))
            {
                _allOut = true;
                foreach (var u in _units)
                {
                    if (u == null || u.IsDead || !u.TryGetComponent(out BattleUnitAI ai) || ai.stationary) continue;
                    ai.aggroRadius = 0f;
                    ai.marchLimitX = config.enemySpawnX + 3f;
                }
            }

            if (Wall.Destroyed) End(false);
            else if (_next >= _schedule.Count && (!_hasBoss || _bossSpawned) && EnemiesAlive == 0) End(true);
        }

        private void End(bool victory)
        {
            if (Finished) return;
            Running = false;
            Finished = true;
            Victory = victory;

            if (victory && Level > _save.highestCleared)
            {
                FirstClearBonus = config.firstClearBonusPerLevel * Level;
                _save.highestCleared = Level;
            }
            int gained = SoulsEarned + FirstClearBonus;
            _save.souls += gained;
            _save.totalSoulsEarned += gained;
            _save.Save();

            for (int i = 0; i < 2; i++) BattleUnitAI.TeamDamageBuff[i] = BattleUnitAI.TeamSpeedBuff[i] = 1f;
            if (fx != null) fx.OnBattleEnd(victory);
            Ended?.Invoke(victory);
        }

        public void Surrender() => End(false);

        // ================================================================ sinh lính

        private CombatRole RoleOf(UnitDefinition def) =>
            def.unitId == "Wizard" ? CombatRole.Healer : def.stats.attackRange >= 2f ? CombatRole.Ranged : CombatRole.Melee;

        private Unit SpawnUnit(string unitId, UnitFaction faction, int team, Vector3 pos)
        {
            var unit = database.Spawn(unitId, faction, pos, team == 0 ? allyColor : enemyColor, transform);
            if (unit == null) return null;
            unit.team = team;
            unit.Animator.SetFacing(team == 1);
            var ai = unit.gameObject.AddComponent<BattleUnitAI>();
            ai.role = RoleOf(unit.definition);
            ai.fighting = true;
            ai.verticalMin = config.fieldMinY;
            ai.verticalMax = config.fieldMaxY;
            unit.gameObject.AddComponent<HealthBar>().Init(unit, team == 0 ? allyColor : enemyColor);
            if (fx != null) fx.Register(unit);
            _units.Add(unit);
            return unit;
        }

        private void SpawnPlayerWave()
        {
            int cols = config.gridColumns, rows = config.gridRows;
            float laneH = (config.fieldMaxY - config.fieldMinY) / rows;
            int perLine = Mathf.Max(1, Mathf.FloorToInt((laneH - 0.3f) / 0.8f));
            bool any = false;

            for (int r = 0; r < rows; r++)
            {
                float laneY = config.fieldMaxY - (r + 0.5f) * laneH;
                for (int c = cols - 1; c >= 0; c--)
                {
                    var b = Slots[r * cols + c];
                    if (b == null) continue;
                    int count = b.level;
                    float colX = config.wallX - 1.4f - (cols - 1 - c) * 2.6f;
                    for (int i = 0; i < count; i++)
                    {
                        int line = i / perLine, idx = i % perLine;
                        int inLine = Mathf.Min(perLine, count - line * perLine);
                        float y = laneY + (idx - (inLine - 1) * 0.5f) * 0.8f;
                        var pos = new Vector3(colX - line * 0.9f, y, 0f);
                        var unit = SpawnUnit(b.def.unitId, UnitFaction.Alive, 0, pos);
                        if (unit == null) continue;
                        unit.SetHealthMultiplier(Mods.healthMultiplier);
                        var ai = unit.GetComponent<BattleUnitAI>();
                        ai.damageMultiplier = Mods.damageMultiplier * config.globalDamage;
                        ai.speedMultiplier = Mods.speedMultiplier;
                        ai.marchDirection = 1f;
                        ai.marchLimitX = config.allyHoldX;
                        ai.aggroRadius = config.allyAggro;
                        any = true;
                    }
                }
            }
            Waves++;
            if (any && fx != null && fx.library != null) fx.PlayUi(fx.library.waveSpawn);
        }

        private void SpawnWallArchers()
        {
            int n = Mods.wallArchers;
            for (int i = 0; i < n; i++)
            {
                float y = Mathf.Lerp(config.fieldMinY + 0.5f, config.fieldMaxY - 0.5f, n == 1 ? 0.5f : i / (float)(n - 1));
                var unit = SpawnUnit("Archer", UnitFaction.Alive, 0, new Vector3(config.wallX - 0.1f, y, 0f));
                if (unit == null) continue;
                unit.name = "WallArcher";
                unit.SetHealthMultiplier(Mods.healthMultiplier * 3f);
                var ai = unit.GetComponent<BattleUnitAI>();
                ai.stationary = true;
                ai.rangeMultiplier = 1.5f;
                ai.damageMultiplier = Mods.damageMultiplier * config.globalDamage;
            }
        }

        private Unit SpawnEnemy(string unitId, bool boss, float y = float.NaN)
        {
            if (boss) y = (config.fieldMinY + config.fieldMaxY) * 0.5f;
            else if (float.IsNaN(y)) y = UnityEngine.Random.Range(config.fieldMinY + 0.3f, config.fieldMaxY - 0.3f);
            var pos = new Vector3(config.enemySpawnX + UnityEngine.Random.Range(0f, 1.5f), y, 0f);
            var unit = SpawnUnit(unitId, UnitFaction.Undead, 1, pos);
            if (unit == null) return null;

            var ai = unit.GetComponent<BattleUnitAI>();
            ai.marchDirection = -1f;
            ai.aggroRadius = config.enemyAggro;
            ai.wall = Wall;
            ai.damageMultiplier = _enemyScale * config.globalDamage;

            if (boss)
            {
                unit.name = config.bossName;
                int bossIndex = Mathf.Max(0, Level / 5 - 1);
                float hp = config.bossHealth * (1f + 0.6f * bossIndex);
                unit.SetHealthMultiplier(hp / Mathf.Max(1, unit.definition.stats.maxHealth));
                unit.transform.localScale = Vector3.one * config.bossScale;
                ai.damageMultiplier *= config.bossDamageMultiplier;
                ai.bodyRadius = 0.7f;
                ai.separationRadius = 1.6f;
                ai.aggroRadius = config.enemyAggro * 1.4f;
                ai.speedMultiplier = 0.8f;
                if (unit.TryGetComponent(out HealthBar bar)) Destroy(bar); // dùng thanh máu boss trên HUD
            }
            else unit.SetHealthMultiplier(_enemyScale);

            int bounty = boss ? config.bossBounty : config.Enemy(unitId)?.bounty ?? 1;
            unit.Died += _ => OnEnemyDied(bounty);
            return unit;
        }

        private void OnEnemyDied(int bounty)
        {
            if (Finished) return;
            Kills++;
            Gold += bounty * Mods.bountyMultiplier * Mods.goldMultiplier;
            SoulsEarned += bounty;
        }

        // ================================================================ công trình

        public int CountBuilt(BuildingDef def) => Slots.Count(s => s != null && s.def == def);

        public int BuildCost(BuildingDef def) =>
            Mathf.RoundToInt(def.buildCost * Mathf.Pow(config.buildCostGrowth, CountBuilt(def)));

        public int UpgradeCost(PlacedBuilding b) =>
            Mathf.RoundToInt(b.def.upgradeBaseCost * Mathf.Pow(config.upgradeCostGrowth, b.level - 1));

        public int RefundOf(PlacedBuilding b) => Mathf.RoundToInt(b.spent * Mods.refund);

        public bool IsUnlocked(BuildingDef def) => Mods.unlockedBuildings.Contains(def.id);

        public bool Build(int slot, BuildingDef def)
        {
            if (!Running || Slots[slot] != null || !IsUnlocked(def)) return false;
            int cost = BuildCost(def);
            if (Gold < cost) return false;
            Gold -= cost;
            Slots[slot] = new PlacedBuilding { def = def, level = 1, spent = cost };
            if (fx != null && fx.library != null) fx.PlayUi(fx.library.buildSet);
            return true;
        }

        public bool Upgrade(int slot)
        {
            var b = Slots[slot];
            if (!Running || b == null || b.level >= config.maxBuildingLevel) return false;
            int cost = UpgradeCost(b);
            if (Gold < cost) return false;
            Gold -= cost;
            b.level++;
            b.spent += cost;
            if (fx != null && fx.library != null) fx.PlayUi(fx.library.buildUpgrade);
            return true;
        }

        public void Demolish(int slot)
        {
            var b = Slots[slot];
            if (!Running || b == null) return;
            Gold += RefundOf(b);
            Slots[slot] = null;
            if (fx != null && fx.library != null) fx.PlayUi(fx.library.buildDemolish);
        }

        // ================================================================ kỹ năng

        public bool RainReady => Mods.rainRank > 0 && RainCooldown <= 0f && Running;
        public bool HornReady => Mods.hornRank > 0 && HornCooldown <= 0f && Running;

        private void UpdateSkills(float dt)
        {
            bool rainWasCooling = RainCooldown > 0f, hornWasCooling = HornCooldown > 0f;
            RainCooldown = Mathf.Max(0f, RainCooldown - dt);
            HornCooldown = Mathf.Max(0f, HornCooldown - dt);
            if (fx != null && fx.library != null &&
                ((rainWasCooling && RainCooldown <= 0f) || (hornWasCooling && HornCooldown <= 0f)))
                fx.PlayUi(fx.library.skillReady);

            if (HornTimeLeft > 0f)
            {
                HornTimeLeft -= dt;
                if (HornTimeLeft <= 0f) BattleUnitAI.TeamDamageBuff[0] = BattleUnitAI.TeamSpeedBuff[0] = 1f;
            }
        }

        public void CastRain(Vector3 worldPos)
        {
            if (!RainReady) return;
            RainCooldown = config.rainCooldown;
            int rank = Mathf.Clamp(Mods.rainRank, 1, config.rainDamage.Length);
            int damage = Mathf.RoundToInt(config.rainDamage[rank - 1] * Mods.damageMultiplier);
            var arrow = fx != null && fx.library != null ? fx.library.Get("Archer", UnitFaction.Alive) : null;

            var targets = Unit.AllAlive.Where(u => u.team == 1 && !u.IsDead &&
                Vector2.Distance(u.transform.position, worldPos) <= config.rainRadius).ToList();
            foreach (var t in targets)
            {
                var from = new Vector3(t.transform.position.x - 4f + UnityEngine.Random.Range(-1f, 1f), config.fieldMaxY + 4f, 0f);
                if (arrow != null && arrow.projectile.IsValid)
                {
                    var e = arrow;
                    Projectile.Spawn(from, t, 0, damage, e.projectile,
                        (hit, pos) => { if (BattleFx.Instance != null) BattleFx.Instance.OnProjectileImpact(e, hit, pos, false); });
                }
                else t.TakeDamage(damage);
            }
            if (fx != null && arrow != null)
                for (int i = 0; i < 3; i++) fx.Play(arrow.attackRelease, worldPos);
        }

        public void CastHorn()
        {
            if (!HornReady) return;
            HornCooldown = config.hornCooldown;
            int rank = Mathf.Clamp(Mods.hornRank, 1, config.hornBonus.Length);
            float bonus = 1f + config.hornBonus[rank - 1];
            BattleUnitAI.TeamDamageBuff[0] = BattleUnitAI.TeamSpeedBuff[0] = bonus;
            HornTimeLeft = config.hornDuration[Mathf.Min(rank, config.hornDuration.Length) - 1];
            if (fx != null && fx.library != null)
            {
                fx.PlayUi(fx.library.rallyCast);
                fx.PlayUi(fx.library.battleCharge);
            }
        }
    }
}
