using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using GameThuThanh.Units;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace GameThuThanh.Units.EditorTools
{
    /// <summary>
    /// Chuyển tài nguyên unit sang quản lý theo từng loại unit:
    ///   1. Gom sprite sheet vào  Assets/Tai Nguyen/Units/&lt;Unit&gt;/
    ///   2. Cắt mỗi sheet 4x4 (16 khung, 256px)
    ///   3. Tạo Assets/Game/Units/&lt;Unit&gt;/&lt;Unit&gt;_Data.asset + &lt;Unit&gt;.prefab
    ///      và Assets/Game/Units/UnitDatabase.asset
    /// Chạy lại nhiều lần được: không đổi GUID, không ghi đè chỉ số đã chỉnh.
    /// </summary>
    public static class UnitAssetOrganizer
    {
        private const string SpriteRoot = "Assets/Tai Nguyen/Units";
        private const string GameRoot = "Assets/Game/Units";
        private const int Columns = 4;
        private const int Rows = 4;
        private const float Fps = 12f;

        private static readonly string[] Kinds = { "Alive", "Undead", "Mask" };
        private static readonly string[] States = { "Idle", "Walk", "Attack" };

        // Sheet chuẩn: T_Plains_<Unit>_<Alive|Undead|Mask>_<Idle|Walk|Attack>
        private static readonly Regex UnitSheet =
            new Regex(@"^T_Plains_([A-Za-z]+)_(Alive|Undead|Mask)_(Idle|Walk|Attack)$");

        // Sheet không có tên unit (ông phù thủy áo đỏ): T_Plains_<Idle|Walk|Heal>_<Alive|Undead|Mask>
        private static readonly Regex WizardSheet =
            new Regex(@"^T_Plains_(Idle|Walk|Heal)_(Alive|Undead|Mask)$");

        private static readonly Dictionary<string, UnitStats> DefaultStats = new Dictionary<string, UnitStats>
        {
            { "Peasant",    S(60, 6, 0.8f, 1.0f, 1.6f, 25) },
            { "Worker",     S(50, 3, 0.8f, 1.2f, 1.6f, 20) },
            { "Knight",     S(160, 14, 0.9f, 1.1f, 1.3f, 80) },
            { "Paladin",    S(220, 18, 0.9f, 1.2f, 1.2f, 120) },
            { "Cavalryman", S(180, 20, 1.0f, 1.3f, 2.6f, 140) },
            { "Archer",     S(70, 10, 5.0f, 1.4f, 1.5f, 60) },
            { "Mage",       S(70, 16, 4.5f, 1.8f, 1.3f, 90) },
            { "Archmage",   S(110, 30, 5.0f, 2.5f, 1.2f, 180) },
            { "Wizard",     S(80, 12, 3.5f, 2.0f, 1.3f, 100) }, // damage = lượng hồi máu
            { "Sheep",      S(40, 0, 0.5f, 1.0f, 1.8f, 10) },
        };

        private static UnitStats S(int hp, int dmg, float range, float cd, float speed, int cost) =>
            new UnitStats { maxHealth = hp, damage = dmg, attackRange = range, attackCooldown = cd, moveSpeed = speed, cost = cost };

        // ---------------------------------------------------------------- menu

        [MenuItem("Tools/Units/Chạy tất cả (gom + cắt + tạo prefab)", priority = 0)]
        public static void RunAll()
        {
            OrganizeSprites();
            SliceAllSheets();
            BuildDefinitionsAndPrefabs();
            Debug.Log("[Units] Hoàn tất. Xem Assets/Game/Units.");
        }

        [MenuItem("Tools/Units/1. Gom sprite theo từng unit", priority = 20)]
        public static void OrganizeSprites()
        {
            int moved = 0;
            var paths = AssetDatabase.FindAssets("t:Texture2D", new[] { SpriteRoot })
                .Select(AssetDatabase.GUIDToAssetPath).ToList();
            foreach (string path in paths)
            {
                if (!TryParse(Path.GetFileNameWithoutExtension(path), out string unit, out string kind, out string state))
                    continue;

                string folder = $"{SpriteRoot}/{unit}";
                EnsureFolder(folder);
                string target = $"{folder}/T_Plains_{unit}_{kind}_{state}{Path.GetExtension(path)}";
                if (path == target) continue;

                string err = AssetDatabase.MoveAsset(path, target); // giữ nguyên GUID
                if (string.IsNullOrEmpty(err)) moved++;
                else Debug.LogWarning($"[Units] Không chuyển được {path}: {err}");
            }
            AssetDatabase.Refresh();
            Debug.Log($"[Units] Đã gom {moved} sprite sheet vào {SpriteRoot}/<Unit>/");
        }

        [MenuItem("Tools/Units/2. Cắt sprite sheet 4x4", priority = 21)]
        public static void SliceAllSheets()
        {
            int count = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { SpriteRoot }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!TryParse(Path.GetFileNameWithoutExtension(path), out _, out string kind, out _)) continue;
                if (SliceSheet(path, kind == "Mask")) count++;
            }
            AssetDatabase.Refresh();
            Debug.Log($"[Units] Đã cắt {count} sprite sheet.");
        }

        [MenuItem("Tools/Units/3. Tạo UnitDefinition + Prefab", priority = 22)]
        public static void BuildDefinitionsAndPrefabs()
        {
            EnsureFolder(GameRoot);
            var definitions = new List<UnitDefinition>();

            foreach (string unitFolder in AssetDatabase.GetSubFolders(SpriteRoot).OrderBy(f => f))
            {
                string unit = Path.GetFileName(unitFolder);
                var sheets = LoadSheets(unitFolder, unit);
                if (sheets.Count == 0) continue; // vd. Moriana (Spine) – bỏ qua

                string outFolder = $"{GameRoot}/{unit}";
                EnsureFolder(outFolder);

                var def = LoadOrCreateDefinition(outFolder, unit);
                FillSkins(def, sheets);
                def.prefab = BuildPrefab(outFolder, unit, def);
                EditorUtility.SetDirty(def);
                definitions.Add(def);
            }

            BuildDatabase(definitions);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Units] Đã tạo/cập nhật {definitions.Count} unit: {string.Join(", ", definitions.Select(d => d.unitId))}");
        }

        // ---------------------------------------------------------------- bước 1

        private static bool TryParse(string fileName, out string unit, out string kind, out string state)
        {
            var m = UnitSheet.Match(fileName);
            if (m.Success)
            {
                unit = m.Groups[1].Value;
                kind = m.Groups[2].Value;
                state = m.Groups[3].Value;
                return true;
            }
            m = WizardSheet.Match(fileName);
            if (m.Success)
            {
                unit = "Wizard";
                kind = m.Groups[2].Value;
                state = m.Groups[1].Value == "Heal" ? "Attack" : m.Groups[1].Value;
                return true;
            }
            unit = kind = state = null;
            return false;
        }

        // ---------------------------------------------------------------- bước 2

        private static bool SliceSheet(string path, bool isMask)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return false;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 100;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            // Mask: nền đen -> trong suốt, phần trắng -> nhận màu đội
            importer.alphaSource = isMask ? TextureImporterAlphaSource.FromGrayScale : TextureImporterAlphaSource.FromInput;

            var factory = new SpriteDataProviderFactories();
            factory.Init();
            var provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();

            // Giữ spriteID cũ (theo tên) để không làm hỏng tham chiếu khi chạy lại
            var existing = provider.GetSpriteRects().ToDictionary(r => r.name, r => r.spriteID);

            importer.GetSourceTextureWidthAndHeight(out int width, out int height);
            float cellW = (float)width / Columns;
            float cellH = (float)height / Rows;
            string baseName = Path.GetFileNameWithoutExtension(path);

            var rects = new List<SpriteRect>();
            for (int row = 0; row < Rows; row++)
            for (int col = 0; col < Columns; col++)
            {
                int index = row * Columns + col; // đọc từ trái->phải, trên->dưới
                string name = $"{baseName}_{index:00}";
                rects.Add(new SpriteRect
                {
                    name = name,
                    spriteID = existing.TryGetValue(name, out var id) ? id : GUID.Generate(),
                    rect = new Rect(col * cellW, height - (row + 1) * cellH, cellW, cellH),
                    alignment = SpriteAlignment.BottomCenter,
                    pivot = new Vector2(0.5f, 0f),
                });
            }
            provider.SetSpriteRects(rects.ToArray());

            var nameIds = provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
            nameIds?.SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));

            provider.Apply();
            importer.SaveAndReimport();
            return true;
        }

        // ---------------------------------------------------------------- bước 3

        /// key = "<Kind>_<State>", value = 16 sprite đã sắp theo thứ tự khung
        private static Dictionary<string, Sprite[]> LoadSheets(string unitFolder, string unit)
        {
            var result = new Dictionary<string, Sprite[]>();
            foreach (string kind in Kinds)
            foreach (string state in States)
            {
                string path = $"{unitFolder}/T_Plains_{unit}_{kind}_{state}.png";
                var sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>()
                    .OrderBy(s => s.name, System.StringComparer.Ordinal).ToArray();
                if (sprites.Length > 0) result[$"{kind}_{state}"] = sprites;
            }
            return result;
        }

        private static UnitDefinition LoadOrCreateDefinition(string folder, string unit)
        {
            string path = $"{folder}/{unit}_Data.asset";
            var def = AssetDatabase.LoadAssetAtPath<UnitDefinition>(path);
            if (def != null) return def;

            def = ScriptableObject.CreateInstance<UnitDefinition>();
            def.unitId = unit;
            def.displayName = unit;
            if (DefaultStats.TryGetValue(unit, out var stats)) def.stats = stats;
            def.artFacesLeft = false; // toàn bộ sprite trong Tai Nguyen quay mặt sang phải
            AssetDatabase.CreateAsset(def, path);
            return def;
        }

        private static void FillSkins(UnitDefinition def, Dictionary<string, Sprite[]> sheets)
        {
            // Giữ fps/loop người dùng đã chỉnh nếu skin đã tồn tại
            var old = def.skins.Where(s => s != null).ToDictionary(s => s.faction);
            def.skins.Clear();

            foreach (var faction in new[] { UnitFaction.Alive, UnitFaction.Undead })
            {
                string body = faction.ToString();
                if (!States.Any(st => sheets.ContainsKey($"{body}_{st}"))) continue;

                old.TryGetValue(faction, out var prev);
                def.skins.Add(new UnitSkin
                {
                    faction = faction,
                    idle = MakeClip(sheets, body, "Idle", prev?.idle, true),
                    walk = MakeClip(sheets, body, "Walk", prev?.walk, true),
                    attack = MakeClip(sheets, body, "Attack", prev?.attack, false),
                });
            }

            if (def.icon == null && def.skins.Count > 0 && def.skins[0].idle.IsValid)
                def.icon = def.skins[0].idle.frames[0];
        }

        private static SpriteAnimClip MakeClip(Dictionary<string, Sprite[]> sheets, string body, string state,
            SpriteAnimClip prev, bool loop)
        {
            sheets.TryGetValue($"{body}_{state}", out var frames);
            sheets.TryGetValue($"Mask_{state}", out var mask);
            return new SpriteAnimClip
            {
                frames = frames ?? new Sprite[0],
                maskFrames = mask ?? new Sprite[0],
                fps = prev != null && prev.fps > 0 ? prev.fps : Fps,
                loop = prev?.loop ?? loop,
            };
        }

        private static GameObject BuildPrefab(string folder, string unit, UnitDefinition def)
        {
            string path = $"{folder}/{unit}.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);

            // Prefab đã có: chỉ cập nhật tham chiếu, giữ nguyên những gì đã chỉnh tay
            GameObject root = existing != null ? PrefabUtility.LoadPrefabContents(path) : new GameObject(unit);
            try
            {
                var bodyTf = root.transform.Find("Body") ?? new GameObject("Body").transform;
                bodyTf.SetParent(root.transform, false);
                var body = GetOrAdd<SpriteRenderer>(bodyTf.gameObject);

                var maskTf = bodyTf.Find("TeamMask") ?? new GameObject("TeamMask").transform;
                maskTf.SetParent(bodyTf, false);
                var mask = GetOrAdd<SpriteRenderer>(maskTf.gameObject);
                mask.sortingOrder = body.sortingOrder + 1;

                var animator = GetOrAdd<UnitSpriteAnimator>(root);
                animator.body = body;
                animator.mask = mask;

                var u = GetOrAdd<Unit>(root);
                u.definition = def;
                var skin = def.GetSkinOrDefault(u.faction);
                if (skin != null) u.faction = skin.faction;

                // Sprite xem trước trong Editor
                if (skin != null && skin.idle.IsValid)
                {
                    body.sprite = skin.idle.frames[0];
                    mask.sprite = skin.idle.maskFrames.Length > 0 ? skin.idle.maskFrames[0] : null;
                    mask.color = u.teamColor;
                }
                mask.enabled = animator.showMask;

                var col = GetOrAdd<CapsuleCollider2D>(root);
                if (existing == null)
                {
                    col.size = new Vector2(0.8f, 1.1f);
                    col.offset = new Vector2(0f, 0.55f);
                }

                return PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                if (existing != null) PrefabUtility.UnloadPrefabContents(root);
                else Object.DestroyImmediate(root);
            }
        }

        private static void BuildDatabase(List<UnitDefinition> definitions)
        {
            string path = $"{GameRoot}/UnitDatabase.asset";
            var db = AssetDatabase.LoadAssetAtPath<UnitDatabase>(path);
            if (db == null)
            {
                db = ScriptableObject.CreateInstance<UnitDatabase>();
                AssetDatabase.CreateAsset(db, path);
            }
            foreach (var d in definitions)
                if (!db.units.Contains(d)) db.units.Add(d);
            db.units.RemoveAll(d => d == null);
            EditorUtility.SetDirty(db);
        }

        // ---------------------------------------------------------------- tiện ích

        private static T GetOrAdd<T>(GameObject go) where T : Component =>
            go.TryGetComponent(out T c) ? c : go.AddComponent<T>();

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }
}
