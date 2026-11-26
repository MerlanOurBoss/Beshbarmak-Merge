using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

namespace Beshbarmak.EditorTools
{
    /// <summary>
    /// Builds Assets/Scenes/Game.unity from the baked art (see Tools/bake/bake.py):
    /// texture import settings, fonts, data, the dish prefab, the field, HUD and dialogs.
    /// Menu: Beshbarmak / Rebuild Game Scene. Existing data (catalog values, physics material) is kept;
    /// only missing catalog fields are filled in.
    /// </summary>
    public static class GameBuilder
    {
        const string DishDir = "Assets/Art/Dishes";
        const string SprDir = "Assets/Art/Sprites";
        const string FontDir = "Assets/Fonts";
        const string DataDir = "Assets/Data";
        const string PrefabPath = "Assets/Prefabs/Dish.prefab";
        const string ScenePath = "Assets/Scenes/Game.unity";

        static readonly Color TitleCol = Hex.C("#b4600f");
        static readonly Color Ink = Hex.C("#4a2a12");
        static readonly Color Cream = Hex.Rgba(255, 236, 180, 0.9f);
        static readonly Color BtnInk = Hex.C("#ffe9a8");

        class DishText
        {
            public readonly string kz, ru, en, dRu, dKz, dEn, fRu, fKz, fEn, col;

            public DishText(string kz, string ru, string en, string dRu, string dKz, string dEn, string fRu, string fKz, string fEn, string col)
            {
                this.kz = kz; this.ru = ru; this.en = en;
                this.dRu = dRu; this.dKz = dKz; this.dEn = dEn;
                this.fRu = fRu; this.fKz = fKz; this.fEn = fEn;
                this.col = col;
            }
        }

        static readonly DishText[] Dishes =
        {
            new("Құрт", "Курт", "Kurt",
                "Шарики из сушёного солёного творога", "Тұздалып кептірілген сүзбе", "Balls of dried salted curd",
                "Кочевники сушили курт на солнце — он хранится месяцами и не портится в дороге.",
                "Көшпенділер құртты күнге кептірген — ол айлар бойы сақталып, жолда бұзылмайды.",
                "Nomads dried kurt in the sun — it keeps for months and never spoils on the road.", "#f3ecd8"),
            new("Бауырсақ", "Баурсак", "Baursak",
                "Пышные пончики, жаренные в казане", "Қазанда майға пісірілген бауырсақ", "Fluffy dough puffs fried in a kazan",
                "Ни один праздник не обходится без баурсаков — их подают гостям первыми, к чаю.",
                "Бірде-бір той бауырсақсыз өтпейді — оны қонаққа алдымен шаймен бірге ұсынады.",
                "No celebration goes without baursaks — they are served to guests first, with tea.", "#f0b04a"),
            new("Қымыз", "Кумыс", "Kumis",
                "Напиток из кобыльего молока в кесе", "Бие сүтінен ашытылған сусын", "Fermented mare's milk in a bowl",
                "Кумыс заквашивают в кожаном сосуде «саба» и долго взбивают деревянной мутовкой «піспек».",
                "Қымызды теріден жасалған сабада ашытып, піспекпен ұзақ піседі.",
                "Kumis is fermented in a leather vessel called a saba and churned with a wooden plunger.", "#ffffff"),
            new("Самса", "Самса", "Samsa",
                "Пирожок с мясом из тандыра", "Тандырда пісірілген етті самса", "Meat pastry baked in a tandoor",
                "Самсу лепят прямо на стенки раскалённого тандыра — так она получается хрустящей.",
                "Самсаны қызған тандырдың қабырғасына жапсырып пісіреді — сондықтан ол қытырлақ болады.",
                "Samsa is stuck to the walls of a hot tandoor oven, which makes it crispy.", "#e9a248"),
            new("Мәнті", "Манты", "Manty",
                "Большие пельмени на пару", "Буға пісірілген етті тағам", "Big steamed dumplings",
                "Манты готовят на пару в многоярусной кастрюле и едят руками.",
                "Мәнтіні көп қабатты қазанда буға пісіріп, қолмен жейді.",
                "Manty are steamed in a tall multi-tier pot and eaten by hand.", "#efd598"),
            new("Шелпек", "Шельпек", "Shelpek",
                "Тонкие лепёшки, жаренные в масле", "Майға пісірілген жұқа нан", "Thin flatbreads fried in oil",
                "По обычаю «жеті шелпек» пекут семь лепёшек в память о предках.",
                "«Жеті шелпек» дәстүрі бойынша аруақтарды еске алып, жеті шелпек пісіреді.",
                "By the custom of 'zheti shelpek', seven flatbreads are made in memory of ancestors.", "#f0c468"),
            new("Қазы", "Казы", "Kazy",
                "Колбаса из конины — деликатес", "Жылқы етінен жасалған шұжық", "Horse-meat sausage, a delicacy",
                "Казы делают из рёберного мяса конины вместе с жиром — это почётное угощение для гостей.",
                "Қазыны жылқының қабырға етінен майымен бірге жасайды — бұл қонаққа арналған құрметті ас.",
                "Kazy is made from horse rib meat with its fat — an honoured treat for guests.", "#b5785e"),
            new("Лағман", "Лагман", "Lagman",
                "Лапша с мясом и овощами", "Етті, көкөністі кеспе", "Noodles with meat and vegetables",
                "Тесто для лагмана не раскатывают, а вытягивают руками в длинную тонкую лапшу.",
                "Лағманның қамырын жаймайды, қолмен созып, ұзын жіңішке кеспе жасайды.",
                "Lagman dough isn't rolled out — it's stretched by hand into long thin noodles.", "#e2c27f"),
            new("Қуырдақ", "Куырдак", "Kuyrdak",
                "Жаркое из мяса, печени и картофеля", "Ет, бауыр және картоптан қуырылған тағам", "Fried meat, liver and potatoes",
                "Куырдак жарят в казане сразу после забоя скота — из свежего мяса, печени и сердца.",
                "Қуырдақты мал сойылған соң бірден қазанда жас ет, бауыр мен жүректен қуырады.",
                "Kuyrdak is fried in a kazan right after slaughter — from fresh meat, liver and heart.", "#c98a4b"),
            new("Шақ-шақ", "Чак-чак", "Shak-shak",
                "Сладость из теста в мёду", "Балға батырылған тәтті", "Fried dough sweet in honey",
                "Чак-чак пришёл из татарской кухни; на свадьбах его подают горкой, политой мёдом.",
                "Шақ-шақ татар асханасынан келген; тойда оны балға батырып, үйіп қояды.",
                "Shak-shak came from Tatar cuisine; at weddings it's served as a honey-soaked mound.", "#f3b94a"),
            new("Бешбармақ", "Бешбармак", "Beshbarmak",
                "Главное блюдо праздничного дастархана", "Дастарқанның төрі — ұлттық тағам", "The main dish of a festive dastarkhan",
                "«Бешбармак» значит «пять пальцев»: его едят руками, а голову барана подают самому почётному гостю.",
                "«Бешбармақ» — «бес саусақ» деген сөз: оны қолмен жейді, ал басты ең құрметті қонаққа тартады.",
                "'Beshbarmak' means 'five fingers': it's eaten by hand, and the sheep's head goes to the most honoured guest.", "#f2c448"),
        };
        static readonly float[] Radii = { 17, 23, 30, 38, 48, 59, 70, 78, 88, 102, 118 };
        static readonly int[] Scores = { 1, 3, 6, 10, 16, 25, 38, 56, 80, 115, 160 };

