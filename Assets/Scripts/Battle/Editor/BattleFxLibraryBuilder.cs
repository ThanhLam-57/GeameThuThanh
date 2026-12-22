using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using GameThuThanh.Units;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace GameThuThanh.Battle.EditorTools
{
    /// <summary>
    /// Tạo Assets/Game/Battle/BattleFxLibrary.asset từ Tai Nguyen (Audio, VFX, Corpses).
    /// Âm thanh được nhóm theo tên file bỏ hậu tố _01, _02...
    /// Quy ước của bộ tài nguyên: "Ally_" / "HCTH_Char_X_Death" = phe Undead (phe người chơi),
    /// "Enemy_" và bản không có "Ally_" = phe Alive (loài người).
    /// </summary>
    public static class BattleFxLibraryBuilder
    {
        private const string Root = "Assets/Tai Nguyen";
        private const string Vfx = Root + "/VFX";
        private const string LibraryPath = "Assets/Game/Battle/BattleFxLibrary.asset";

        // 1 "world unit" trong file .vfx.ini ~ 0.032 đơn vị Unity (unit_size_reference 34.4 ~ 1.1)
        private const float IniScale = 0.032f;

        private static Dictionary<string, AudioClip[]> _audio;

        [MenuItem("Tools/Battle/Tạo thư viện hiệu ứng (VFX + âm thanh)", priority = 2)]
        public static BattleFxLibrary Build()
        {
            ImportSprites();
            ImportAudio();
            _audio = LoadAudioGroups();

            var lib = AssetDatabase.LoadAssetAtPath<BattleFxLibrary>(LibraryPath);
            if (lib == null)
            {
                EnsureFolder(Path.GetDirectoryName(LibraryPath).Replace('\\', '/'));
                lib = ScriptableObject.CreateInstance<BattleFxLibrary>();
                AssetDatabase.CreateAsset(lib, LibraryPath);
            }

            FillCommon(lib);
            lib.units = new List<UnitFxEntry>();
            foreach (var faction in new[] { UnitFaction.Alive, UnitFaction.Undead })
            {
                lib.units.Add(Archer(faction));
                lib.units.Add(Mage(faction));
                lib.units.Add(Archmage(faction));
                lib.units.Add(Knight(faction));
                lib.units.Add(Paladin(faction));
                lib.units.Add(Cavalryman(faction));
                lib.units.Add(Peasant(faction));
                lib.units.Add(Wizard(faction));
                lib.units.Add(Worker(faction));
                lib.units.Add(Sheep(faction));
            }

            var wallHits = new Dictionary<string, string>
            {
                { "Archer", "Archer" }, { "Mage", "Mage" }, { "Archmage", "Archmage" }, { "Knight", "Knight" },
                { "Paladin", "Paladin" }, { "Cavalryman", "Cavalry" }, { "Peasant", "Peasant" }, { "Worker", "Peasant" },
            };
            foreach (var e in lib.units)
                if (wallHits.TryGetValue(e.unitId, out var g)) e.hitWall = Sound($"HCTH_Char_{g}_Hit_Wall", 0.5f, 3);

            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();

            int missing = lib.units.Sum(u => new[] { u.death }.Count(s => !s.HasClips));
            Debug.Log($"[BattleFx] Đã tạo {LibraryPath}: {lib.units.Count} mục, {_audio.Count} nhóm âm thanh. Mục thiếu tiếng chết: {missing}");
            return lib;
        }

        // ================================================================ Chung

        private static void FillCommon(BattleFxLibrary lib)
        {
            lib.hitSparks = Enumerable.Range(0, 11)
                .Select(i => Single($"{Vfx}/Flipbooks/{(i >= 1 && i <= 4 ? "impact" : "Impact")}_{i}.png"))
                .Where(s => s != null).ToArray();
            lib.hitSparkSize = 30f * IniScale;
            lib.bloodSmall = Singles($"{Vfx}/Sprites/Blood", "T_Blood_Small");
            lib.bloodBig = Singles($"{Vfx}/Sprites/Blood", "T_Blood_Big");
            lib.bodyParts = Singles($"{Vfx}/Sprites", "T_Particle_BodyParts_");

            lib.healFx = new FlipbookFx
            {
                frames = Frames($"{Vfx}/Flipbooks/T_Raise_2.png"), fps = 12f, size = 50f * IniScale,
                tint = new Color(1f, 0.95f, 0.6f, 0.95f), offset = new Vector2(0f, 0.5f), randomFlip = true,
            };
            lib.chargeDust = new FlipbookFx
            {
                frames = Frames($"{Vfx}/Flipbooks/T_Smoke_Burst.png"), fps = 24f, size = 1.6f,
                tint = new Color(0.85f, 0.78f, 0.65f, 0.8f), offset = new Vector2(0f, 0.3f),
            };

            lib.battleStart = Sound("HCTH_UI_GameStart", 0.7f, 1);
            lib.battleCharge = Sound("HCTH_Amb_ZoomIN_Battle", 0.7f, 1);
            lib.victory = Sound("HCTH_UI_Victory", 0.8f, 1);
            lib.defeat = Sound("HCTH_UI_Defeat", 0.8f, 1);
            lib.music = AssetDatabase.LoadAssetAtPath<AudioClip>($"{Root}/Audio/Music/Here Comes the Horde - Plains.ogg");
            lib.menuMusic = AssetDatabase.LoadAssetAtPath<AudioClip>($"{Root}/Audio/Music/Here Comes the Horde - Hub Theme.ogg");
            lib.uiClick = Sound("SFX_UI_Click", 0.5f, 2);
            lib.uiHover = Sound("SFX_UI_Hover", 0.25f, 1);
            lib.buildSet = Sound("HCTH_Enviro_Buildings_Set", 0.6f, 2);
            lib.buildUpgrade = Sound("HCTH_Enviro_Buildings_Upgrade", 0.6f, 2);
            lib.buildDemolish = Sound("HCTH_Enviro_Buildings_Demolish", 0.6f, 2);
            lib.talentBuy = Sound("HCTH_UI_SkillTree_Talent_Buy", 0.6f, 2);
            lib.talentFail = Sound("HCTH_UI_SkillTree_Talent_Fail", 0.5f, 1);
            lib.wallDestroy = Sound("HCTH_Enviro_Wall_Destroy", 0.8f, 1);
            lib.skillReady = Sound("HCTH_Skills_Ability_Ready", 0.5f, 1);
            lib.rallyCast = Sound("HCTH_Skills_Rally_Cast", 0.7f, 1);
            lib.waveSpawn = Sound("HCTH_Char_Unit_Lands", 0.4f, 2);
            lib.ambienceSpring = Clips("HCTH_Amb_Spring");
            lib.ambienceAutumn = Clips("HCTH_Amb_Autumn");
            lib.ambienceWinter = Clips("HCTH_Amb_Winter");
        }

        // ================================================================ Từng loại quân

        private static bool Ally(UnitFaction f) => f == UnitFaction.Undead;
        private static string A(UnitFaction f) => Ally(f) ? "Ally_" : "";

        private static UnitFxEntry Base(string id, UnitFaction f, ArmorType armor) =>
            new UnitFxEntry { unitId = id, faction = f, armor = armor };

        private static UnitFxEntry Archer(UnitFaction f)
        {
            var e = Base("Archer", f, ArmorType.Leather);
            e.attackStart = Sound("HCTH_Char_Archer_Bow", 0.45f);
            e.attackRelease = Sound("HCTH_Char_Archer_Bow_Fire", 0.5f, 4);
            e.hitBody = Sound("HCTH_Char_Archer_Hit_Body", 0.55f);
            e.hitLeather = Sound("HCTH_Char_Archer_Hit_Leather", 0.55f);
            e.hitMetal = Sound("HCTH_Char_Archer_Hit_Metal", 0.55f);
            e.hitMounted = Sound("HCTH_Char_Archer_Hit_Horse", 0.55f);
            e.pain = Sound("HCTH_Char_Archer_Pain", 0.5f, 2);
            e.death = Sound("HCTH_Char_Archer_Death", 0.6f);
            e.projectile = new ProjectileFx
            {
                frames = new[] { Single($"{Vfx}/Sprites/T_Arrow_{(Ally(f) ? "Undead" : "Alive")}.png") },
                size = 15f * IniScale * 1.4f, rotationOffset = -35f, speed = 11f, arc = 1.4f,
                trailColor = new Color(1f, 1f, 1f, 0.25f), trailWidth = 0.05f, trailTime = 0.12f,
            };
            e.corpses = Corpses(Ally(f) ? new[] { "T_Corpse_Archer_Undead" } : new[] { "T_Corpse_Archer_Alive" });
            return e;
        }

        private static UnitFxEntry Mage(UnitFaction f)
        {
            var e = Base("Mage", f, ArmorType.Body);
            string p = $"HCTH_Char_{A(f)}Mage_";
            e.attackStart = Sound(p + "Draw", 0.45f);
            e.attackRelease = Sound(p + "Cast", 0.55f);
            e.hitBody = e.hitLeather = e.hitMetal = e.hitMounted = Sound(p + "Impact", 0.6f);
            e.pain = Sound(p + "Pain", 0.5f, 2);
            e.death = Ally(f) ? Sound("SFX_Creature_Minion_Death", 0.6f) : Sound(p + "Pain", 0.65f);
            e.projectile = new ProjectileFx
            {
                frames = Frames($"{Vfx}/Mage/T_Magic_Projectile_{(Ally(f) ? "Undead" : "Alive")}.png"), fps = 12f,
                size = 16f * IniScale * 1.3f, rotateToVelocity = false, speed = 8f, arc = 0.5f,
                trailColor = Ally(f) ? new Color(0.5f, 1f, 0.6f, 0.6f) : new Color(0.55f, 0.75f, 1f, 0.6f),
                trailWidth = 0.22f, trailTime = 0.15f, splashRadius = 0.9f, splashDamage = 0.5f,
            };
            e.impactFx = new FlipbookFx
            {
                frames = Frames($"{Vfx}/Flipbooks/direction_explosion_1.png"), fps = 24f, size = 1.5f,
                tint = Ally(f) ? new Color(0.6f, 1f, 0.7f) : new Color(0.7f, 0.85f, 1f),
            };
            e.corpses = Corpses(Ally(f)
                ? new[] { "T_Mage_Corpse_Undead1", "T_Mage_Corpse_Undead2" }
                : new[] { "T_Corpse_Mage_Alive", "T_Corpse_Mage_1", "T_Corpse_Mage_2" });
            return e;
        }

        private static UnitFxEntry Archmage(UnitFaction f)
        {
            var e = Base("Archmage", f, ArmorType.Body);
            string p = $"HCTH_Char_{A(f)}Archmage_";
            e.attackStart = Sound(p + "Draw", 0.5f);
            e.attackRelease = Sound(p + "Cast", 0.6f);
            e.hitBody = e.hitLeather = e.hitMetal = e.hitMounted = Sound(p + "Impact", 0.7f);
            e.pain = Sound(p + "Pain", 0.55f, 2);
            e.death = Sound("HCTH_Char_Archmage_Death_Explode", 0.75f);
            e.projectile = new ProjectileFx
            {
                frames = Frames($"{Vfx}/Flipbooks/T_Fire_Loop.png"), fps = 24f, size = 1.0f,
                rotateToVelocity = true, rotationOffset = 90f, speed = 7f, arc = 0.8f,
                trailColor = new Color(1f, 0.55f, 0.15f, 0.7f), trailWidth = 0.3f, trailTime = 0.2f,
                splashRadius = 1.4f, splashDamage = 0.6f,
            };
            e.impactFx = new FlipbookFx { frames = Frames($"{Vfx}/Flipbooks/fire_explosion_3.png"), fps = 24f, size = 2.2f };
            e.deathFx = new FlipbookFx { frames = Frames($"{Vfx}/Flipbooks/T_Center_Explosion.png"), fps = 24f, size = 2.4f };
            return e;
        }

        private static UnitFxEntry Knight(UnitFaction f)
        {
            var e = Base("Knight", f, ArmorType.Metal);
            MeleeHits(e, "SFX_Creature_Knight_Attack_");
            e.death = Sound(Ally(f) ? "HCTH_Char_Knight_Death" : "SFX_Creature_Enemy_Knight_Death", 0.6f);
            e.corpses = Corpses(Ally(f)
                ? new[] { "T_Knight_Corpse_Undead1", "T_Knight_Corpse_Undead2", "T_Knight_Corpse_Undead3" }
                : new[] { "T_Corpse_Knight_Alive", "T_Corpse_Knight_1", "T_Corpse_Knight_2" });
            return e;
        }

        private static UnitFxEntry Paladin(UnitFaction f)
        {
            var e = Base("Paladin", f, ArmorType.Metal);
            MeleeHits(e, "SFX_Creature_Paladin_Attack_");
            e.death = Sound(Ally(f) ? "HCTH_Char_Paladin_Death" : "SFX_Creature_Enemy_Paladin_Death", 0.6f);
            e.impactFx = new FlipbookFx
            {
                frames = Frames($"{Vfx}/Flipbooks/T_Paladin_Attack.png").Take(6).ToArray(), fps = 14f, size = 1.4f,
                tint = Ally(f) ? new Color(0.6f, 1f, 0.75f) : Color.white,
            };
            e.corpses = Corpses(Ally(f)
                ? new[] { "T_Paladin_Corpse_Undead1", "T_Paladin_Corpse_Undead2", "T_Paladin_Corpse_Undead3" }
                : new[] { "T_Corpse_Paladin_Alive", "T_Corpse_Paladin_1", "T_Corpse_Paladin_2" });
            return e;
        }

        private static UnitFxEntry Cavalryman(UnitFaction f)
        {
            var e = Base("Cavalryman", f, ArmorType.Mounted);
            MeleeHits(e, "SFX_Creature_Cavalryman_Attack_");
            e.pain = Sound("HCTH_Char_Horse_Pain", 0.5f, 2);
            e.death = Sound(Ally(f) ? "HCTH_Char_Cavalry_Death" : "SFX_Creature_Enemy_Cavalryman_Death", 0.65f);
            e.chargeStart = Sound("HCTH_Char_Cavalry_Charge_Cast", 0.6f, 2);
            e.chargeHit = Sound("HCTH_Char_Cavalry_Charge_Hit", 0.7f);
            e.corpses = Corpses(Ally(f)
                ? new[] { "T_Cavalryman_Corpse_Undead1", "T_Cavalryman_Corpse_Undead2", "T_Cavalryman_Corpse_Undead3" }
                : new[] { "T_Corpse_Cavalryman_Alive", "T_Corpse_Cavalry_1", "T_Corpse_Cavalry_2" });
            return e;
        }

        private static UnitFxEntry Peasant(UnitFaction f)
        {
            var e = Base("Peasant", f, ArmorType.Leather);
            var normal = Ally(f) ? Sound("HCTH_Char_Ally_Peasant_Attack_Bone", 0.55f) : Sound("HCTH_Char_Peasant_Attack", 0.55f);
            e.hitBody = e.hitLeather = e.hitMounted = normal;
            e.hitMetal = Sound("HCTH_Char_Peasant_Attack_Metal", 0.55f);
            e.death = Sound(Ally(f) ? "HCTH_Char_Peasant_Death" : "SFX_Creature_Enemy_Peasant_Death", 0.6f);
            e.corpses = Corpses(Ally(f)
                ? Enumerable.Range(1, 6).Select(i => $"T_Peasant_Corpse_Undead{i}").ToArray()
                : new[] { "T_Corpse_Peasant_Alive", "T_Corpse_Peasant_1", "T_Corpse_Peasant_2" });
            return e;
        }

        private static UnitFxEntry Wizard(UnitFaction f)
        {
            var e = Base("Wizard", f, ArmorType.Body);
            e.attackStart = Sound("HCTH_Skills_Worker_Inspiration", 0.4f, 2);
            e.attackRelease = Sound("HCTH_Skills_Rally_Cast", 0.45f, 2);
            e.pain = Sound($"HCTH_Char_{A(f)}Mage_Pain", 0.5f, 2);
            e.death = Ally(f) ? Sound("SFX_Creature_Minion_Death", 0.6f) : Sound("HCTH_Char_Mage_Pain", 0.65f);
            e.corpses = Corpses(new[] { Ally(f) ? "T_Priest_Corpse_Undead" : "T_Priest_Corpse_Alive" });
            return e;
        }

        private static UnitFxEntry Worker(UnitFaction f)
        {
            var e = Base("Worker", f, ArmorType.Leather);
            e.hitBody = e.hitLeather = e.hitMetal = e.hitMounted = Sound("HCTH_Skills_Worker_Hammer_Strike", 0.5f);
            e.death = Sound("HCTH_Char_Peasant_Death", 0.6f);
            return e;
        }

        private static UnitFxEntry Sheep(UnitFaction f)
        {
            var e = Base("Sheep", f, ArmorType.Body);
            e.death = Sound("HCTH_Char_Sheep_Death", 0.6f);
            e.deathFx = new FlipbookFx { frames = Frames($"{Vfx}/Flipbooks/T_Sheep_Explosion.png"), fps = 18f, size = 3f };
            return e;
        }

        private static void MeleeHits(UnitFxEntry e, string prefix)
        {
            e.hitBody = Sound(prefix + "Body", 0.6f);
            e.hitLeather = Sound(prefix + "Leather", 0.6f);
            e.hitMetal = Sound(prefix + "Metal", 0.6f);
            e.hitMounted = e.hitMetal;
        }

        // ================================================================ Âm thanh

        private static Dictionary<string, AudioClip[]> LoadAudioGroups()
        {
            var suffix = new Regex(@"_\d+$");
            return AssetDatabase.FindAssets("t:AudioClip", new[] { $"{Root}/Audio" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .GroupBy(p => suffix.Replace(Path.GetFileNameWithoutExtension(p), ""))
                .ToDictionary(g => g.Key, g => g.OrderBy(p => p).Select(AssetDatabase.LoadAssetAtPath<AudioClip>).ToArray());
        }

        private static AudioClip[] Clips(string group)
        {
            if (_audio.TryGetValue(group, out var clips)) return clips;
            Debug.LogWarning($"[BattleFx] Không tìm thấy nhóm âm thanh: {group}");
            return new AudioClip[0];
        }

        private static SoundSet Sound(string group, float volume, int maxVoices = 3) =>
            new SoundSet { clips = Clips(group), volume = volume, maxVoices = maxVoices };

        private static void ImportAudio()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { $"{Root}/Audio" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(path) is AudioImporter imp)) continue;
                bool longClip = path.Contains("/Music/") || path.Contains("/Ambience/") || path.Contains("/Dialogues/");
                var s = imp.defaultSampleSettings;
                var want = longClip ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
                if (s.loadType == want) continue;
                s.loadType = want;
                imp.defaultSampleSettings = s;
                imp.SaveAndReimport();
            }
        }

        // ================================================================ Sprite

        private static void ImportSprites()
        {
            // Flipbook nhiều khung: (file, cột, hàng)
            var grids = new (string file, int c, int r)[]
            {
                ("Flipbooks/direction_explosion_1.png", 4, 4),
                ("Flipbooks/fire_explosion_3.png", 4, 4),
                ("Flipbooks/T_Fire_Loop.png", 4, 4),
                ("Flipbooks/T_Center_Explosion.png", 4, 4),
                ("Flipbooks/T_Smoke_Burst.png", 4, 4),
                ("Flipbooks/T_Paladin_Attack.png", 4, 2),
                ("Flipbooks/T_Raise.png", 4, 2),
                ("Flipbooks/T_Raise_2.png", 4, 2),
                ("Flipbooks/T_Sheep_Explosion.png", 4, 2),
                ("Mage/T_Magic_Projectile_Alive.png", 2, 2),
                ("Mage/T_Magic_Projectile_Undead.png", 2, 2),
            };
            foreach (var g in grids) SliceGrid($"{Vfx}/{g.file}", g.c, g.r);

            var singles = new List<string>();
            singles.AddRange(Directory.GetFiles($"{Vfx}/Flipbooks", "*mpact_*.png"));
            singles.AddRange(Directory.GetFiles($"{Vfx}/Sprites", "*.png", SearchOption.AllDirectories));
            singles.AddRange(Directory.GetFiles($"{Root}/Corpses", "*.png"));
            foreach (var f in singles) MakeSingle(f.Replace('\\', '/'));
        }

        private static void MakeSingle(string path)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter imp)) return;
            if (imp.textureType == TextureImporterType.Sprite && imp.spriteImportMode == SpriteImportMode.Single) return;
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.spritePixelsPerUnit = 256f;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = true;
            imp.SaveAndReimport();
        }

        private static void SliceGrid(string path, int cols, int rows)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter imp)) return;
            string baseName = Path.GetFileNameWithoutExtension(path);
            if (imp.spriteImportMode == SpriteImportMode.Multiple &&
                AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().Count() == cols * rows) return;

            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Multiple;
            imp.spritePixelsPerUnit = 256f;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.maxTextureSize = 4096;

            var factory = new SpriteDataProviderFactories();
            factory.Init();
            var provider = factory.GetSpriteEditorDataProviderFromObject(imp);
            provider.InitSpriteEditorDataProvider();
            var existing = provider.GetSpriteRects().ToDictionary(r => r.name, r => r.spriteID);

            imp.GetSourceTextureWidthAndHeight(out int w, out int h);
            float cw = (float)w / cols, ch = (float)h / rows;
            var rects = new List<SpriteRect>();
            for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++)
            {
                string name = $"{baseName}_{r * cols + c:00}";
                rects.Add(new SpriteRect
                {
                    name = name,
                    spriteID = existing.TryGetValue(name, out var id) ? id : GUID.Generate(),
                    rect = new Rect(c * cw, h - (r + 1) * ch, cw, ch),
                    alignment = SpriteAlignment.Center,
                    pivot = new Vector2(0.5f, 0.5f),
                });
            }
            provider.SetSpriteRects(rects.ToArray());
            provider.GetDataProvider<ISpriteNameFileIdDataProvider>()
                ?.SetNameFileIdPairs(rects.Select(x => new SpriteNameFileIdPair(x.name, x.spriteID)));
            provider.Apply();
            imp.SaveAndReimport();
        }

        private static Sprite Single(string path) => AssetDatabase.LoadAssetAtPath<Sprite>(path);

        private static Sprite[] Singles(string folder, string prefix) =>
            Directory.GetFiles(folder, prefix + "*.png")
                .Select(p => Single(p.Replace('\\', '/'))).Where(s => s != null).ToArray();

        private static Sprite[] Frames(string path) =>
            AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>()
                .OrderBy(s => s.name, System.StringComparer.Ordinal).ToArray();

        private static Sprite[] Corpses(string[] names) =>
            names.Select(n => Single($"{Root}/Corpses/{n}.png")).Where(s => s != null).ToArray();

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }
}
