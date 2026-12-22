using System.Collections.Generic;
using System.Linq;
using GameThuThanh.Battle;
using GameThuThanh.Battle.EditorTools;
using GameThuThanh.Units;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GameThuThanh.Game.EditorTools
{
    /// <summary>Tạo GameConfig.asset và scene Game. Menu: Tools → Giữ Thành.</summary>
    public static class GameSetupBuilder
    {
        private const string ConfigPath = "Assets/Game/GameConfig.asset";
        private const string ScenePath = "Assets/Scenes/Game.unity";
        private const string Ui = "Assets/Tai Nguyen/UI";

        [MenuItem("Tools/Giữ Thành/Tạo game (config + scene)", priority = 0)]
        public static void BuildAll()
        {
            var cfg = BuildConfig(false);
            BuildScene(cfg);
        }

        [MenuItem("Tools/Giữ Thành/Tạo lại GameConfig (ghi đè số liệu)", priority = 1)]
        public static void RebuildConfig() => BuildConfig(true);

        [MenuItem("Tools/Giữ Thành/Xoá file lưu (PlayerPrefs)", priority = 20)]
        public static void DeleteSave()
        {
            SaveData.Delete();
            Debug.Log("[Giữ Thành] Đã xoá file lưu.");
        }

        // ================================================================ config

        public static GameConfig BuildConfig(bool overwrite)
        {
            ImportUiTextures();
            var cfg = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigPath);
            bool fresh = cfg == null;
            if (fresh)
            {
                cfg = ScriptableObject.CreateInstance<GameConfig>();
                AssetDatabase.CreateAsset(cfg, ConfigPath);
            }

            if (fresh || overwrite)
            {
                cfg.buildings = Buildings();
                cfg.enemies = Enemies();
                cfg.talents = Talents();
            }
            cfg.ui = UiTextures();
            // Icon có thể đổi đường dẫn: luôn gán lại
            foreach (var b in cfg.buildings) b.icon = BuildingIcon(b.id);
            foreach (var t in cfg.talents) t.icon = TalentIcon(t.id);

            EditorUtility.SetDirty(cfg);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Giữ Thành] {ConfigPath}: {cfg.buildings.Count} công trình, {cfg.enemies.Count} loại địch, {cfg.talents.Count} nâng cấp.");
            return cfg;
        }

        private static List<BuildingDef> Buildings() => new List<BuildingDef>
        {
            B("hut", "Nhà dân", "Peasant", "Nông dân", 10, 12, ""),
            B("range", "Trường bắn", "Archer", "Cung thủ", 35, 40, "unlock_range"),
            B("barracks", "Doanh trại", "Knight", "Kỵ sĩ", 90, 100, "unlock_barracks"),
            B("tower", "Tháp phép", "Mage", "Pháp sư", 220, 240, "unlock_tower"),
            B("chapel", "Nhà nguyện", "Wizard", "Tu sĩ", 300, 320, "unlock_chapel"),
            B("stable", "Chuồng ngựa", "Cavalryman", "Kỵ binh", 600, 650, "unlock_stable"),
            B("temple", "Thánh điện", "Paladin", "Thánh kỵ sĩ", 1500, 1600, "unlock_temple"),
            B("academy", "Học viện phép", "Archmage", "Đại pháp sư", 4000, 4200, "unlock_academy"),
        };

        private static BuildingDef B(string id, string name, string unit, string unitName, int cost, int up, string unlock) =>
            new BuildingDef { id = id, displayName = name, unitId = unit, unitName = unitName, buildCost = cost, upgradeBaseCost = up, unlockTalent = unlock };

        private static List<EnemyDef> Enemies() => new List<EnemyDef>
        {
            new EnemyDef { unitId = "Peasant", displayName = "Nông dân xương", power = 1, bounty = 1, fromLevel = 1 },
            new EnemyDef { unitId = "Archer", displayName = "Cung thủ xương", power = 2, bounty = 3, fromLevel = 2 },
            new EnemyDef { unitId = "Knight", displayName = "Kỵ sĩ xương", power = 5, bounty = 6, fromLevel = 3 },
            new EnemyDef { unitId = "Mage", displayName = "Pháp sư xương", power = 7, bounty = 8, fromLevel = 5 },
            new EnemyDef { unitId = "Wizard", displayName = "Tu sĩ xương", power = 10, bounty = 10, fromLevel = 9 },
            new EnemyDef { unitId = "Cavalryman", displayName = "Kỵ binh xương", power = 15, bounty = 18, fromLevel = 8 },
            new EnemyDef { unitId = "Paladin", displayName = "Thánh kỵ sĩ xương", power = 30, bounty = 36, fromLevel = 11 },
        };

        private static List<TalentDef> Talents()
        {
            var list = new List<TalentDef>
            {
                T("start_gold", "Kho lương", "+20 vàng khởi đầu mỗi bậc.", "Kinh tế", TalentEffect.StartGold, 20, 5, 10),
                T("income", "Thuế chợ", "+0,5 vàng mỗi giây mỗi bậc.", "Kinh tế", TalentEffect.Income, 0.5f, 5, 20, "start_gold"),
                T("bounty", "Treo thưởng", "+15% vàng khi hạ địch mỗi bậc.", "Kinh tế", TalentEffect.Bounty, 0.15f, 4, 40, "income"),
                T("refund", "Thợ phá dỡ", "Phá công trình hoàn thêm 15% vàng mỗi bậc.", "Kinh tế", TalentEffect.Refund, 0.15f, 2, 30, "start_gold"),

                T("wall_hp", "Tường đá", "+25% máu tường thành mỗi bậc.", "Thành", TalentEffect.WallHealth, 0.25f, 5, 15),
                T("wall_regen", "Thợ xây", "Tường tự hồi 0,3% máu tối đa mỗi giây mỗi bậc.", "Thành", TalentEffect.WallRegen, 0.003f, 3, 60, "wall_hp"),
                T("wall_archers", "Lính gác", "+3 cung thủ đứng trên tường, bắn xa hơn 50%.", "Thành", TalentEffect.WallArchers, 3, 3, 80, "wall_hp"),

                T("damage", "Lò rèn", "+8% sát thương cho mọi lính mỗi bậc.", "Quân", TalentEffect.Damage, 0.08f, 5, 25),
                T("health", "Giáp xích", "+8% máu cho mọi lính mỗi bậc.", "Quân", TalentEffect.Health, 0.08f, 5, 25),
                T("drill", "Thao luyện", "Giảm 7% thời gian giữa hai đợt quân mỗi bậc.", "Quân", TalentEffect.Drill, 0.07f, 4, 50, "damage"),
                T("march", "Hành quân", "+10% tốc độ chạy mỗi bậc.", "Quân", TalentEffect.March, 0.1f, 3, 40, "health"),

                T("skill_rain", "Mưa tên", "Mở kỹ năng Mưa tên: bấm vào chiến trường, tên trút xuống mọi địch trong vùng. Bậc sau mạnh hơn.",
                    "Kỹ năng", TalentEffect.SkillRain, 1, 3, 100, "unlock_range"),
                T("skill_horn", "Kèn xung trận", "Mở kỹ năng Kèn xung trận: toàn quân tăng sát thương và tốc độ trong vài giây. Bậc sau mạnh và lâu hơn.",
                    "Kỹ năng", TalentEffect.SkillHorn, 1, 3, 150, "unlock_barracks"),
            };

            string prev = "";
            foreach (var (id, name, building, cost) in new[]
                     {
                         ("unlock_range", "Trường bắn", "Cung thủ", 30),
                         ("unlock_barracks", "Doanh trại", "Kỵ sĩ", 120),
                         ("unlock_tower", "Tháp phép", "Pháp sư", 300),
                         ("unlock_chapel", "Nhà nguyện", "Tu sĩ hồi máu", 450),
                         ("unlock_stable", "Chuồng ngựa", "Kỵ binh", 700),
                         ("unlock_temple", "Thánh điện", "Thánh kỵ sĩ", 1200),
                         ("unlock_academy", "Học viện phép", "Đại pháp sư", 2500),
                     })
            {
                list.Add(T(id, name, $"Cho phép xây công trình sinh {building}.", "Công trình", TalentEffect.Unlock, 1, 1, cost, prev));
                prev = id;
            }
            return list;
        }

        private static TalentDef T(string id, string name, string desc, string branch, TalentEffect effect, float value, int maxRank,
            int cost, string requires = "") =>
            new TalentDef
            {
                id = id, displayName = name, description = desc, branch = branch, effect = effect, value = value,
                maxRank = maxRank, baseCost = cost, requires = requires,
            };

        private static Texture2D Tex(string relative) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{Ui}/{relative}.png");

        private static Texture2D BuildingIcon(string id) => id switch
        {
            "hut" => Tex("T_Building_Peasant"),
            "range" => Tex("T_Building_Archer"),
            "barracks" => Tex("T_Building_Knight"),
            "tower" => Tex("T_Building_Mage"),
            "chapel" => Tex("T_Army_Icon"),
            "stable" => Tex("T_Building_Cavalry"),
            "temple" => Tex("T_Building_Paladin"),
            "academy" => Tex("T_Building_Archmage"),
            _ => null,
        };

        private static Texture2D TalentIcon(string id)
        {
            string file = id switch
            {
                "start_gold" => "start_gold_100",
                "income" => "gold_income_50",
                "bounty" => "gold_income_500",
                "refund" => "demolish_refund",
                "wall_hp" => "wall_hp_1000",
                "wall_regen" => "construction_worker_rebuild",
                "wall_archers" => "wall_archer_count",
                "damage" => "peasant_damage",
                "health" => "cavalry_health",
                "drill" => "game_speed",
                "march" => "prestige_speed",
                "skill_rain" => "fire_arrows",
                "skill_horn" => "unlock_rally",
                "unlock_range" => "unlock_archer",
                "unlock_barracks" => "unlock_knight",
                "unlock_tower" => "unlock_mage",
                "unlock_chapel" => "wall_wizard",
                "unlock_stable" => "unlock_cavalry",
                "unlock_temple" => "unlock_paladin",
                "unlock_academy" => "unlock_archmage",
                _ => null,
            };
            return file == null ? null : Tex($"Talents/{file}");
        }

        private static UiTextures UiTextures() => new UiTextures
        {
            panel = Tex("T_UI_Popup"),
            plate = Tex("T_UI_Button_Plate"),
            plateGold = Tex("T_UI_Button_Plate_Gold"),
            plateRed = Tex("T_UI_Button_Plate_Destructive"),
            slot = Tex("T_UI_Shop_Item"),
            coin = Tex("T_Coin"),
            soul = Tex("T_Soul"),
            crown = Tex("T_UI_Button_Banner"),
            enemyIcon = Tex("T_Army_Enemy_Icon"),
            armyIcon = Tex("T_Army_Icon"),
            demolish = Tex("T_Demolish"),
            talentFrame = Tex("TalentScreen/T_UI_Talent_Shared_Frame"),
            talentFrameLocked = Tex("TalentScreen/T_UI_Talent_Locked_Frame"),
            talentFrameMaxed = Tex("TalentScreen/T_UI_Talent_Maxed_Frame"),
            talentFrameUnaffordable = Tex("TalentScreen/T_UI_Talent_Unaffordable_Frame"),
            talentIconBg = Tex("TalentScreen/T_UI_Talent_Shared_IconBackground_Standard"),
            talentIconBgDisabled = Tex("TalentScreen/T_UI_Talent_Shared_IconBackground_Disabled"),
            lockIcon = Tex("TalentScreen/T_UI_Talent_Locked_LockIcon"),
            barTrack = Tex("T_UI_Save_ProgressTrack"),
            barFill = Tex("T_UI_Save_ProgressFill_Middle"),
            bossBarFrame = Tex("T_UI_Boss_Health_Frame"),
            bossBarFill = Tex("T_UI_Boss_Health_Fill"),
            tooltip = Tex("TalentScreen/T_UI_Talent_Tooltip_Panel"),
            wallBackdrop = Tex("TalentScreen/T_BG_RearWall"),
        };

        private static void ImportUiTextures()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Ui }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.Contains("/old/")) continue;
                if (!(AssetImporter.GetAtPath(path) is TextureImporter imp)) continue;
                if (imp.npotScale == TextureImporterNPOTScale.None && !imp.mipmapEnabled && imp.wrapMode == TextureWrapMode.Clamp) continue;
                imp.npotScale = TextureImporterNPOTScale.None;
                imp.mipmapEnabled = false;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.alphaIsTransparency = true;
                imp.SaveAndReimport();
            }
        }

        // ================================================================ scene

        public static void BuildScene(GameConfig cfg)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BattleSceneBuilder.ImportTextures();
            var lib = BattleFxLibraryBuilder.Build();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 9f;
            cam.transform.position = new Vector3(0f, 0.6f, -10f);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.2f, 0.27f, 0.17f);
            camGo.AddComponent<AudioListener>();

            var mapGo = new GameObject("Map");
            var map = mapGo.AddComponent<BattleMap>();
            map.size = new Vector2(40f, 24f);
            map.seasons = BattleSceneBuilder.SeasonLayers.Select(kv => new SeasonLayers
            {
                season = kv.Key,
                layers = kv.Value.Select(BattleSceneBuilder.LoadMapSprite).Where(s => s != null).ToList(),
            }).ToList();
            map.Build();

            var fxGo = new GameObject("BattleFx");
            var fx = fxGo.AddComponent<BattleFx>();
            fx.library = lib;

            var battleGo = new GameObject("Battle");
            var battle = battleGo.AddComponent<BattleController>();
            battle.config = cfg;
            battle.database = AssetDatabase.LoadAssetAtPath<UnitDatabase>("Assets/Game/Units/UnitDatabase.asset");
            battle.fx = fx;
            battle.map = map;

            var uiGo = new GameObject("GameUI");
            var ui = uiGo.AddComponent<GameUI>();
            ui.config = cfg;
            ui.battle = battle;
            ui.fx = fx;
            ui.map = map;

            EditorSceneManager.SaveScene(scene, ScenePath);
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            Debug.Log($"[Giữ Thành] Đã tạo {ScenePath}. Bấm Play để chơi.");
        }
    }
}