        [MenuItem("Beshbarmak/Rebuild Game Scene")]
        public static void RebuildAll()
        {
            ConfigureTextures();
            var black = EnsureFont("Roboto-Black");
            var bold = EnsureFont("Roboto-Bold");
            var particleMat = EnsureMaterial("Assets/Art/Materials/Particle.mat", AssetDatabase.LoadAssetAtPath<Texture2D>($"{SprDir}/circle.png"));
            var lineMat = EnsureMaterial("Assets/Art/Materials/Line.mat", null);
            var phys = EnsurePhysicsMaterial();
            var catalog = EnsureCatalog();
            var prefab = EnsureDishPrefab(phys);
            ConfigureProject();
            AssetDatabase.SaveAssets();
            BuildScene(catalog, prefab, phys, black, bold, particleMat, lineMat);
            Debug.Log("Beshbarmak: scene rebuilt at " + ScenePath);
        }

        // ================================================================== assets

        struct Spec
        {
            public float ppu;
            public Vector4 border; // left, bottom, right, top (pixels)
            public bool repeat, mips;
            public int maxSize;
        }

        static Spec SpecFor(string name)
        {
            if (name.StartsWith("dish")) return new Spec { ppu = 100, mips = true, maxSize = 512 };
            switch (name)
            {
                case "frame": return new Spec { ppu = 200, maxSize = 4096 };
                case "page_grad": return new Spec { ppu = 100, maxSize = 512 };
                case "page_tile": return new Spec { ppu = 200, repeat = true, maxSize = 512 };
                case "card": return new Spec { ppu = 200, border = new Vector4(56, 56, 56, 56), maxSize = 256 };
                case "card_shadow": return new Spec { ppu = 200, border = new Vector4(148, 148, 148, 148), maxSize = 512 };
                case "cta_teal":
                case "cta_gold":
                case "cta_teal_down":
                case "cta_gold_down": return new Spec { ppu = 200, border = new Vector4(48, 0, 48, 0), maxSize = 256 };
                case "item": return new Spec { ppu = 200, border = new Vector4(24, 24, 24, 24), maxSize = 128 };
                case "badge": return new Spec { ppu = 200, border = new Vector4(26, 0, 26, 0), maxSize = 128 };
                case "slider_bg":
                case "slider_fill": return new Spec { ppu = 200, border = new Vector4(12, 0, 12, 0), maxSize = 128 };
                case "knob": return new Spec { ppu = 200, maxSize = 64 };
                case "toast": return new Spec { ppu = 200, maxSize = 1024 };
                case "dash_h":
                case "dash_v": return new Spec { ppu = 400, repeat = true, maxSize = 128 };
                case "circle": return new Spec { ppu = 128, mips = true, maxSize = 128 };
                default: return new Spec { ppu = 400, maxSize = 256 }; // round buttons, icons, stars, hand, white
            }
        }

