using System.Collections.Generic;
using System.IO;
using NexusIT.Core;
using NexusIT.Game;
using TMPro;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace NexusIT.EditorTools
{
    /// <summary>
    /// Builds the garage scene, its materials, content asset and post-processing profile from code, so the
    /// level is reproducible and reviewable in git. Menu: NEXUS IT → Garage-Szene neu bauen.
    /// Headless: unity run &lt;project&gt; -- -executeMethod NexusIT.EditorTools.NexusSceneBuilder.BuildFromCommandLine
    /// </summary>
    public static class NexusSceneBuilder
    {
        public const string Root = "Assets/NexusIT";
        public const string ScenePath = Root + "/Scenes/Garage.unity";
        const string MatDir = Root + "/Materials";
        const string DataDir = Root + "/Data";

        static readonly Dictionary<string, Material> MatCache = new Dictionary<string, Material>();
        static Material _baseLit;

        [MenuItem("NEXUS IT/Garage-Szene neu bauen")]
        public static void BuildMenu()
        {
            Build();
            EditorSceneManager.OpenScene(ScenePath);
        }

        /// <summary>Headless step 1: imports the TextMeshPro essential resources (fonts, shaders, settings).</summary>
        public static void ImportTmpEssentials()
        {
            if (AssetDatabase.IsValidFolder("Assets/TextMesh Pro")) { Debug.Log("[NEXUS IT] TMP essentials vorhanden"); return; }
            TMP_PackageResourceImporter.ImportResources(true, false, false);
            AssetDatabase.Refresh();
            Debug.Log("[NEXUS IT] TMP essentials importiert");
        }

        public static void BuildFromCommandLine()
        {
            Build();
            Debug.Log("[NEXUS IT] Szene gebaut: " + ScenePath);
        }

        public static void Build()
        {
            MatCache.Clear();
            foreach (var d in new[] { Root + "/Scenes", MatDir, DataDir }) Directory.CreateDirectory(d);

            _baseLit = BaseLit();
            var content = ContentAsset();
            var profile = VolumeProfileAsset();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Lighting();
            var garage = new GameObject("Garage").transform;
            BuildShell(garage);
            var anchors = new GameObject("Spots").transform;
            BuildWorkbench(garage, anchors, 0, new Vector3(2.45f, 0f, -1.0f), 2.0f, minLevel: 1);
            BuildWorkbench(garage, anchors, 1, new Vector3(2.45f, 0f, 1.7f), 1.6f, minLevel: 2);
            BuildDesk(garage);
            BuildIntakeShelf(garage, anchors);
            BuildPickupShelf(garage, anchors);
            BuildScrapBin(garage);
            BuildProps(garage);
            BuildLights(garage);

            var spawn = new GameObject("PlayerSpawn").transform;
            spawn.SetPositionAndRotation(new Vector3(0.2f, 0.02f, -0.6f), Quaternion.Euler(0, 105f, 0));
            var (player, head, hold, interactor) = BuildPlayer(spawn);
            BuildCameras(head);
            BuildSystems(content, player, hold, spawn, interactor);

            var volume = new GameObject("Global Volume").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;

            EditorSceneManager.SaveScene(scene, ScenePath);
            var scenes = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(ScenePath, true) };
            EditorBuildSettings.scenes = scenes.ToArray();
            PlayerSettings.companyName = "NEXUS IT";
            PlayerSettings.productName = "NEXUS IT";
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------ assets

        static Material BaseLit()
        {
            string path = MatDir + "/NX_BaseLit.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", Palette.Metal);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", Color.black);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>A persistent, palette-colored material asset (scene objects can't reference runtime materials).</summary>
        static Material M(string name, Color color, float smoothness = 0.2f, Color? emission = null)
        {
            if (MatCache.TryGetValue(name, out var cached)) return cached;
            string path = $"{MatDir}/NX_{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(_baseLit);
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            if (emission.HasValue && emission.Value.maxColorComponent > 0f)
            {
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                m.SetColor("_EmissionColor", emission.Value);
            }
            else
            {
                m.DisableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", Color.black);
            }
            EditorUtility.SetDirty(m);
            MatCache[name] = m;
            return m;
        }

        static ContentDatabaseAsset ContentAsset()
        {
            string path = DataDir + "/ContentDatabase.asset";
            var a = AssetDatabase.LoadAssetAtPath<ContentDatabaseAsset>(path);
            // DefaultContent.cs is the source of truth: the asset is regenerated so code and data never drift apart.
            if (a == null)
            {
                a = ScriptableObject.CreateInstance<ContentDatabaseAsset>();
                a.content = DefaultContent.Build();
                AssetDatabase.CreateAsset(a, path);
            }
            else
            {
                a.content = DefaultContent.Build();
                EditorUtility.SetDirty(a);
                AssetDatabase.SaveAssetIfDirty(a);
            }
            return a;
        }

        static VolumeProfile VolumeProfileAsset()
        {
            string path = DataDir + "/GaragePostFX.asset";
            AssetDatabase.DeleteAsset(path);
            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(p, path);

            var tone = p.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);
            var bloom = p.Add<Bloom>(true);
            bloom.intensity.Override(0.35f);
            bloom.threshold.Override(1.1f);
            bloom.scatter.Override(0.6f);
            var vig = p.Add<Vignette>(true);
            vig.intensity.Override(0.27f);
            vig.smoothness.Override(0.45f);
            var col = p.Add<ColorAdjustments>(true);
            col.saturation.Override(8f);
            col.contrast.Override(6f);
            col.postExposure.Override(0.15f);
            var wb = p.Add<WhiteBalance>(true);
            wb.temperature.Override(10f);
            foreach (var c in p.components) AssetDatabase.AddObjectToAsset(c, p);
            EditorUtility.SetDirty(p);
            return p;
        }

        // ------------------------------------------------------------------ lighting

        static void Lighting()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Palette.Daylight * 0.42f;
            RenderSettings.ambientEquatorColor = Palette.Wall * 0.34f;
            RenderSettings.ambientGroundColor = Palette.Shadow * 0.55f;
            RenderSettings.skybox = null;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Palette.Shadow;
            RenderSettings.fogStartDistance = 6f;
            RenderSettings.fogEndDistance = 22f;
        }

        static void BuildLights(Transform garage)
        {
            // Key light story: cool daylight through the small window (left wall)
            var sun = new GameObject("Window Daylight").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = Palette.Daylight;
            sun.intensity = 0.9f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(38f, 75f, 0f);

            // Level 1: one naked, flickering bulb
            var bulbGroup = new GameObject("Old Bulb (Level 1)");
            bulbGroup.transform.SetParent(garage, false);
            var lv1 = bulbGroup.AddComponent<GarageLevelVisual>();
            lv1.minLevel = 1; lv1.maxLevel = 1;
            Prim.Cylinder(bulbGroup.transform, "Cord", new Vector3(0.3f, 2.75f, -0.4f), new Vector3(0.012f, 0.25f, 0.012f), M("Cable", Palette.Shadow), false);
            var bulb = Prim.Sphere(bulbGroup.transform, "Bulb", new Vector3(0.3f, 2.47f, -0.4f), Vector3.one * 0.09f, M("BulbOn", Palette.Bulb, 0.5f, Palette.Bulb * 4f));
            bulb.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            var light = new GameObject("Bulb Light").AddComponent<Light>();
            light.transform.SetParent(bulbGroup.transform, false);
            light.transform.localPosition = new Vector3(0.3f, 2.4f, -0.4f);
            light.type = LightType.Point;
            light.color = Palette.Bulb;
            light.range = 9f;
            light.intensity = 2.6f;
            light.shadows = LightShadows.Soft;
            var flick = light.gameObject.AddComponent<FlickerLight>();
            flick.baseIntensity = 2.6f;
            flick.bulbRenderer = bulb.GetComponent<Renderer>();
            flick.bulbOn = M("BulbOn", Palette.Bulb, 0.5f, Palette.Bulb * 4f);
            flick.bulbOff = M("BulbOff", Palette.Beige * 0.6f, 0.5f);
            var hum = light.gameObject.AddComponent<AudioSource>();
            hum.playOnAwake = false;

            // Both levels: an old fluorescent tube over the door end, so the intake and pickup shelves stay readable
            var tube = Prim.Box(garage, "Shelf Tube", new Vector3(0f, 2.9f, 2.7f), new Vector3(1.2f, 0.05f, 0.08f), M("TubeOn", Palette.Daylight, 0.5f, Palette.Daylight * 2.2f), false);
            tube.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            var tubeLight = new GameObject("Shelf Tube Light").AddComponent<Light>();
            tubeLight.transform.SetParent(garage, false);
            tubeLight.transform.localPosition = new Vector3(0f, 2.75f, 2.7f);
            tubeLight.type = LightType.Point;
            tubeLight.color = Color.Lerp(Palette.Daylight, Palette.Bulb, 0.35f);
            tubeLight.range = 6f;
            tubeLight.intensity = 1.5f;
            tubeLight.shadows = LightShadows.None;

            // Level 2: clean LED panels
            var led = new GameObject("LED Panels (Level 2)");
            led.transform.SetParent(garage, false);
            var lv2 = led.AddComponent<GarageLevelVisual>();
            lv2.minLevel = 2;
            foreach (var z in new[] { -2.0f, 1.2f })
            {
                var panel = Prim.Box(led.transform, "Panel", new Vector3(0.4f, 2.96f, z), new Vector3(1.2f, 0.04f, 0.6f), M("LedPanel", Palette.Led, 0.6f, Palette.Led * 3f), false);
                panel.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                var l = new GameObject("LED Light").AddComponent<Light>();
                l.transform.SetParent(led.transform, false);
                l.transform.localPosition = new Vector3(0.4f, 2.8f, z);
                l.type = LightType.Point;
                l.color = Palette.Led;
                l.range = 8f;
                l.intensity = 2.4f;
                l.shadows = z < 0 ? LightShadows.Soft : LightShadows.None;
            }
        }

        // ------------------------------------------------------------------ room

        static void BuildShell(Transform garage)
        {
            var floor = M("Concrete", Palette.Floor, 0.12f);
            var ceiling = M("Ceiling", Palette.Wall * 0.8f, 0.05f);
            var metal = M("Metal", Palette.Metal, 0.45f);
            var trim = M("Trim", Palette.Shadow, 0.2f);

            Prim.Box(garage, "Floor", new Vector3(0, -0.05f, 0), new Vector3(6.4f, 0.1f, 8.4f), floor);
            Prim.Box(garage, "Ceiling", new Vector3(0, 3.05f, 0), new Vector3(6.4f, 0.1f, 8.4f), ceiling);
            Prim.Box(garage, "OilStain", new Vector3(-0.4f, 0.002f, 1.6f), new Vector3(1.4f, 0.004f, 0.9f), M("Oil", Palette.Shadow * 1.4f, 0.7f), false);
            Prim.Box(garage, "OilStain2", new Vector3(0.5f, 0.002f, 2.4f), new Vector3(0.5f, 0.004f, 0.4f), M("Oil", Palette.Shadow * 1.4f, 0.7f), false);

            // Walls: one parent swaps grimy -> painted material at garage level 2
            var walls = new GameObject("Walls");
            walls.transform.SetParent(garage, false);
            var wallGrime = M("WallGrime", Palette.Wall, 0.05f);
            var wallPaint = M("WallPaint", Palette.WallRenovated, 0.15f);
            var wr = new List<Renderer>();
            void W(string n, Vector3 p, Vector3 s) => wr.Add(Prim.Box(walls.transform, n, p, s, wallGrime).GetComponent<Renderer>());
            W("Back", new Vector3(0, 1.5f, -4.1f), new Vector3(6.4f, 3.2f, 0.2f));
            W("Right", new Vector3(3.1f, 1.5f, 0), new Vector3(0.2f, 3.2f, 8.4f));
            // Left wall with a window opening (z -1..1, y 1.2..2.1)
            W("Left_A", new Vector3(-3.1f, 1.5f, -2.6f), new Vector3(0.2f, 3.2f, 3.2f));
            W("Left_B", new Vector3(-3.1f, 1.5f, 2.6f), new Vector3(0.2f, 3.2f, 3.2f));
            W("Left_Low", new Vector3(-3.1f, 0.6f, 0f), new Vector3(0.2f, 1.2f, 2.0f));
            W("Left_High", new Vector3(-3.1f, 2.5f, 0f), new Vector3(0.2f, 0.8f, 2.0f));
            W("Front_L", new Vector3(-2.95f, 1.5f, 4.1f), new Vector3(0.5f, 3.2f, 0.2f));
            W("Front_R", new Vector3(2.95f, 1.5f, 4.1f), new Vector3(0.5f, 3.2f, 0.2f));
            W("Front_Top", new Vector3(0, 2.85f, 4.1f), new Vector3(6.4f, 0.5f, 0.2f));
            var lv = walls.AddComponent<GarageLevelVisual>();
            lv.materialPerLevel = new[] { wallGrime, wallPaint };
            lv.renderers = wr.ToArray();

            // Baseboards
            Prim.Box(garage, "Base_Back", new Vector3(0, 0.06f, -3.99f), new Vector3(6.0f, 0.12f, 0.03f), trim, false);
            Prim.Box(garage, "Base_Right", new Vector3(2.99f, 0.06f, 0), new Vector3(0.03f, 0.12f, 8.0f), trim, false);
            Prim.Box(garage, "Base_Left", new Vector3(-2.99f, 0.06f, 0), new Vector3(0.03f, 0.12f, 8.0f), trim, false);

            // Window: frame + emissive, non-shadow-casting pane so daylight comes through
            var frame = M("WindowFrame", Palette.Wood * 0.8f, 0.3f);
            Prim.Box(garage, "WinFrameTop", new Vector3(-3.0f, 2.12f, 0), new Vector3(0.12f, 0.06f, 2.06f), frame);
            Prim.Box(garage, "WinFrameBot", new Vector3(-3.0f, 1.18f, 0), new Vector3(0.16f, 0.06f, 2.06f), frame);
            Prim.Box(garage, "WinFrameMid", new Vector3(-3.0f, 1.65f, 0), new Vector3(0.08f, 0.94f, 0.05f), frame);
            var pane = Prim.Box(garage, "WinPane", new Vector3(-3.05f, 1.65f, 0), new Vector3(0.02f, 0.92f, 2.0f), M("WindowGlass", Palette.Daylight * 0.5f, 0.9f, Palette.Daylight * 1.4f), false);
            pane.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

            // Roll-up garage door with ribs
            var door = new GameObject("GarageDoor").transform;
            door.SetParent(garage, false);
            Prim.Box(door, "Door", new Vector3(0, 1.3f, 4.12f), new Vector3(5.4f, 2.6f, 0.08f), metal);
            for (int i = 0; i < 8; i++)
                Prim.Box(door, "Rib", new Vector3(0, 0.2f + i * 0.32f, 4.07f), new Vector3(5.4f, 0.03f, 0.03f), M("MetalDark", Palette.MetalDark, 0.4f), false);
            Prim.Box(door, "Handle", new Vector3(0, 0.35f, 4.06f), new Vector3(0.4f, 0.05f, 0.05f), trim, false);
            Sign(garage, "KUNDENEINGANG", new Vector3(0, 2.35f, 4.0f), Quaternion.identity, 0.9f, Palette.TextDim);
        }

        static void BuildWorkbench(Transform garage, Transform anchors, int index, Vector3 pos, float length, int minLevel)
        {
            var root = new GameObject(index == 0 ? "Workbench" : "Workbench 2 (Level 2)");
            root.transform.SetParent(garage, false);
            root.transform.position = pos;
            if (minLevel > 1)
            {
                var v = root.AddComponent<GarageLevelVisual>();
                v.minLevel = minLevel;
            }
            var t = root.transform;
            var wood = M("BenchWood", Palette.Wood, 0.25f);
            var steel = M("Metal", Palette.Metal, 0.45f);
            Prim.Box(t, "Top", new Vector3(0, 0.86f, 0), new Vector3(0.9f, 0.06f, length), wood);
            foreach (var dz in new[] { -length / 2 + 0.08f, length / 2 - 0.08f })
            foreach (var dx in new[] { -0.36f, 0.36f })
                Prim.Box(t, "Leg", new Vector3(dx, 0.42f, dz), new Vector3(0.06f, 0.84f, 0.06f), steel);
            Prim.Box(t, "Shelf", new Vector3(0, 0.25f, 0), new Vector3(0.8f, 0.03f, length - 0.2f), wood, false);
            Prim.Box(t, "Pegboard", new Vector3(0.52f, 1.55f, 0), new Vector3(0.03f, 1.0f, length - 0.1f), M("Pegboard", Palette.Beige * 0.75f, 0.1f), false);
            for (int i = 0; i < 5; i++)
                Prim.Box(t, "Tool", new Vector3(0.49f, 1.4f + (i % 2) * 0.25f, -length / 2 + 0.3f + i * 0.28f), new Vector3(0.03f, 0.18f, 0.04f), M("ToolRed", Palette.Warning * 0.7f, 0.4f), false);
            Prim.Box(t, "Mat", new Vector3(-0.1f, 0.892f, -0.35f), new Vector3(0.62f, 0.006f, 0.75f), M("EsdMat", new Color(0.18f, 0.3f, 0.36f), 0.2f), false);

            // Spot: the PC stands with its open side (local +x) facing the player (world -x)
            var anchorGo = new GameObject($"Spot Workbench {index}");
            anchorGo.transform.SetParent(anchors, false);
            anchorGo.transform.SetPositionAndRotation(pos + new Vector3(-0.1f, 0.895f, -0.35f), Quaternion.Euler(0, 180, 0));
            AddAnchor(anchorGo, SpotArea.Workbench, index, new Vector3(0.6f, 0.5f, 0.7f));
            if (minLevel > 1) anchorGo.transform.SetParent(t, true); // hide with the bench

            // Monitor + keyboard station
            var station = new GameObject("Station");
            station.transform.SetParent(t, false);
            station.transform.localPosition = new Vector3(0, 0.89f, length > 1.8f ? 0.5f : 0.45f);
            var st = station.transform;
            var plastic = M("MonitorPlastic", Palette.Shadow * 1.6f, 0.4f);
            Prim.Box(st, "Stand", new Vector3(0.22f, 0.12f, 0), new Vector3(0.08f, 0.24f, 0.08f), plastic);
            Prim.Box(st, "Monitor", new Vector3(0.2f, 0.42f, 0), new Vector3(0.05f, 0.36f, 0.56f), plastic);
            var screen = Prim.Box(st, "Screen", new Vector3(0.172f, 0.42f, 0), new Vector3(0.006f, 0.32f, 0.52f), M("ScreenDark", new Color(0.03f, 0.05f, 0.06f), 0.8f, Palette.Accent * 0.05f), false);
            var text = WorldText(st, "ScreenText", "", new Vector3(0.166f, 0.42f, 0), Quaternion.Euler(0, 90, 0), new Vector2(0.5f, 0.3f), 0.32f, Palette.Text);
            text.alignment = TextAlignmentOptions.TopLeft;
            Prim.Box(st, "Keyboard", new Vector3(-0.15f, 0.015f, 0), new Vector3(0.16f, 0.025f, 0.44f), plastic);
            var ws = station.AddComponent<WorkbenchStation>();
            ws.workbenchIndex = index;
            ws.screen = text;
            ws.screenGlow = screen.GetComponent<Renderer>();
        }

        static void BuildDesk(Transform garage)
        {
            var root = new GameObject("Office Desk");
            root.transform.SetParent(garage, false);
            root.transform.position = new Vector3(-2.3f, 0, -3.35f);
            var t = root.transform;
            var wood = M("DeskWood", Palette.Wood * 0.85f, 0.3f);
            Prim.Box(t, "Top", new Vector3(0, 0.76f, 0), new Vector3(1.4f, 0.05f, 0.75f), wood);
            Prim.Box(t, "SideL", new Vector3(-0.66f, 0.38f, 0), new Vector3(0.04f, 0.76f, 0.7f), wood);
            Prim.Box(t, "Drawers", new Vector3(0.48f, 0.38f, 0), new Vector3(0.42f, 0.76f, 0.7f), wood);

            var term = new GameObject("Terminal");
            term.transform.SetParent(t, false);
            term.transform.localPosition = new Vector3(-0.1f, 0.785f, -0.05f);
            var beige = M("Beige", Palette.Beige, 0.3f);
            Prim.Box(term.transform, "CRT", new Vector3(0, 0.22f, -0.05f), new Vector3(0.44f, 0.38f, 0.4f), beige);
            Prim.Box(term.transform, "Screen", new Vector3(0, 0.23f, 0.152f), new Vector3(0.34f, 0.27f, 0.01f), M("CrtGlow", new Color(0.04f, 0.09f, 0.1f), 0.9f, Palette.Accent * 0.35f), false);
            var label = WorldText(term.transform, "ScreenText", "NEXUS OS 0.1\n> AUFTRÄGE\n> TEILE\n> FIRMA_", new Vector3(0, 0.23f, 0.159f), Quaternion.Euler(0, 180, 0), new Vector2(0.32f, 0.25f), 0.22f, Palette.Accent);
            label.alignment = TextAlignmentOptions.TopLeft;
            Prim.Box(term.transform, "Keyboard", new Vector3(0, 0.015f, 0.26f), new Vector3(0.42f, 0.03f, 0.15f), beige);
            Prim.Box(term.transform, "Tower", new Vector3(0.42f, 0.2f, -0.05f), new Vector3(0.18f, 0.4f, 0.4f), beige);
            term.AddComponent<TerminalStation>();

            // Chair
            var chair = M("Chair", Palette.Prop * 0.8f, 0.2f);
            Prim.Box(t, "Seat", new Vector3(-0.1f, 0.45f, 0.75f), new Vector3(0.45f, 0.06f, 0.45f), chair);
            Prim.Box(t, "Back", new Vector3(-0.1f, 0.75f, 0.97f), new Vector3(0.45f, 0.55f, 0.05f), chair);
            Prim.Box(t, "Post", new Vector3(-0.1f, 0.22f, 0.75f), new Vector3(0.05f, 0.44f, 0.05f), M("Metal", Palette.Metal, 0.45f), false);

            // Desk lamp (warm pool of light on the desk)
            var lamp = new GameObject("Desk Lamp Light").AddComponent<Light>();
            lamp.transform.SetParent(t, false);
            lamp.transform.localPosition = new Vector3(0.5f, 1.25f, 0.05f);
            lamp.type = LightType.Point;
            lamp.color = Palette.Bulb;
            lamp.range = 2.6f;
            lamp.intensity = 1.2f;
            Prim.Cylinder(t, "LampShade", new Vector3(0.5f, 1.15f, -0.05f), new Vector3(0.16f, 0.06f, 0.16f), M("LampShade", Palette.Prop, 0.3f, Palette.Bulb * 0.2f), false);
            Prim.Cylinder(t, "LampArm", new Vector3(0.55f, 0.95f, -0.15f), new Vector3(0.02f, 0.2f, 0.02f), M("Metal", Palette.Metal, 0.45f), false);

            // Sign above the desk: level 1 cardboard, level 2 lit logo
            var card = new GameObject("Sign Cardboard (Level 1)");
            card.transform.SetParent(garage, false);
            var c1 = card.AddComponent<GarageLevelVisual>();
            c1.minLevel = 1; c1.maxLevel = 1;
            Prim.Box(card.transform, "Card", new Vector3(-2.0f, 2.05f, -3.98f), new Vector3(1.4f, 0.4f, 0.02f), M("Cardboard", Palette.Wood * 1.35f, 0.05f), false);
            WorldText(card.transform, "Text", "NEXUS IT  –  PC-Reparatur", new Vector3(-2.0f, 2.05f, -3.965f), Quaternion.Euler(0, 180, 0), new Vector2(1.3f, 0.35f), 1.1f, Palette.Shadow);
            var logo = new GameObject("Sign Logo (Level 2)");
            logo.transform.SetParent(garage, false);
            var c2 = logo.AddComponent<GarageLevelVisual>();
            c2.minLevel = 2;
            var lt = WorldText(logo.transform, "Logo", "NEXUS IT", new Vector3(-1.6f, 2.2f, -3.98f), Quaternion.Euler(0, 180, 0), new Vector2(2.4f, 0.6f), 3.6f, Palette.Accent);
            lt.fontStyle = FontStyles.Bold;
            lt.characterSpacing = 12f;
        }

        static void BuildIntakeShelf(Transform garage, Transform anchors)
        {
            var root = Shelf(garage, "Intake Shelf", new Vector3(-2.6f, 0, 2.6f), 1.9f, -90f);
            Sign(root.transform, "EINGANG", new Vector3(0, 1.55f, -0.18f), Quaternion.Euler(0, 0, 0), 0.7f, Palette.Accent, local: true);
            for (int i = 0; i < Balance.IntakeSpots; i++)
            {
                var a = new GameObject($"Spot Intake {i}");
                a.transform.SetParent(anchors, false);
                a.transform.SetPositionAndRotation(new Vector3(-2.6f, 0.63f, 2.0f + i * 0.6f), Quaternion.Euler(0, 90, 0));
                AddAnchor(a, SpotArea.Intake, i, new Vector3(0.5f, 0.5f, 0.55f));
            }
        }

        static void BuildPickupShelf(Transform garage, Transform anchors)
        {
            var root = Shelf(garage, "Pickup Shelf", new Vector3(2.6f, 0, 3.3f), 1.3f, 90f);
            Sign(root.transform, "ABHOLUNG", new Vector3(0, 1.55f, -0.18f), Quaternion.Euler(0, 0, 0), 0.7f, Palette.Money, local: true);
            for (int i = 0; i < Balance.PickupSpots; i++)
            {
                var a = new GameObject($"Spot Pickup {i}");
                a.transform.SetParent(anchors, false);
                a.transform.SetPositionAndRotation(new Vector3(2.6f, 0.63f, 3.0f + i * 0.6f), Quaternion.Euler(0, -90, 0));
                AddAnchor(a, SpotArea.Pickup, i, new Vector3(0.5f, 0.5f, 0.55f));
            }
        }

        static GameObject Shelf(Transform garage, string name, Vector3 pos, float length, float yaw)
        {
            var root = new GameObject(name);
            root.transform.SetParent(garage, false);
            root.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            var t = root.transform;
            var steel = M("ShelfSteel", Palette.Metal * 0.9f, 0.4f);
            var board = M("ShelfBoard", Palette.Prop, 0.2f);
            // local x = along the shelf, local z = depth (front at -z after the yaw)
            foreach (var y in new[] { 0.12f, 0.6f, 1.35f })
                Prim.Box(t, "Board", new Vector3(0, y, 0), new Vector3(length, 0.03f, 0.5f), board);
            foreach (var x in new[] { -length / 2, length / 2 })
            foreach (var z in new[] { -0.23f, 0.23f })
                Prim.Box(t, "Post", new Vector3(x, 0.8f, z), new Vector3(0.04f, 1.6f, 0.04f), steel);
            return root;
        }

        static void BuildScrapBin(Transform garage)
        {
            var root = new GameObject("Scrap Bin");
            root.transform.SetParent(garage, false);
            root.transform.position = new Vector3(2.55f, 0, -3.45f);
            var t = root.transform;
            var olive = M("Olive", Palette.Prop, 0.15f);
            Prim.Box(t, "Bottom", new Vector3(0, 0.03f, 0), new Vector3(0.7f, 0.06f, 0.6f), olive);
            Prim.Box(t, "W1", new Vector3(0, 0.3f, 0.29f), new Vector3(0.7f, 0.6f, 0.03f), olive);
            Prim.Box(t, "W2", new Vector3(0, 0.3f, -0.29f), new Vector3(0.7f, 0.6f, 0.03f), olive);
            Prim.Box(t, "W3", new Vector3(0.34f, 0.3f, 0), new Vector3(0.03f, 0.6f, 0.6f), olive);
            Prim.Box(t, "W4", new Vector3(-0.34f, 0.3f, 0), new Vector3(0.03f, 0.6f, 0.6f), olive);
            for (int i = 0; i < 6; i++)
            {
                var j = Prim.Box(t, "Junk", new Vector3(-0.2f + (i % 3) * 0.2f, 0.45f + (i / 3) * 0.06f, -0.12f + (i % 2) * 0.2f),
                    new Vector3(0.18f, 0.03f, 0.12f), M("JunkBoard", new Color(0.12f, 0.23f, 0.18f), 0.3f), false);
                j.transform.localRotation = Quaternion.Euler(i * 13f, i * 37f, i * 7f);
            }
            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0, 0.35f, 0);
            col.size = new Vector3(0.7f, 0.7f, 0.6f);
            root.AddComponent<ScrapBin>();
            Sign(t, "SCHROTT", new Vector3(0, 0.75f, 0.31f), Quaternion.Euler(0, 180, 0), 0.5f, Palette.Warning, local: true);
        }

        static void BuildProps(Transform garage)
        {
            var props = new GameObject("Props (Level 1 junk)");
            props.transform.SetParent(garage, false);
            var junk = props.AddComponent<GarageLevelVisual>();
            junk.minLevel = 1; junk.maxLevel = 1;
            var t = props.transform;
            var rubber = M("Rubber", Palette.Shadow * 1.3f, 0.1f);
            for (int i = 0; i < 3; i++)
            {
                var tire = Prim.Cylinder(t, "Tire", new Vector3(-2.45f, 0.11f + i * 0.21f, 0.9f), new Vector3(0.62f, 0.1f, 0.62f), rubber);
                tire.transform.localRotation = Quaternion.Euler(0, i * 20f, 0);
            }
            var box = M("Box", Palette.Wood * 1.25f, 0.05f);
            Prim.Box(t, "Box1", new Vector3(-0.6f, 0.25f, -3.7f), new Vector3(0.6f, 0.5f, 0.45f), box);
            Prim.Box(t, "Box2", new Vector3(-0.55f, 0.7f, -3.72f), new Vector3(0.5f, 0.4f, 0.4f), box).transform.localRotation = Quaternion.Euler(0, 12, 0);
            Prim.Box(t, "Box3", new Vector3(0.2f, 0.2f, -3.75f), new Vector3(0.45f, 0.4f, 0.4f), box).transform.localRotation = Quaternion.Euler(0, -8, 0);
            var beige = M("Beige", Palette.Beige, 0.3f);
            var crt = Prim.Box(t, "OldCRT", new Vector3(1.2f, 0.19f, -3.6f), new Vector3(0.42f, 0.38f, 0.4f), beige);
            crt.transform.localRotation = Quaternion.Euler(0, 25, 0);
            var crt2 = Prim.Box(t, "OldCRT2", new Vector3(1.25f, 0.55f, -3.62f), new Vector3(0.36f, 0.32f, 0.34f), beige);
            crt2.transform.localRotation = Quaternion.Euler(0, -10, 6);
            Prim.Box(t, "Broken Tower", new Vector3(-1.6f, 0.2f, 3.6f), new Vector3(0.2f, 0.42f, 0.45f), beige).transform.localRotation = Quaternion.Euler(0, 0, 88);
            Prim.Cylinder(t, "Cable", new Vector3(0.6f, 0.01f, 0.3f), new Vector3(0.02f, 0.9f, 0.02f), M("Cable", Palette.Shadow), false).transform.localRotation = Quaternion.Euler(90, 40, 0);
            Prim.Box(t, "Bucket", new Vector3(-2.65f, 0.18f, -0.9f), new Vector3(0.3f, 0.36f, 0.3f), M("Olive", Palette.Prop, 0.15f));

            var nice = new GameObject("Props (Level 2)");
            nice.transform.SetParent(garage, false);
            var lv2 = nice.AddComponent<GarageLevelVisual>();
            lv2.minLevel = 2;
            Prim.Box(nice.transform, "Rug", new Vector3(0.3f, 0.004f, -1.0f), new Vector3(2.2f, 0.008f, 1.6f), M("Rug", Palette.Accent * 0.35f, 0.05f), false);
            Prim.Cylinder(nice.transform, "Pot", new Vector3(-2.6f, 0.18f, -2.3f), new Vector3(0.3f, 0.18f, 0.3f), M("Pot", Palette.Warning * 0.6f, 0.2f));
            Prim.Sphere(nice.transform, "Plant", new Vector3(-2.6f, 0.6f, -2.3f), new Vector3(0.5f, 0.6f, 0.5f), M("Plant", new Color(0.3f, 0.48f, 0.3f), 0.2f));
            Prim.Box(nice.transform, "Server Cabinet (coming soon)", new Vector3(-2.65f, 0.6f, 0.9f), new Vector3(0.5f, 1.2f, 0.6f), M("MetalDark", Palette.MetalDark, 0.4f));
            Prim.Box(nice.transform, "Cabinet LEDs", new Vector3(-2.39f, 0.9f, 0.9f), new Vector3(0.01f, 0.4f, 0.3f), M("CabinetLeds", Palette.Accent * 0.5f, 0.5f, Palette.Accent * 1.5f), false);
        }

        // ------------------------------------------------------------------ player, cameras, systems

        static (FirstPersonController, Transform, Transform, PlayerInteractor) BuildPlayer(Transform spawn)
        {
            var go = new GameObject("Player");
            go.transform.SetPositionAndRotation(spawn.position, spawn.rotation);
            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.28f;
            cc.center = new Vector3(0, 0.9f, 0);
            cc.stepOffset = 0.3f;
            var head = new GameObject("Head").transform;
            head.SetParent(go.transform, false);
            head.localPosition = new Vector3(0, 1.62f, 0);
            var hold = new GameObject("HoldPoint").transform;
            hold.SetParent(head, false);
            hold.localPosition = new Vector3(0.26f, -0.42f, 0.62f);
            hold.localRotation = Quaternion.Euler(4f, -70f, 0f);

            var fp = go.AddComponent<FirstPersonController>();
            Set(fp, "head", head);
            var interactor = go.AddComponent<PlayerInteractor>();
            Set(interactor, "aim", head);
            return (fp, head, hold, interactor);
        }

        static void BuildCameras(Transform head)
        {
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Palette.Shadow;
            cam.nearClipPlane = 0.03f;
            cam.farClipPlane = 60f;
            camGo.AddComponent<AudioListener>();
            var data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.dithering = true; // dark, low-contrast garage: dithering hides gradient banding
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            var brain = camGo.AddComponent<CinemachineBrain>();
            brain.IgnoreTimeScale = true;
            brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, 1.4f);

            var fpCam = new GameObject("CM First Person").AddComponent<CinemachineCamera>();
            fpCam.Follow = head;
            fpCam.Lens.FieldOfView = 70f;
            fpCam.Lens.NearClipPlane = 0.03f;
            fpCam.Priority.Value = 0;
            fpCam.gameObject.AddComponent<CinemachineHardLockToTarget>();
            fpCam.gameObject.AddComponent<CinemachineRotateWithFollowTarget>();

            var lookAt = new GameObject("Title LookAt").transform;
            lookAt.position = new Vector3(0.6f, 1.0f, -1.6f);
            var titleCam = new GameObject("CM Title").AddComponent<CinemachineCamera>();
            titleCam.transform.SetPositionAndRotation(new Vector3(-1.9f, 2.2f, 3.2f), Quaternion.LookRotation(lookAt.position - new Vector3(-1.9f, 2.2f, 3.2f)));
            titleCam.Lens.FieldOfView = 55f;
            titleCam.Priority.Value = 20;
            var drift = titleCam.gameObject.AddComponent<TitleCameraDrift>();
            drift.lookTarget = lookAt;

            var dir = new GameObject("Camera Director").AddComponent<CameraDirector>();
            dir.titleCamera = titleCam;
            dir.playerCamera = fpCam;
        }

        static void BuildSystems(ContentDatabaseAsset content, FirstPersonController fp, Transform hold, Transform spawn, PlayerInteractor interactor)
        {
            var sys = new GameObject("Systems");
            var root = sys.AddComponent<GameRoot>();
            Set(root, "contentAsset", content);
            sys.AddComponent<Sfx>();
            var world = sys.AddComponent<WorldController>();
            world.Configure(_baseLit, hold, fp, spawn);
            EditorUtility.SetDirty(world);

            var ui = new GameObject("UI");
            var hud = ui.AddComponent<Hud>();
            hud.Configure(interactor);
            EditorUtility.SetDirty(hud);
            ui.AddComponent<InventoryUI>();
            ui.AddComponent<TerminalUI>();
            ui.AddComponent<MenuUI>();
        }

        // ------------------------------------------------------------------ helpers

        static void AddAnchor(GameObject go, SpotArea area, int index, Vector3 size)
        {
            var col = go.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = size;
            col.center = new Vector3(0, size.y / 2f, 0);
            var a = go.AddComponent<SpotAnchor>();
            a.area = area;
            a.index = index;
        }

        static TextMeshPro WorldText(Transform parent, string name, string text, Vector3 localPos, Quaternion localRot, Vector2 size, float fontSize, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            var t = go.AddComponent<TextMeshPro>();
            t.rectTransform.sizeDelta = size;
            t.text = text;
            t.fontSize = fontSize;
            t.color = color;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.Normal;
            return t;
        }

        static void Sign(Transform parent, string text, Vector3 pos, Quaternion rot, float size, Color color, bool local = false)
        {
            var t = WorldText(parent, "Sign " + text, text, pos, rot, new Vector2(2f, 0.4f), size, color);
            if (!local) t.transform.SetPositionAndRotation(pos, rot);
            t.fontStyle = FontStyles.Bold;
            t.characterSpacing = 8f;
        }

        static void Set(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            if (p == null) { Debug.LogError($"[NEXUS IT] Feld '{field}' auf {target.GetType().Name} nicht gefunden"); return; }
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