        static void ConfigureTextures()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { DishDir, SprDir }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) continue;
                var s = SpecFor(Path.GetFileNameWithoutExtension(path));
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.spritePixelsPerUnit = s.ppu;
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = s.mips;
                ti.wrapMode = s.repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                ti.filterMode = FilterMode.Bilinear;
                ti.maxTextureSize = s.maxSize;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                var ts = new TextureImporterSettings();
                ti.ReadTextureSettings(ts);
                ts.spriteMeshType = SpriteMeshType.FullRect;
                ts.spriteAlignment = (int)SpriteAlignment.Center;
                ti.SetTextureSettings(ts);
                ti.spriteBorder = s.border;
                ti.SaveAndReimport();
            }
        }

        static TMP_FontAsset EnsureFont(string name)
        {
            Directory.CreateDirectory(FontDir);
            string ttf = $"{FontDir}/{name}.ttf";
            if (!File.Exists(ttf))
            {
                // Roboto ships with Unity's com.unity.searcher package (Apache 2.0) and covers Kazakh Cyrillic.
                File.Copy(FileUtil.GetPhysicalPath($"Packages/com.unity.searcher/Editor/Resources/FlatSkin/Font/{name}.ttf"), ttf);
                AssetDatabase.ImportAsset(ttf);
            }

            string path = $"{FontDir}/{name} SDF.asset";
            var fa = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (fa == null)
            {
                var font = AssetDatabase.LoadAssetAtPath<Font>(ttf);
                fa = TMP_FontAsset.CreateFontAsset(font, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
                fa.name = name + " SDF";
                AssetDatabase.CreateAsset(fa, path);
                fa.atlasTextures[0].name = name + " SDF Atlas";
                AssetDatabase.AddObjectToAsset(fa.atlasTextures[0], fa);
                fa.material.name = name + " SDF Material";
                AssetDatabase.AddObjectToAsset(fa.material, fa);
            }
            fa.TryAddCharacters(Charset(), out string _, false);
            EditorUtility.SetDirty(fa);
            AssetDatabase.SaveAssets();
            return fa;
        }

        static string Charset()
        {
            var sb = new StringBuilder(" 0123456789+-–—:;!?.,()«»\"'←→/·×");
            for (char c = 'А'; c <= 'я'; c++) sb.Append(c);
            sb.Append("ЁёӘәҒғҚқҢңӨөҰұҮүҺһІі");
            for (char c = 'A'; c <= 'z'; c++) sb.Append(c);
            sb.Append(Loc.AllText());
            foreach (var d in Dishes) sb.Append(d.kz).Append(d.ru).Append(d.en).Append(d.dRu).Append(d.dKz).Append(d.dEn).Append(d.fRu).Append(d.fKz).Append(d.fEn);
            return new string(sb.ToString().Distinct().ToArray());
        }

        static Material EnsureMaterial(string path, Texture tex)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Sprites/Default"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.mainTexture = tex;
            EditorUtility.SetDirty(m);
            return m;
        }

        static PhysicsMaterial2D EnsurePhysicsMaterial()
        {
            const string path = "Assets/Physics/Dish.physicsMaterial2D";
            var m = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(path);
            if (m != null) return m;
            Directory.CreateDirectory("Assets/Physics");
            m = new PhysicsMaterial2D("Dish") { friction = 0.32f, bounciness = 0.15f };
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static DishCatalog EnsureCatalog()
        {
            Directory.CreateDirectory(DataDir);
            string path = $"{DataDir}/DishCatalog.asset";
            var cat = AssetDatabase.LoadAssetAtPath<DishCatalog>(path);
            if (cat == null)
            {
                cat = ScriptableObject.CreateInstance<DishCatalog>();
                cat.dishes = new DishInfo[Dishes.Length];
                for (int i = 0; i < Dishes.Length; i++)
                    cat.dishes[i] = new DishInfo { kz = Dishes[i].kz, ru = Dishes[i].ru, color = Hex.C(Dishes[i].col), radius = Radii[i], score = Scores[i] };
                AssetDatabase.CreateAsset(cat, path);
            }
            // Fill only what is missing, so values tuned in the Inspector survive a rebuild.
            for (int i = 0; i < cat.dishes.Length && i < Dishes.Length; i++)
            {
                var d = cat.dishes[i];
                var t = Dishes[i];
                d.en = Fill(d.en, t.en);
                d.descRu = Fill(d.descRu, t.dRu);
                d.descKz = Fill(d.descKz, t.dKz);
                d.descEn = Fill(d.descEn, t.dEn);
                d.factRu = Fill(d.factRu, t.fRu);
                d.factKz = Fill(d.factKz, t.fKz);
                d.factEn = Fill(d.factEn, t.fEn);
                if (d.sprite == null) d.sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{DishDir}/dish_{i:00}.png");
                if (d.blinkSprite == null) d.blinkSprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{DishDir}/dishblink_{i:00}.png");
                if (d.scaredSprite == null) d.scaredSprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{DishDir}/dishscared_{i:00}.png");
                if (d.squintSprite == null) d.squintSprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{DishDir}/dishsquint_{i:00}.png");
                if (d.happySprite == null) d.happySprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{DishDir}/dishhappy_{i:00}.png");
            }
            EditorUtility.SetDirty(cat);
            return cat;
        }

        static string Fill(string current, string value) => string.IsNullOrEmpty(current) ? value : current;

        static DishBody EnsureDishPrefab(PhysicsMaterial2D phys)
        {
            var existing = AssetDatabase.LoadAssetAtPath<DishBody>(PrefabPath);
            if (existing != null && existing.squash != null)
            {
                var poly = existing.GetComponent<PolygonCollider2D>();
                if (poly == null || poly.sharedMaterial == null || existing.GetComponent<CircleCollider2D>() != null)
                    UpgradeToPolygon(phys);
                return AssetDatabase.LoadAssetAtPath<DishBody>(PrefabPath);
            }
            if (existing != null) AssetDatabase.DeleteAsset(PrefabPath); // older layout without the squash pivot
            Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));

            var go = new GameObject("Dish");
            var rb = go.AddComponent<Rigidbody2D>();
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.angularDamping = 0.3f;
            rb.useAutoMass = true;
            var col = go.AddComponent<PolygonCollider2D>(); // path is set per dish from its sprite
            col.sharedMaterial = phys;
            var squash = new GameObject("Squash").transform;
            squash.SetParent(go.transform, false);
            var vis = new GameObject("Visual");
            vis.transform.SetParent(squash, false);
            var sr = vis.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 10;
            var body = go.AddComponent<DishBody>();
            body.squash = squash;
            body.visual = sr;

            var prefab = PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
            Object.DestroyImmediate(go);
            return prefab.GetComponent<DishBody>();
        }

        /// <summary>Older prefab with a circle collider: swap it for a polygon in place (keeps the GUID).</summary>
        static void UpgradeToPolygon(PhysicsMaterial2D phys)
        {
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                foreach (var c in root.GetComponents<CircleCollider2D>()) Object.DestroyImmediate(c);
                var col = root.GetComponent<PolygonCollider2D>();
                if (col == null) col = root.AddComponent<PolygonCollider2D>();
                col.sharedMaterial = phys;
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        static void ConfigureProject()
        {
            Time.fixedDeltaTime = 1f / 120f;
            Physics2D.gravity = new Vector2(0f, -GameController.GravityPx / World.PPU);
            Physics2D.velocityIterations = 10;
            Physics2D.positionIterations = 4;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 540;
            PlayerSettings.defaultScreenHeight = 960;
            PlayerSettings.resizableWindow = true;
        }

        // ================================================================== scene

        static void BuildScene(DishCatalog catalog, DishBody prefab, PhysicsMaterial2D phys,
            TMP_FontAsset black, TMP_FontAsset bold, Material particleMat, Material lineMat)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Camera
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            camGo.transform.position = new Vector3(0f, 0f, -10f);
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 4.85f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Hex.C("#075a75");
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 50f;
            camGo.AddComponent<AudioListener>();
            var camData = cam.GetUniversalAdditionalCameraData();
            camData.renderPostProcessing = false;
            camData.antialiasing = AntialiasingMode.None;
            var shake = camGo.AddComponent<CameraShake>();

            // Background and the field (kazan, panels, title are baked into "frame")
            var pageGrad = Sr("PageGradient", null, Spr("page_grad"), -100, Vector3.zero);
            var pageTile = Tiled("PageOrnament", null, Spr("page_tile"), -99, Vector3.zero, new Vector2(10f, 10f));
            Sr("Field", null, Spr("frame"), -50, Vector3.zero);

            // Walls of the kazan: tall, so dishes can never leave sideways
            var walls = new GameObject("Walls").transform;
            float floorY = World.UY(World.BoxFloor);
            Box("Left", walls, new Vector2(World.UX(World.BoxL) - 0.5f, floorY + 9.5f), new Vector2(1f, 21f), phys);
            Box("Right", walls, new Vector2(World.UX(World.BoxR) + 0.5f, floorY + 9.5f), new Vector2(1f, 21f), phys);
            Bowl(walls, phys);

            // Dynamic field visuals
            var danger = Tiled("DangerLine", null, Spr("dash_h"), 5, World.U(260f, World.BoxTop), new Vector2((World.BoxR - World.BoxL) / World.PPU, 0.02f));
            var dangerGlow = Sr("DangerGlow", null, Spr("glow_v"), 4, World.U(260f, World.BoxTop + 22f), new Color(1f, 0.25f, 0.25f, 0f));
            dangerGlow.transform.localScale = new Vector3((World.BoxR - World.BoxL) / World.PPU / 0.02f, 0.44f / 0.16f, 1f);
            var aim = Tiled("AimLine", null, Spr("dash_v"), 6, World.U(260f, 500f), new Vector2(0.02f, 4f));
            aim.color = new Color(1f, 1f, 1f, 0.28f);
            var str = Sr("String", null, Spr("white"), 7, World.U(260f, 138f), Hex.Rgba(255, 214, 90, 0.8f));
            var hand = Sr("Hand", null, Spr("hand"), 8, World.U(260f, World.RailY));
            var held = Sr("HeldDish", null, catalog[0].sprite, 9, World.U(260f, World.DropY));
            var dishes = new GameObject("Dishes").transform;

            // Colour of the kazan's inside (album skins), over the baked frame and under the dishes
            var skinGo = new GameObject("KazanSkin", typeof(MeshFilter), typeof(MeshRenderer));
            var skinMr = skinGo.GetComponent<MeshRenderer>();
            skinMr.sharedMaterial = lineMat;
            skinMr.sortingOrder = -49;
            skinMr.enabled = false;
            var kazanSkin = skinGo.AddComponent<KazanSkin>();

            // Systems
            var fx = new GameObject("Fx").AddComponent<Fx>();
            fx.particleMaterial = particleMat;
            fx.lineMaterial = lineMat;
            var audioGo = new GameObject("Audio");
            var sfx = audioGo.AddComponent<Sfx>();
            audioGo.AddComponent<Music>();
            var gameGo = new GameObject("Game");
            var game = gameGo.AddComponent<GameController>();

            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();

            // Canvas
            var canvasGo = new GameObject("Canvas", typeof(RectTransform));
            canvasGo.layer = LayerMask.NameToLayer("UI");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            scaler.referenceResolution = new Vector2(World.W / 0.97f, World.H / 0.97f);
            canvasGo.AddComponent<GraphicRaycaster>();
            var modals = canvasGo.AddComponent<Modals>();

            var fit = gameGo.AddComponent<ScreenFit>();
            fit.cam = cam;
            fit.scaler = scaler;
            fit.canvasRect = (RectTransform)canvasGo.transform;
            fit.pageGradient = pageGrad;
            fit.pageTile = pageTile;

            var hud = BuildHud(canvasGo.transform, catalog, black, bold);
            BuildModals(canvasGo.transform, modals, game, catalog, black, bold);
            shake.uiFrame = (RectTransform)hud.transform;

            hud.game = game;
            modals.game = game;
            game.catalog = catalog;
            game.dishPrefab = prefab;
            game.bodiesRoot = dishes;
            game.cam = cam;
            game.shake = shake;
            game.fx = fx;
            game.sfx = sfx;
            game.hud = hud;
            game.modals = modals;
            game.dangerLine = danger;
            game.dangerGlow = dangerGlow;
            game.aimLine = aim;
            game.stringLine = str;
            game.hand = hand;
            game.held = held;
            game.kazanSkin = kazanSkin;

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            // Reload from disk so references to freshly created assets resolve to the imported objects.
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        static Hud BuildHud(Transform canvas, DishCatalog catalog, TMP_FontAsset black, TMP_FontAsset bold)
        {
            var frame = Rt("Frame", canvas);
            frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(0.5f, 0.5f);
            frame.sizeDelta = new Vector2(World.W, World.H);
            var hud = frame.gameObject.AddComponent<Hud>();

            hud.scoreLabel = At(Txt(frame, "ScoreLabel", black, 13, Cream, Loc.T("score")), 86, 32, 140, 20);
            hud.scoreValue = At(Txt(frame, "ScoreValue", black, 32, Color.white, "0"), 86, 66, 140, 40);
            hud.bestText = At(Txt(frame, "Best", bold, 12, Hex.Rgba(255, 236, 180, 0.85f), "Рекорд: 0"), 86, 93, 140, 18);
            // The whole "next" panel is a button: tap to swap the dish in hand with the next one
            var nextButton = At(Img(frame, "NextButton", null, Color.clear, raycast: true), 434, 64, 136, 84);
            var nextFx = MakeButton(nextButton.gameObject, hud.OnNextClick);
            nextFx.hoverScale = 1f;
            nextFx.pressScale = 1f;
            At(Txt(frame, "NextLabel", black, 13, Cream, key: "next"), 434, 32, 140, 20);
            hud.nextGlow = At(Img(frame, "NextGlow", Spr("circle")), 434, 66, 64, 64);
            hud.nextGlow.enabled = false;
            hud.nextIcon = At(Img(frame, "NextIcon", catalog[0].sprite), 434, 66, 24, 24);
            hud.swapHint = At(Txt(frame, "SwapHint", bold, 10, Cream, key: "swapHint"), 434, 98, 140, 14);

            // Dish chain along the bottom (silhouettes until discovered), helpers on both ends
            var chain = Stretch(Rt("Chain", frame));
            hud.chainGroup = chain.gameObject.AddComponent<CanvasGroup>();
            hud.chainGroup.blocksRaycasts = false;
            hud.chainGlow = At(Img(chain, "Glow", Spr("circle")), 0, 887, 30, 30);
            int n = catalog.Count;
            var ds = new float[n];
            float total = 5f * (n - 1);
            for (int i = 0; i < n; i++) total += ds[i] = 18f + i * 2f;
            float x = (World.W - total) / 2f;
            hud.chainIcons = new Image[n];
            for (int i = 0; i < n; i++)
            {
                hud.chainIcons[i] = At(Img(chain, $"Dish{i:00}", catalog[i].sprite), x + ds[i] / 2f, 887, ds[i], ds[i]);
                x += ds[i] + 5f;
            }

            BuildGuestCard(frame, hud, catalog, black);

            hud.spoonActive = At(Img(frame, "SpoonActive", Spr("circle")), 47, 887, 60, 60);
            (hud.spoonButton, hud.spoonCount, hud.spoonBadge) = HelperButton(frame, "SpoonButton", 47, Spr("icon_spoon"), black, hud.OnSpoonClick);
            (hud.shakeButton, hud.shakeCount, hud.shakeBadge) = HelperButton(frame, "ShakeButton", 473, Spr("icon_shake"), black, hud.OnShakeClick);

            hud.hint = At(Txt(frame, "Hint", black, 21, Color.white, key: "hint"), 260, 500, 440, 30);
            hud.spoonHint = At(Txt(frame, "SpoonHint", black, 19, BtnInk, key: "spoonHint"), 260, 252, 440, 30);
            hud.popupRoot = Stretch(Rt("Popups", frame));
            hud.popupFont = black;

            // Toast ("New dish!", "TOY!", achievements)
            var toast = At(Rt("Toast", frame), 260, 300, 344, 84);
            hud.toastRoot = toast;
            hud.toastGroup = toast.gameObject.AddComponent<CanvasGroup>();
            hud.toastGroup.blocksRaycasts = false;
            hud.toastGroup.interactable = false;
            Stretch(Img(toast, "Background", Spr("toast")).rectTransform);
            hud.toastIcon = Centered(Img(toast, "Icon", catalog[5].sprite), new Vector2(-128f, 0f), new Vector2(64f, 64f), 0.5f);
            hud.toastTitle = Centered(Txt(toast, "Title", black, 16, TitleCol, "", align: TextAlignmentOptions.Left), new Vector2(-84f, 13f), new Vector2(246f, 32f), 0f);
            hud.toastName = Centered(Txt(toast, "Name", black, 24, Ink, "", align: TextAlignmentOptions.Left), new Vector2(-84f, -14f), new Vector2(246f, 32f), 0f);
            hud.toastName.enableAutoSizing = true;
            hud.toastName.fontSizeMin = 11;
            hud.toastName.fontSizeMax = 24;
            hud.starSprite = Spr("star_on");

            // Tutorial tip: a gold bubble and a bobbing arrow, shown once per mechanic
            var tips = Stretch(Rt("Tips", frame));
            hud.tipGroup = tips.gameObject.AddComponent<CanvasGroup>();
            hud.tipGroup.blocksRaycasts = false;
            hud.tipGroup.interactable = false;
            var bubble = Img(tips, "Bubble", Spr("badge"), sliced: true);
            var brt = bubble.rectTransform;
            brt.anchorMin = brt.anchorMax = new Vector2(0f, 1f);
            brt.pivot = new Vector2(0.5f, 0.5f);
            var bl = bubble.gameObject.AddComponent<HorizontalLayoutGroup>();
            bl.padding = new RectOffset(20, 20, 8, 10);
            bl.childAlignment = TextAnchor.MiddleCenter;
            bl.childControlWidth = bl.childControlHeight = true;
            bl.childForceExpandWidth = bl.childForceExpandHeight = false;
            var bf = bubble.gameObject.AddComponent<ContentSizeFitter>();
            bf.horizontalFit = bf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            hud.tipText = Txt(bubble.transform, "Text", black, 17, Color.white, "");
            Le(hud.tipText);
            hud.tipRoot = brt;
            hud.tipArrow = At(Img(tips, "Arrow", Spr("arrow")), 260, 836, 26, 32).rectTransform;
            tips.gameObject.SetActive(false);

            // Round buttons under the title
            hud.soundIcon = IconButton(frame, "SoundButton", 178f, Spr("icon_sound_on"), hud.OnSoundClick);
            hud.soundOnSprite = Spr("icon_sound_on");
            hud.soundOffSprite = Spr("icon_sound_off");
            TextButton(frame, "HelpButton", 219f, "?", 15, black, hud.OnHelpClick);
            IconButton(frame, "AlbumButton", 260f, Spr("icon_album"), hud.OnAlbumClick);
            hud.langLabel = TextButton(frame, "LangButton", 301f, Loc.T("langBtn"), 11, black, hud.OnLangClick);
            IconButton(frame, "RestartButton", 342f, Spr("icon_restart"), hud.OnRestartClick);
            return hud;
        }

        /// <summary>Guest asking for a dish: shown over the dish chain in the bottom panel; tap to serve.</summary>
        static void BuildGuestCard(RectTransform frame, Hud hud, DishCatalog catalog, TMP_FontAsset black)
        {
            var button = At(Img(frame, "Guest", null, Color.clear, raycast: true), 260, 887, 356, 64);
            hud.guestGroup = button.gameObject.AddComponent<CanvasGroup>();
            hud.guestGroup.alpha = 0f;
            hud.guestGroup.blocksRaycasts = false;
            var fx = MakeButton(button.gameObject, hud.OnGuestClick);
            fx.hoverScale = 1.02f;
            fx.pressScale = 0.97f;

            var card = Centered(Img(button.transform, "Card", Spr("card"), sliced: true), Vector2.zero, new Vector2(356f, 62f), 0.5f);
            card.pixelsPerUnitMultiplier = 2f; // thinner gold border than on the big dialogs
            hud.guestCard = card;
            hud.guestRoot = card.rectTransform;
            hud.guestFace = Centered(Img(card.transform, "Apa", Spr("guest_wait")), new Vector2(-143f, 2f), new Vector2(66f, 66f), 0.5f);
            hud.guestWaitSprite = Spr("guest_wait");
            hud.guestHappySprite = Spr("guest_happy");
            hud.guestSadSprite = Spr("guest_sad");
            hud.guestTitle = Centered(Txt(card.transform, "Title", black, 15, Ink, Loc.T("guest"), align: TextAlignmentOptions.Left),
                new Vector2(-104f, 10f), new Vector2(180f, 24f), 0f);
            var timerBg = Centered(Img(card.transform, "Timer", Spr("slider_bg"), sliced: true), new Vector2(-104f, -13f), new Vector2(170f, 10f), 0f);
            var fill = Img(timerBg.transform, "Fill", Spr("slider_fill"), sliced: true);
            Stretch(fill.rectTransform);
            hud.guestTimer = fill.rectTransform;
            hud.guestIcon = Centered(Img(card.transform, "Dish", catalog[3].sprite), new Vector2(96f, 0f), new Vector2(52f, 52f), 0.5f);
            hud.guestCount = Centered(Txt(card.transform, "Count", black, 22, Ink, "×1"), new Vector2(146f, 0f), new Vector2(50f, 30f), 0.5f);
            card.gameObject.SetActive(false);
        }

        static (CanvasGroup, TMP_Text, RectTransform) HelperButton(RectTransform frame, string name, float x, Sprite icon, TMP_FontAsset font, UnityAction onClick)
        {
            var bg = At(Img(frame, name, Spr("ui_btn"), raycast: true), x, 887, 46, 46);
            var group = bg.gameObject.AddComponent<CanvasGroup>();
            MakeButton(bg.gameObject, onClick);
            Centered(Img(bg.transform, "Icon", icon, BtnInk), Vector2.zero, new Vector2(26f, 26f), 0.5f);
            var badge = Centered(Img(bg.transform, "Badge", Spr("knob")), new Vector2(16f, 16f), new Vector2(20f, 20f), 0.5f);
            var count = Txt(badge.transform, "Count", font, 12, Ink, "1");
            Stretch(count.rectTransform);
            return (group, count, badge.rectTransform);
        }

        static void BuildModals(Transform canvas, Modals modals, GameController game, DishCatalog catalog, TMP_FontAsset black, TMP_FontAsset bold)
        {
            // Game over
            var (over, oc) = ModalShell(canvas, "GameOverModal", 400, modals, false);
            CardText(oc, "Title", black, 28, TitleCol, key: "over");
            CardText(oc, "BiggestLabel", bold, 14, Ink.A(0.7f), key: "biggest");
            modals.overIcon = Img(oc, "Icon", catalog[catalog.MaxLevel].sprite);
            Le(modals.overIcon, minW: 90, minH: 90, prefW: 90, prefH: 90);
            modals.overDish = CardText(oc, "Dish", black, 20, Ink, "Бешбармақ");
            modals.overDishSub = CardText(oc, "DishTranslation", bold, 13, Ink.A(0.65f), "Бешбармак");
            modals.overFact = CardText(oc, "Fact", bold, 12, Ink.A(0.8f), "");
            modals.overFact.fontStyle = FontStyles.Italic;
            CardText(oc, "ScoreLabel", bold, 14, Ink.A(0.7f), key: "yourScore");
            modals.overScore = CardText(oc, "Score", black, 52, Ink, "0");
            var badge = Img(oc, "Record", Spr("badge"), sliced: true);
            var bl = badge.gameObject.AddComponent<HorizontalLayoutGroup>();
            bl.padding = new RectOffset(14, 14, 4, 4);
            bl.childControlWidth = bl.childControlHeight = true;
            bl.childForceExpandWidth = bl.childForceExpandHeight = false;
            Txt(badge.transform, "Label", black, 15, Color.white, key: "record");
            modals.overRecord = badge.gameObject;
            modals.overBest = CardText(oc, "Best", bold, 14, Ink.A(0.7f), "Рекорд: 0");
            modals.overToRecord = CardText(oc, "ToRecord", black, 14, TitleCol, "");
            modals.overStats = CardText(oc, "Stats", bold, 13, Ink.A(0.75f), "");
            modals.overDaily = CardText(oc, "Daily", bold, 13, Ink.A(0.85f), "");
            modals.overDaily.alignment = TextAlignmentOptions.Left;

            // Closest locked achievement with a progress bar
            var near = Rt("Nearest", oc);
            var nv = near.gameObject.AddComponent<VerticalLayoutGroup>();
            nv.spacing = 3;
            nv.childControlWidth = nv.childControlHeight = true;
            nv.childForceExpandWidth = true;
            nv.childForceExpandHeight = false;
            Le(near, flexW: 1);
            modals.overNearestText = Txt(near, "Text", bold, 13, Ink, "", align: TextAlignmentOptions.Left, wrap: true);
            var bar = Img(near, "Bar", Spr("slider_bg"), sliced: true);
            Le(bar, minH: 10, prefH: 10, flexW: 1);
            var barFill = Img(bar.transform, "Fill", Spr("slider_fill"), sliced: true);
            Stretch(barFill.rectTransform);
            modals.overNearestFill = barFill.rectTransform;
            modals.overNearest = near.gameObject;
            Spacer(oc, 6);
            Cta(oc, "AgainButton", "cta_teal", "again", black, modals.OnAgain);
            modals.over = over;

            // Help: rules and the list of all dishes
            var (help, hc) = ModalShell(canvas, "HelpModal", 470, modals, true);
            CardText(hc, "Title", black, 26, TitleCol, key: "helpTitle");
            CardText(hc, "Text", bold, 14, Ink, key: "helpText");
            var list = Rt("List", hc);
            var lv = list.gameObject.AddComponent<VerticalLayoutGroup>();
            lv.spacing = 3;
            lv.childControlWidth = lv.childControlHeight = true;
            lv.childForceExpandWidth = true;
            lv.childForceExpandHeight = false;
            Le(list, flexW: 1);
            modals.helpIcons = new Image[catalog.Count];
            modals.helpTexts = new TMP_Text[catalog.Count];
            for (int i = 0; i < catalog.Count; i++)
            {
                var row = Img(list, $"Dish{i:00}", Spr("item"), sliced: true);
                var hl = row.gameObject.AddComponent<HorizontalLayoutGroup>();
                hl.padding = new RectOffset(8, 8, 2, 2);
                hl.spacing = 10;
                hl.childAlignment = TextAnchor.MiddleLeft;
                hl.childControlWidth = hl.childControlHeight = true;
                hl.childForceExpandWidth = hl.childForceExpandHeight = false;
                Le(Txt(row.transform, "Num", black, 13, TitleCol, (i + 1).ToString()), minW: 16, prefW: 16);
                var icon = Img(row.transform, "Icon", catalog[i].sprite);
                Le(icon, minW: 38, minH: 38, prefW: 38, prefH: 38);
                var text = Txt(row.transform, "Text", bold, 15, Ink, catalog[i].kz, align: TextAlignmentOptions.Left, wrap: true);
                Le(text, flexW: 1);
                modals.helpIcons[i] = icon;
                modals.helpTexts[i] = text;
            }
            CardText(hc, "Helpers", bold, 13, Ink.A(0.8f), key: "helpers");
            CardText(hc, "Controls", bold, 13, Ink.A(0.75f), key: "controls");
            Spacer(hc, 4);
            Cta(hc, "CloseButton", "cta_teal", "close", black, modals.OnHelpClose);
            modals.help = help;

            // Restart confirmation
            var (confirm, cc) = ModalShell(canvas, "ConfirmModal", 400, modals, true);
            CardText(cc, "Title", black, 28, TitleCol, key: "confirm");
            Spacer(cc, 8);
            var buttons = Rt("Buttons", cc);
            var bh = buttons.gameObject.AddComponent<HorizontalLayoutGroup>();
            bh.spacing = 14;
            bh.childAlignment = TextAnchor.MiddleCenter;
            bh.childControlWidth = bh.childControlHeight = true;
            bh.childForceExpandWidth = bh.childForceExpandHeight = false;
            Cta(buttons, "YesButton", "cta_teal", "yes", black, modals.OnConfirmYes);
            Cta(buttons, "NoButton", "cta_gold", "no", black, modals.OnConfirmNo);
            modals.confirm = confirm;

            // Sound: music and effects volume
            var (sound, sc) = ModalShell(canvas, "SoundModal", 400, modals, true);
            CardText(sc, "Title", black, 28, TitleCol, key: "sound");
            CardText(sc, "MusicLabel", bold, 15, Ink, key: "music");
            modals.musicSlider = MakeSlider(sc, "MusicSlider", modals.OnMusicVolume);
            Spacer(sc, 4);
            CardText(sc, "EffectsLabel", bold, 15, Ink, key: "effects");
            modals.effectsSlider = MakeSlider(sc, "EffectsSlider", modals.OnEffectsVolume);
            Spacer(sc, 8);
            Cta(sc, "DoneButton", "cta_teal", "done", black, modals.OnSoundClose);
            modals.sound = sound;

            // Rescue: offered once per game when the kazan overflows
            var (rescue, rc) = ModalShell(canvas, "RescueModal", 400, modals, false);
            CardText(rc, "Title", black, 26, TitleCol, key: "rescueTitle");
            var rescueIcon = Img(rc, "Apa", Spr("guest_happy"));
            Le(rescueIcon, minW: 104, minH: 104, prefW: 104, prefH: 104);
            CardText(rc, "Text", bold, 15, Ink, key: "rescueText");
            Spacer(rc, 8);
            var rb = Rt("Buttons", rc);
            var rh = rb.gameObject.AddComponent<HorizontalLayoutGroup>();
            rh.spacing = 14;
            rh.childAlignment = TextAnchor.MiddleCenter;
            rh.childControlWidth = rh.childControlHeight = true;
            rh.childForceExpandWidth = rh.childForceExpandHeight = false;
            Cta(rb, "YesButton", "cta_teal", "rescueYes", black, modals.OnRescueYes);
            Cta(rb, "NoButton", "cta_gold", "rescueNo", black, modals.OnRescueNo);
            modals.rescue = rescue;

            modals.album = BuildAlbum(canvas, modals, game, catalog, black, bold);

            foreach (var m in new[] { over, help, confirm, sound, rescue, modals.album }) m.gameObject.SetActive(false);
        }

        static Modal BuildAlbum(Transform canvas, Modals modals, GameController game, DishCatalog catalog, TMP_FontAsset black, TMP_FontAsset bold)
        {
            var (album, ac) = ModalShell(canvas, "AlbumModal", 470, modals, true, 860f);
            var view = album.gameObject.AddComponent<AlbumView>();
            view.game = game;
            modals.albumView = view;
            view.title = CardText(ac, "Title", black, 26, TitleCol, "Альбом");
            view.starsText = CardText(ac, "Stars", bold, 14, Ink.A(0.75f), "");

            // Scrollable content
            var scrollRt = Rt("Scroll", ac);
            Le(scrollRt, minH: 200, flexW: 1, flexH: 1);
            var catcher = scrollRt.gameObject.AddComponent<Image>();
            catcher.color = Color.clear;
            var scroll = scrollRt.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.scrollSensitivity = 30f;
            var viewport = Stretch(Rt("Viewport", scrollRt));
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = Rt("Content", viewport);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = Vector2.zero;
            var cv = content.gameObject.AddComponent<VerticalLayoutGroup>();
            cv.spacing = 8;
            cv.padding = new RectOffset(0, 0, 2, 8);
            cv.childControlWidth = cv.childControlHeight = true;
            cv.childForceExpandWidth = true;
            cv.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport;
            scroll.content = content;
            view.scroll = scroll;

            // Daily challenge
            var daily = Panel(content, "Daily", new RectOffset(12, 12, 8, 10), 2);
            view.dailyText = Txt(daily, "Text", bold, 14, Ink, "", align: TextAlignmentOptions.Left, wrap: true);
            view.dailyStatus = Txt(daily, "Status", bold, 12, Ink.A(0.75f), "", align: TextAlignmentOptions.Left, wrap: true);

            // Grid of dishes
            var grid = Rt("Dishes", content);
            var gl = grid.gameObject.AddComponent<GridLayoutGroup>();
            gl.cellSize = new Vector2(96f, 92f);
            gl.spacing = new Vector2(6f, 6f);
            gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            gl.constraintCount = 4;
            gl.childAlignment = TextAnchor.UpperCenter;
            view.cells = new Image[catalog.Count];
            view.cellIcons = new Image[catalog.Count];
            view.cellNames = new TMP_Text[catalog.Count];
            view.cellStars = new Image[catalog.Count * 3];
            for (int i = 0; i < catalog.Count; i++)
            {
                var cell = Img(grid, $"Dish{i:00}", Spr("item"), raycast: true, sliced: true);
                var b = cell.gameObject.AddComponent<Button>();
                b.transition = Selectable.Transition.None;
                b.navigation = new Navigation { mode = Navigation.Mode.None };
                UnityEventTools.AddIntPersistentListener(b.onClick, view.Select, i);
                var fx = cell.gameObject.AddComponent<UIButtonFx>();
                fx.hoverScale = 1.04f;
                fx.pressScale = 0.96f;

                var icon = Img(cell.transform, "Icon", catalog[i].sprite);
                var irt = icon.rectTransform;
                irt.anchorMin = irt.anchorMax = irt.pivot = new Vector2(0.5f, 1f);
                irt.anchoredPosition = new Vector2(0f, -4f);
                irt.sizeDelta = new Vector2(50f, 50f);
                for (int k = 0; k < 3; k++)
                {
                    var star = Img(cell.transform, $"Star{k}", Spr("star_off"));
                    var srt = star.rectTransform;
                    srt.anchorMin = srt.anchorMax = srt.pivot = new Vector2(0.5f, 0f);
                    srt.anchoredPosition = new Vector2((k - 1) * 15f, 24f);
                    srt.sizeDelta = new Vector2(13f, 13f);
                    view.cellStars[i * 3 + k] = star;
                }
                var label = Txt(cell.transform, "Name", black, 12, Ink, catalog[i].kz);
                var lrt = label.rectTransform;
                lrt.anchorMin = new Vector2(0f, 0f);
                lrt.anchorMax = new Vector2(1f, 0f);
                lrt.pivot = new Vector2(0.5f, 0f);
                lrt.anchoredPosition = new Vector2(0f, 4f);
                lrt.sizeDelta = new Vector2(-6f, 18f);
                label.enableAutoSizing = true;
                label.fontSizeMin = 9;
                label.fontSizeMax = 12;
                view.cells[i] = cell;
                view.cellIcons[i] = icon;
                view.cellNames[i] = label;
            }

            // Selected dish: picture, name, description and a fact
            var detail = Img(content, "Selected", Spr("item"), sliced: true);
            var dh = detail.gameObject.AddComponent<HorizontalLayoutGroup>();
            dh.padding = new RectOffset(10, 10, 10, 10);
            dh.spacing = 12;
            dh.childAlignment = TextAnchor.UpperLeft;
            dh.childControlWidth = dh.childControlHeight = true;
            dh.childForceExpandWidth = dh.childForceExpandHeight = false;
            view.detailIcon = Img(detail.transform, "Icon", catalog[0].sprite);
            Le(view.detailIcon, minW: 76, minH: 76, prefW: 76, prefH: 76);
            var col = Rt("Text", detail.transform);
            var dv = col.gameObject.AddComponent<VerticalLayoutGroup>();
            dv.spacing = 3;
            dv.childControlWidth = dv.childControlHeight = true;
            dv.childForceExpandWidth = true;
            dv.childForceExpandHeight = false;
            Le(col, flexW: 1);
            view.detailName = Txt(col, "Name", black, 17, Ink, "", align: TextAlignmentOptions.Left, wrap: true);
            view.detailDesc = Txt(col, "Description", bold, 13, Ink.A(0.75f), "", align: TextAlignmentOptions.Left, wrap: true);
            view.detailCooked = Txt(col, "Cooked", black, 12, TitleCol, "", align: TextAlignmentOptions.Left, wrap: true);
            view.detailFact = Txt(col, "Fact", bold, 14, Ink, "", align: TextAlignmentOptions.Left, wrap: true);
            view.detailFact.fontStyle = FontStyles.Italic;

            // Kazans unlocked by album stars
            view.skinsTitle = Txt(content, "KazansTitle", black, 18, TitleCol, "");
            var skins = Rt("Kazans", content);
            var sg = skins.gameObject.AddComponent<GridLayoutGroup>();
            sg.cellSize = new Vector2(96f, 84f);
            sg.spacing = new Vector2(6f, 6f);
            sg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            sg.constraintCount = 4;
            sg.childAlignment = TextAnchor.UpperCenter;
            int sn = Skins.All.Length;
            view.skinCells = new Image[sn];
            view.skinSwatches = new Image[sn];
            view.skinNames = new TMP_Text[sn];
            view.skinStatus = new TMP_Text[sn];
            for (int i = 0; i < sn; i++)
            {
                var cell = Img(skins, "Kazan_" + Skins.All[i].id, Spr("item"), raycast: true, sliced: true);
                var b = cell.gameObject.AddComponent<Button>();
                b.transition = Selectable.Transition.None;
                b.navigation = new Navigation { mode = Navigation.Mode.None };
                UnityEventTools.AddIntPersistentListener(b.onClick, view.SelectSkin, i);
                var cfx = cell.gameObject.AddComponent<UIButtonFx>();
                cfx.hoverScale = 1.04f;
                cfx.pressScale = 0.96f;

                var sw = Img(cell.transform, "Swatch", Spr("circle"));
                var swr = sw.rectTransform;
                swr.anchorMin = swr.anchorMax = swr.pivot = new Vector2(0.5f, 1f);
                swr.anchoredPosition = new Vector2(0f, -6f);
                swr.sizeDelta = new Vector2(38f, 38f);
                view.skinSwatches[i] = sw;
                view.skinNames[i] = BottomLabel(Txt(cell.transform, "Name", black, 12, Ink, ""), 20f, 16f);
                view.skinStatus[i] = BottomLabel(Txt(cell.transform, "Status", bold, 10, Ink.A(0.7f), ""), 5f, 14f);
                view.skinCells[i] = cell;
            }

            // Achievements
            view.achievementsTitle = Txt(content, "AchievementsTitle", black, 18, TitleCol, "");
            int count = Achievements.All.Length;
            view.achStars = new Image[count];
            view.achTitles = new TMP_Text[count];
            view.achDescs = new TMP_Text[count];
            view.starOn = Spr("star_on");
            view.starOff = Spr("star_off");
            for (int i = 0; i < count; i++)
            {
                var row = Img(content, "Ach_" + Achievements.All[i].id, Spr("item"), sliced: true);
                var rh = row.gameObject.AddComponent<HorizontalLayoutGroup>();
                rh.padding = new RectOffset(8, 8, 5, 5);
                rh.spacing = 10;
                rh.childAlignment = TextAnchor.MiddleLeft;
                rh.childControlWidth = rh.childControlHeight = true;
                rh.childForceExpandWidth = rh.childForceExpandHeight = false;
                view.achStars[i] = Img(row.transform, "Star", Spr("star_off"));
                Le(view.achStars[i], minW: 28, minH: 28, prefW: 28, prefH: 28);
                var tc = Rt("Text", row.transform);
                var tv = tc.gameObject.AddComponent<VerticalLayoutGroup>();
                tv.childControlWidth = tv.childControlHeight = true;
                tv.childForceExpandWidth = true;
                tv.childForceExpandHeight = false;
                Le(tc, flexW: 1);
                view.achTitles[i] = Txt(tc, "Title", black, 15, Ink, "", align: TextAlignmentOptions.Left, wrap: true);
                view.achDescs[i] = Txt(tc, "Description", bold, 12, Ink.A(0.7f), "", align: TextAlignmentOptions.Left, wrap: true);
            }

            Spacer(ac, 4);
            Cta(ac, "DoneButton", "cta_teal", "done", black, modals.OnAlbumClose);
            return album;
        }

        static TMP_Text BottomLabel(TMP_Text t, float y, float h)
        {
            var rt = t.rectTransform;
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, y);
            rt.sizeDelta = new Vector2(-6f, h);
            t.enableAutoSizing = true;
            t.fontSizeMin = 8;
            t.fontSizeMax = t.fontSize;
            return t;
        }

        // ================================================================== helpers: world

        static Sprite Spr(string name) => AssetDatabase.LoadAssetAtPath<Sprite>($"{SprDir}/{name}.png");

        static SpriteRenderer Sr(string name, Transform parent, Sprite sprite, int order, Vector3 pos, Color? color = null)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            if (color.HasValue) sr.color = color.Value;
            return sr;
        }

        static SpriteRenderer Tiled(string name, Transform parent, Sprite sprite, int order, Vector3 pos, Vector2 size)
        {
            var sr = Sr(name, parent, sprite, order, pos);
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.tileMode = SpriteTileMode.Continuous;
            sr.size = size;
            return sr;
        }

        /// <summary>Solid oval bottom of the kazan: the half-ellipse from World, filled down to below the floor.</summary>
        static void Bowl(Transform parent, PhysicsMaterial2D mat)
        {
            var go = new GameObject("Bowl");
            go.transform.SetParent(parent, false);
            const int segments = 48;
            var pts = new List<Vector2>();
            for (int i = 0; i <= segments; i++)
            {
                float t = Mathf.PI * (1f - (float)i / segments);
                pts.Add(World.U(World.BowlCX + World.BowlA * Mathf.Cos(t), World.BowlCY + World.BowlDepth * Mathf.Sin(t)));
            }
            pts.Add(World.U(World.BoxR, World.BoxFloor + 100f));
            pts.Add(World.U(World.BoxL, World.BoxFloor + 100f));
            var poly = go.AddComponent<PolygonCollider2D>();
            poly.SetPath(0, pts);
            poly.sharedMaterial = mat;
        }

        static void Box(string name, Transform parent, Vector2 center, Vector2 size, PhysicsMaterial2D mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            var box = go.AddComponent<BoxCollider2D>();
            box.size = size;
            box.sharedMaterial = mat;
        }

        // ================================================================== helpers: UI

        static RectTransform Rt(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform)) { layer = LayerMask.NameToLayer("UI") };
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        /// <summary>Centre an element at world-pixel (x, y) of the 520x940 frame.</summary>
        static T At<T>(T c, float x, float y, float w, float h) where T : Component
        {
            var rt = (RectTransform)c.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = World.UI(x, y);
            rt.sizeDelta = new Vector2(w, h);
            return c;
        }

        static T Centered<T>(T c, Vector2 pos, Vector2 size, float pivotX) where T : Component
        {
            var rt = (RectTransform)c.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(pivotX, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return c;
        }

        static RectTransform Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        static Image Img(Transform parent, string name, Sprite sprite, Color? color = null, bool raycast = false, bool sliced = false)
        {
            var img = Rt(name, parent).gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color ?? Color.white;
            img.raycastTarget = raycast;
            if (sliced) img.type = Image.Type.Sliced;
            else img.preserveAspect = sprite != null;
            return img;
        }

        static TextMeshProUGUI Txt(Transform parent, string name, TMP_FontAsset font, float size, Color color, string text = "",
            string key = null, TextAlignmentOptions align = TextAlignmentOptions.Center, bool wrap = false)
        {
            var t = Rt(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
            t.font = font;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            t.raycastTarget = false;
            t.richText = true;
            t.text = key != null ? Loc.T(key) : text;
            if (key != null) t.gameObject.AddComponent<LocText>().key = key;
            return t;
        }

        static TextMeshProUGUI CardText(RectTransform card, string name, TMP_FontAsset font, float size, Color color, string text = "", string key = null)
        {
            var t = Txt(card, name, font, size, color, text, key, TextAlignmentOptions.Center, true);
            Le(t, flexW: 1);
            return t;
        }

        /// <summary>Light rounded panel with a vertical layout (album sections).</summary>
        static RectTransform Panel(RectTransform parent, string name, RectOffset padding, float spacing)
        {
            var img = Img(parent, name, Spr("item"), sliced: true);
            var v = img.gameObject.AddComponent<VerticalLayoutGroup>();
            v.padding = padding;
            v.spacing = spacing;
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            return img.rectTransform;
        }

        static void Spacer(RectTransform parent, float h) => Le(Rt("Spacer", parent), minH: h, prefH: h);

        static LayoutElement Le(Component c, float minW = -1, float minH = -1, float prefW = -1, float prefH = -1, float flexW = -1, float flexH = -1)
        {
            var le = c.TryGetComponent(out LayoutElement existing) ? existing : c.gameObject.AddComponent<LayoutElement>();
            le.minWidth = minW;
            le.minHeight = minH;
            le.preferredWidth = prefW;
            le.preferredHeight = prefH;
            le.flexibleWidth = flexW;
            le.flexibleHeight = flexH;
            return le;
        }

        static UIButtonFx MakeButton(GameObject go, UnityAction onClick)
        {
            var b = go.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            UnityEventTools.AddPersistentListener(b.onClick, onClick);
            return go.AddComponent<UIButtonFx>();
        }

        static Image IconButton(RectTransform frame, string name, float x, Sprite icon, UnityAction onClick)
        {
            var bg = At(Img(frame, name, Spr("ui_btn"), raycast: true), x, 79, 34, 34);
            MakeButton(bg.gameObject, onClick);
            return Centered(Img(bg.transform, "Icon", icon, BtnInk), Vector2.zero, new Vector2(20f, 20f), 0.5f);
        }

        static TextMeshProUGUI TextButton(RectTransform frame, string name, float x, string label, float size, TMP_FontAsset font, UnityAction onClick)
        {
            var bg = At(Img(frame, name, Spr("ui_btn"), raycast: true), x, 79, 34, 34);
            MakeButton(bg.gameObject, onClick);
            var t = Txt(bg.transform, "Label", font, size, BtnInk, label);
            Stretch(t.rectTransform);
            return t;
        }

        /// <summary>Big pill button that sinks when pressed, like the prototype's CSS buttons.</summary>
        static void Cta(RectTransform parent, string name, string sprite, string key, TMP_FontAsset font, UnityAction onClick)
        {
            var img = Img(parent, name, Spr(sprite), raycast: true, sliced: true);
            var hl = img.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.padding = new RectOffset(34, 34, 12, 16);
            hl.childAlignment = TextAnchor.MiddleCenter;
            hl.childControlWidth = hl.childControlHeight = true;
            hl.childForceExpandWidth = hl.childForceExpandHeight = false;
            Le(img, minH: 52, prefH: 52);
            Txt(img.transform, "Label", font, 19, Color.white, key: key);
            var fx = MakeButton(img.gameObject, onClick);
            fx.hoverScale = 1f;
            fx.pressScale = 1f;
            fx.image = img;
            fx.pressedSprite = Spr(sprite + "_down");
            fx.layout = hl;
        }

        static Slider MakeSlider(RectTransform parent, string name, UnityAction<float> onChange)
        {
            var root = Rt(name, parent);
            Le(root, minH: 30, prefH: 30, flexW: 1);
            var bg = Img(root, "Background", Spr("slider_bg"), raycast: true, sliced: true);
            var brt = bg.rectTransform;
            brt.anchorMin = new Vector2(0f, 0.5f);
            brt.anchorMax = new Vector2(1f, 0.5f);
            brt.sizeDelta = new Vector2(0f, 12f);
            var fillArea = Rt("FillArea", root);
            fillArea.anchorMin = new Vector2(0f, 0.5f);
            fillArea.anchorMax = new Vector2(1f, 0.5f);
            fillArea.sizeDelta = new Vector2(0f, 12f);
            var fill = Img(fillArea, "Fill", Spr("slider_fill"), sliced: true);
            fill.rectTransform.sizeDelta = Vector2.zero;
            var handleArea = Stretch(Rt("HandleArea", root));
            handleArea.offsetMin = new Vector2(13f, 0f);
            handleArea.offsetMax = new Vector2(-13f, 0f);
            var handle = Img(handleArea, "Handle", Spr("knob"), raycast: true);
            handle.rectTransform.sizeDelta = new Vector2(26f, 26f);

            var s = root.gameObject.AddComponent<Slider>();
            s.fillRect = fill.rectTransform;
            s.handleRect = handle.rectTransform;
            s.targetGraphic = handle;
            s.transition = Selectable.Transition.None;
            s.navigation = new Navigation { mode = Navigation.Mode.None };
            s.direction = Slider.Direction.LeftToRight;
            s.minValue = 0f;
            s.maxValue = 1f;
            s.value = 0.6f;
            UnityEventTools.AddPersistentListener(s.onValueChanged, onChange);
            return s;
        }

        static (Modal modal, RectTransform card) ModalShell(Transform canvas, string name, float width, Modals owner, bool closeOnBackdrop, float fixedHeight = 0f)
        {
            var overlay = Img(canvas, name, null, Hex.Rgba(2, 28, 40, 0.58f), raycast: true);
            Stretch(overlay.rectTransform);
            var group = overlay.gameObject.AddComponent<CanvasGroup>();

            var shadow = Img(overlay.transform, "Shadow", Spr("card_shadow"), sliced: true);
            shadow.rectTransform.anchorMin = shadow.rectTransform.anchorMax = shadow.rectTransform.pivot = new Vector2(0.5f, 0.5f);

            var card = Img(overlay.transform, "Card", Spr("card"), raycast: true, sliced: true);
            var rt = card.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(width, fixedHeight > 0f ? fixedHeight : 200f);
            var vl = card.gameObject.AddComponent<VerticalLayoutGroup>();
            vl.padding = new RectOffset(24, 24, 22, 22);
            vl.spacing = 6;
            vl.childAlignment = TextAnchor.UpperCenter;
            vl.childControlWidth = vl.childControlHeight = true;
            vl.childForceExpandWidth = vl.childForceExpandHeight = false;
            if (fixedHeight <= 0f) card.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            shadow.gameObject.AddComponent<ShadowFollower>().target = rt;

            var modal = overlay.gameObject.AddComponent<Modal>();
            modal.owner = owner;
            modal.group = group;
            modal.card = rt;
            modal.closeOnBackdrop = closeOnBackdrop;
            return (modal, rt);
        }

        static Color A(this Color c, float a) => new Color(c.r, c.g, c.b, a);
    }
}
