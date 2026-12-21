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
using UnityEngine.Video;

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
            BuildCertificates(garage);
            BuildWorldMap(garage);
            var grid = BuildAnnex();
            Fx.CreateDust(garage, new Vector3(0f, 1.5f, 0.5f), new Vector3(5.4f, 2.6f, 6.5f), ParticleMat(false), new Color(1f, 0.92f, 0.75f, 0.45f));

            var spawn = new GameObject("PlayerSpawn").transform;
            spawn.SetPositionAndRotation(new Vector3(0.2f, 0.02f, -0.6f), Quaternion.Euler(0, 105f, 0));
            var (player, head, hold, interactor) = BuildPlayer(spawn);
            BuildCameras(head);
            BuildSystems(content, player, hold, spawn, interactor, head, grid);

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
            TextureForge.Apply(m, "BaseLit"); // runtime materials (computers, parts, staff) are clones: fine plastic grain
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
            TextureForge.Apply(m, name);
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
            // Back wall: solid until the annex is built, then with a door opening (x 0.4..1.6, up to 2.2 m)
            var backSolid = Prim.Box(walls.transform, "Back", new Vector3(0, 1.5f, -4.1f), new Vector3(6.4f, 3.2f, 0.2f), wallGrime);
            wr.Add(backSolid.GetComponent<Renderer>());
            var bs = backSolid.AddComponent<GarageLevelVisual>();
            bs.maxLevel = 2;
            var backDoor = new GameObject("Back with door (Level 3)");
            backDoor.transform.SetParent(walls.transform, false);
            backDoor.AddComponent<GarageLevelVisual>().minLevel = 3;
            wr.Add(Prim.Box(backDoor.transform, "Back_L", new Vector3(-1.4f, 1.5f, -4.1f), new Vector3(3.6f, 3.2f, 0.2f), wallGrime).GetComponent<Renderer>());
            wr.Add(Prim.Box(backDoor.transform, "Back_R", new Vector3(2.4f, 1.5f, -4.1f), new Vector3(1.6f, 3.2f, 0.2f), wallGrime).GetComponent<Renderer>());
            wr.Add(Prim.Box(backDoor.transform, "Back_Top", new Vector3(1.0f, 2.65f, -4.1f), new Vector3(1.2f, 0.9f, 0.2f), wallGrime).GetComponent<Renderer>());
            var doorTrim = M("DoorFrame", Palette.MetalDark, 0.4f);
            Prim.Box(backDoor.transform, "Frame_L", new Vector3(0.38f, 1.1f, -4.1f), new Vector3(0.05f, 2.2f, 0.24f), doorTrim, false);
            Prim.Box(backDoor.transform, "Frame_R", new Vector3(1.62f, 1.1f, -4.1f), new Vector3(0.05f, 2.2f, 0.24f), doorTrim, false);
            Prim.Box(backDoor.transform, "Frame_T", new Vector3(1.0f, 2.22f, -4.1f), new Vector3(1.29f, 0.05f, 0.24f), doorTrim, false);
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
            // What you see when the door rolls up: driveway, a hedge and a bright sky wall.
            var outside = new GameObject("Outside").transform;
            outside.SetParent(garage, false);
            Prim.Box(outside, "Driveway", new Vector3(0, -0.06f, 7.5f), new Vector3(9f, 0.1f, 6.6f), M("Asphalt", new Color(0.24f, 0.25f, 0.26f), 0.15f), false);
            Prim.Box(outside, "Kerb", new Vector3(0, 0.03f, 9.6f), new Vector3(9f, 0.12f, 0.25f), M("Kerb", new Color(0.6f, 0.6f, 0.58f), 0.2f), false);
            Prim.Box(outside, "Hedge", new Vector3(0, 0.4f, 10.4f), new Vector3(9f, 0.8f, 0.8f), M("Hedge", new Color(0.22f, 0.36f, 0.2f), 0.1f), false);
            var sky = Prim.Box(outside, "Sky", new Vector3(0, 3f, 12f), new Vector3(30f, 8f, 0.1f), M("Sky", Palette.Daylight * 0.8f, 0.0f, Palette.Daylight * 0.75f), false);
            sky.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            var outLight = new GameObject("Door Daylight").AddComponent<Light>();
            outLight.transform.SetParent(outside, false);
            outLight.transform.SetPositionAndRotation(new Vector3(0, 2.2f, 6.2f), Quaternion.Euler(28f, 180f, 0));
            outLight.type = LightType.Spot;
            outLight.spotAngle = 80f;
            outLight.range = 10f;
            outLight.color = Palette.Daylight;
            outLight.intensity = 4f;
            outLight.shadows = LightShadows.None;
            BuildDronePad(outside);
            var gd = door.gameObject.AddComponent<GarageDoor>();
            gd.outsideLight = outLight;
            Sign(garage, "KUNDENEINGANG", new Vector3(0, 2.35f, 4.0f), Quaternion.identity, 0.9f, Palette.TextDim);
        }

        /// <summary>Drone landing pad on the driveway (phase 6), hidden until bought.</summary>
        static void BuildDronePad(Transform outside)
        {
            var root = new GameObject("Drone").transform;
            root.SetParent(outside, false);
            root.localPosition = new Vector3(2.9f, 0f, 6.6f);
            var ctrl = root.gameObject.AddComponent<DroneController>();
            var pad = new GameObject("Pad").transform;
            pad.SetParent(root, false);
            Prim.Cylinder(pad, "Plate", new Vector3(0, 0.02f, 0), new Vector3(1.5f, 0.02f, 1.5f), M("PadGrey", new Color(0.3f, 0.32f, 0.34f), 0.3f), false);
            Prim.Cylinder(pad, "Ring", new Vector3(0, 0.025f, 0), new Vector3(1.35f, 0.02f, 1.35f), M("PadYellow", new Color(0.95f, 0.78f, 0.2f), 0.3f), false);
            Prim.Cylinder(pad, "Inner", new Vector3(0, 0.03f, 0), new Vector3(1.2f, 0.02f, 1.2f), M("PadGrey", new Color(0.3f, 0.32f, 0.34f), 0.3f), false);
            var hMat = M("PadWhite", new Color(0.92f, 0.92f, 0.9f), 0.3f);
            Prim.Box(pad, "H_L", new Vector3(-0.2f, 0.045f, 0), new Vector3(0.08f, 0.01f, 0.55f), hMat, false);
            Prim.Box(pad, "H_R", new Vector3(0.2f, 0.045f, 0), new Vector3(0.08f, 0.01f, 0.55f), hMat, false);
            Prim.Box(pad, "H_M", new Vector3(0, 0.045f, 0), new Vector3(0.34f, 0.01f, 0.08f), hMat, false);
            foreach (var a in new[] { 45f, 135f, 225f, 315f })
            {
                var p = Quaternion.Euler(0, a, 0) * new Vector3(0, 0, 0.72f);
                Prim.Cylinder(pad, "PadLight", p + new Vector3(0, 0.05f, 0), new Vector3(0.06f, 0.03f, 0.06f), M("PadLight", Palette.Money, 0.5f, Palette.Money * 3f), false);
            }

            // The drone: body, four arms with rotors, landing skids, a parcel slung underneath.
            var drone = new GameObject("Drone Body").transform;
            drone.SetParent(pad, false);
            drone.localPosition = new Vector3(0, 0.05f, 0);
            var body = M("DroneBody", new Color(0.14f, 0.15f, 0.17f), 0.6f);
            Prim.Box(drone, "Core", new Vector3(0, 0.22f, 0), new Vector3(0.32f, 0.1f, 0.32f), body, false);
            Prim.Box(drone, "Cap", new Vector3(0, 0.29f, 0), new Vector3(0.2f, 0.05f, 0.2f), M("DroneAccent", Palette.Accent, 0.6f, Palette.Accent * 0.8f), false);
            var rotors = new List<Spinner>();
            foreach (var a in new[] { 45f, 135f, 225f, 315f })
            {
                var dir = Quaternion.Euler(0, a, 0) * Vector3.forward;
                var arm = Prim.Box(drone, "Arm", dir * 0.28f + new Vector3(0, 0.22f, 0), new Vector3(0.05f, 0.03f, 0.4f), body, false);
                arm.transform.localRotation = Quaternion.Euler(0, a, 0);
                var hub = new GameObject("Rotor").transform;
                hub.SetParent(drone, false);
                hub.localPosition = dir * 0.46f + new Vector3(0, 0.27f, 0);
                Prim.Cylinder(hub, "Motor", Vector3.zero, new Vector3(0.06f, 0.03f, 0.06f), body, false);
                Prim.Box(hub, "Blade", new Vector3(0, 0.03f, 0), new Vector3(0.36f, 0.006f, 0.04f), M("Blade", new Color(0.8f, 0.82f, 0.85f), 0.4f), false);
                var sp = hub.gameObject.AddComponent<Spinner>();
                sp.axis = Vector3.up;
                sp.degreesPerSecond = 0f;
                sp.needsPower = false;
                rotors.Add(sp);
            }
            foreach (var x in new[] { -0.14f, 0.14f })
            {
                Prim.Box(drone, "Skid", new Vector3(x, 0.02f, 0), new Vector3(0.02f, 0.02f, 0.38f), body, false);
                Prim.Box(drone, "Strut", new Vector3(x, 0.1f, 0), new Vector3(0.015f, 0.16f, 0.015f), body, false);
            }
            var parcel = Prim.Box(drone, "Parcel", new Vector3(0, 0.1f, 0), new Vector3(0.26f, 0.14f, 0.2f), M("Cardboard", new Color(0.62f, 0.45f, 0.28f), 0.2f), false);
            Prim.Box(parcel.transform, "Tape", new Vector3(0, 0.51f, 0), new Vector3(1.01f, 0.04f, 0.25f), M("Tape", new Color(0.8f, 0.72f, 0.55f), 0.4f), false);
            ctrl.pad = pad;
            ctrl.drone = drone;
            ctrl.parcel = parcel.transform;
            ctrl.rotors = rotors.ToArray();
            pad.gameObject.SetActive(false);
        }

        /// <summary>Nine certificate frames on the left wall between desk and window, shown as career perks are unlocked.</summary>
        static void BuildCertificates(Transform garage)
        {
            var root = new GameObject("Certificate Wall");
            root.transform.SetParent(garage, false);
            var wall = root.AddComponent<CertificateWall>();
            int n = Perks.All.Count;
            wall.frames = new GameObject[n];
            wall.labels = new TextMeshPro[n];
            wall.seals = new Renderer[n];
            wall.masterSeal = M("SealGold", new Color(0.95f, 0.75f, 0.25f), 0.7f, new Color(0.3f, 0.2f, 0.05f));
            var frameMat = M("FrameWood", Palette.Wood * 0.55f, 0.4f);
            var paper = M("Paper", new Color(0.93f, 0.91f, 0.84f), 0.1f);
            var seal = M("SealRed", new Color(0.7f, 0.12f, 0.1f), 0.5f);
            for (int i = 0; i < n; i++)
            {
                int col = i / 3, row = i % 3;   // one column per branch, tier 1 at the bottom
                var f = new GameObject($"Certificate {Perks.All[i].id}");
                f.transform.SetParent(root.transform, false);
                f.transform.localPosition = new Vector3(-2.975f, 1.35f + row * 0.42f, -2.35f + col * 0.44f);
                Prim.Box(f.transform, "Frame", Vector3.zero, new Vector3(0.025f, 0.3f, 0.38f), frameMat, false);
                Prim.Box(f.transform, "Paper", new Vector3(0.014f, 0, 0), new Vector3(0.005f, 0.26f, 0.34f), paper, false);
                wall.seals[i] = Prim.Cylinder(f.transform, "Seal", new Vector3(0.018f, -0.085f, 0.12f), new Vector3(0.04f, 0.004f, 0.04f), seal, false).GetComponent<Renderer>();
                wall.seals[i].transform.localRotation = Quaternion.Euler(0, 0, 90);
                var t = WorldText(f.transform, "Text", "", new Vector3(0.018f, 0.02f, 0), Quaternion.Euler(0, -90, 0), new Vector2(0.32f, 0.22f), 0.32f, new Color(0.15f, 0.13f, 0.1f));
                t.textWrappingMode = TextWrappingModes.Normal;
                wall.labels[i] = t;
                wall.frames[i] = f;
                f.SetActive(false);
            }
        }

        /// <summary>Dot-matrix map of Europe on the back wall above the scrap bin (phase 8). Dots and pins are built at runtime.</summary>
        static void BuildWorldMap(Transform garage)
        {
            var root = new GameObject("World Map");
            root.transform.SetParent(garage, false);
            root.transform.localPosition = new Vector3(2.36f, 1.82f, -3.962f);
            var t = root.transform;
            Prim.Box(t, "Frame", new Vector3(0, 0.03f, -0.014f), new Vector3(1.3f, 1.14f, 0.03f), M("MapFrame", Palette.MetalDark, 0.4f));
            Prim.Box(t, "Surface", new Vector3(0, 0.03f, 0.002f), new Vector3(1.24f, 1.08f, 0.004f), M("MapScreenMatte", new Color(0.012f, 0.022f, 0.03f), 0f), false);
            Prim.Box(t, "Glow", new Vector3(0, -0.515f, 0.006f), new Vector3(1.24f, 0.008f, 0.004f), M("MapGlow", Palette.Accent * 0.5f, 0.4f, Palette.Accent * 1.5f), false);
            var header = WorldText(t, "Header", "", new Vector3(0, 0.5f, 0.01f), Quaternion.Euler(0, 180, 0), new Vector2(1.18f, 0.12f), 0.5f, Palette.Text);
            header.alignment = TextAlignmentOptions.TopLeft;
            var footer = WorldText(t, "Footer", "", new Vector3(0, -0.475f, 0.01f), Quaternion.Euler(0, 180, 0), new Vector2(1.2f, 0.05f), 0.3f, Palette.TextDim);
            footer.alignment = TextAlignmentOptions.Left;
            footer.textWrappingMode = TextWrappingModes.NoWrap;
            var map = root.AddComponent<WorldMapView>();
            map.width = 1.12f;
            map.height = 0.84f;
            map.header = header;
            map.footer = footer;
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
        }

        // ------------------------------------------------------------------ annex (garage level 3)

        /// <summary>URP unlit particle material with a soft round sprite; additive for sparks, alpha-blended for dust.</summary>
        static Material ParticleMat(bool additive)
        {
            string texPath = Root + "/Textures/SoftDot.png";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (tex == null)
            {
                Directory.CreateDirectory(Root + "/Textures");
                var t = new Texture2D(64, 64, TextureFormat.RGBA32, false);
                for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(32, 32)) / 32f;
                    float a = Mathf.Clamp01(1f - d);
                    t.SetPixel(x, y, new Color(1, 1, 1, a * a));
                }
                File.WriteAllBytes(texPath, t.EncodeToPNG());
                Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(texPath);
                tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            }
            string path = MatDir + (additive ? "/NX_ParticleAdd.mat" : "/NX_ParticleSoft.mat");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material GhostMaterial()
        {
            string path = MatDir + "/NX_Ghost.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            // Transparent surface; the variant is kept in builds because this asset references it.
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.EnableKeyword("_EMISSION");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetColor("_BaseColor", new Color(Palette.Money.r, Palette.Money.g, Palette.Money.b, 0.35f));
            m.SetColor("_EmissionColor", Palette.Money * 0.6f);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Office and server room behind the garage: 6 x 5 m on the AnnexGrid. Returns the build-mode grid overlay.</summary>
        static GameObject BuildAnnex()
        {
            var annex = new GameObject("Annex (Level 3)");
            annex.AddComponent<GarageLevelVisual>().minLevel = 3;
            var t = annex.transform;
            float z0 = AnnexGrid.OriginZ, depth = Balance.AnnexCellsZ * AnnexGrid.Cell, zc = z0 - depth / 2f;
            var wall = M("WallPaint", Palette.WallRenovated, 0.15f);
            var floorMat = M("OfficeFloor", new Color(0.36f, 0.38f, 0.4f), 0.35f);
            var seam = M("FloorSeam", new Color(0.27f, 0.29f, 0.31f), 0.3f);
            Prim.Box(t, "Floor", new Vector3(0, -0.05f, zc), new Vector3(6.4f, 0.1f, depth + 0.1f), floorMat);
            Prim.Box(t, "Ceiling", new Vector3(0, 3.05f, zc), new Vector3(6.4f, 0.1f, depth + 0.1f), M("Ceiling", Palette.Wall * 0.8f, 0.05f));
            for (int x = 1; x < Balance.AnnexCellsX; x++)
                Prim.Box(t, "SeamX", new Vector3(AnnexGrid.OriginX + x, 0.001f, zc), new Vector3(0.01f, 0.002f, depth), seam, false);
            for (int z = 1; z < Balance.AnnexCellsZ; z++)
                Prim.Box(t, "SeamZ", new Vector3(0, 0.001f, z0 - z), new Vector3(6f, 0.002f, 0.01f), seam, false);
            Prim.Box(t, "Wall_Back", new Vector3(0, 1.5f, z0 - depth - 0.1f), new Vector3(6.4f, 3.2f, 0.2f), wall);
            Prim.Box(t, "Wall_Left", new Vector3(-3.1f, 1.5f, zc), new Vector3(0.2f, 3.2f, depth + 0.2f), wall);
            Prim.Box(t, "Wall_Right", new Vector3(3.1f, 1.5f, zc), new Vector3(0.2f, 3.2f, depth + 0.2f), wall);
            var trim = M("Trim", Palette.Shadow, 0.2f);
            Prim.Box(t, "Base_Back", new Vector3(0, 0.06f, z0 - depth + 0.01f), new Vector3(6.0f, 0.12f, 0.03f), trim, false);
            Prim.Box(t, "Base_Left", new Vector3(-2.99f, 0.06f, zc), new Vector3(0.03f, 0.12f, depth), trim, false);
            Prim.Box(t, "Base_Right", new Vector3(2.99f, 0.06f, zc), new Vector3(0.03f, 0.12f, depth), trim, false);
            // Walkway markings in front of the door (cells that stay free)
            var hazard = M("Walkway", Palette.Warning * 0.8f, 0.3f);
            for (int x = 0; x < Balance.AnnexCellsX; x++)
            for (int z = 0; z < Balance.AnnexCellsZ; z++)
            {
                if (!Balance.AnnexCellBlocked(x, z)) continue;
                var c = AnnexGrid.CellCenter(x, z);
                Prim.Box(t, "WalkwayL", c + new Vector3(-0.47f, 0.002f, 0), new Vector3(0.04f, 0.003f, 0.96f), hazard, false);
                Prim.Box(t, "WalkwayR", c + new Vector3(0.47f, 0.002f, 0), new Vector3(0.04f, 0.003f, 0.96f), hazard, false);
            }
            Sign(t, "BÜRO & SERVER", new Vector3(1.0f, 2.5f, -3.99f), Quaternion.Euler(0, 180, 0), 0.7f, Palette.Accent);

            // Lights: two LED panels (dimmed by AnnexPower when the breaker trips)
            var annexLights = new List<Light>();
            foreach (var z in new[] { z0 - 1.3f, z0 - 3.7f })
            {
                var panel = Prim.Box(t, "Panel", new Vector3(0, 2.96f, z), new Vector3(1.2f, 0.04f, 0.6f), M("LedPanel", Palette.Led, 0.6f, Palette.Led * 3f), false);
                panel.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                var l = new GameObject("Annex Light").AddComponent<Light>();
                l.transform.SetParent(t, false);
                l.transform.localPosition = new Vector3(0, 2.8f, z);
                l.type = LightType.Point;
                l.color = Palette.Led;
                l.range = 7f;
                l.intensity = 2.2f;
                l.shadows = z > z0 - 2f ? LightShadows.Soft : LightShadows.None;
                annexLights.Add(l);
            }
            // Red warning beacon above the door, only lit while the breaker is tripped
            Prim.Cylinder(t, "Beacon", new Vector3(-1.2f, 2.85f, z0 - 0.08f), new Vector3(0.08f, 0.05f, 0.08f), M("BeaconRed", new Color(0.7f, 0.1f, 0.08f), 0.6f, new Color(0.6f, 0.05f, 0.03f)), false);
            var warn = new GameObject("Warning Light").AddComponent<Light>();
            warn.transform.SetParent(t, false);
            warn.transform.localPosition = new Vector3(-1.2f, 2.6f, z0 - 0.5f);
            warn.type = LightType.Point;
            warn.color = new Color(1f, 0.15f, 0.1f);
            warn.range = 8f;
            warn.intensity = 0f;
            warn.shadows = LightShadows.None;
            var power = annex.AddComponent<AnnexPower>();
            power.mainLights = annexLights.ToArray();
            power.warningLight = warn;

            // Fiber router on the left wall, ports facing into the room (+x)
            var router = new GameObject("Fiber Router");
            router.transform.SetParent(t, false);
            router.transform.SetPositionAndRotation(new Vector3(-2.97f, 1.35f, z0 - 1.0f), Quaternion.Euler(0, 90, 0));
            var rt = router.transform;
            Prim.Box(rt, "Body", new Vector3(0, 0, 0.03f), new Vector3(0.42f, 0.2f, 0.06f), M("RouterBody", new Color(0.92f, 0.92f, 0.9f), 0.5f));
            Prim.Box(rt, "Led", new Vector3(-0.17f, 0.065f, 0.061f), new Vector3(0.015f, 0.015f, 0.004f), M("LedGreen", Palette.Money, 0.5f, Palette.Money * 2.5f), false);
            Prim.Cylinder(rt, "Fiber", new Vector3(0.23f, 0.35f, 0.03f), new Vector3(0.012f, 0.35f, 0.012f), M("FiberYellow", new Color(0.95f, 0.8f, 0.2f), 0.4f), false);
            WorldText(rt, "Label", "GLASFASER", new Vector3(0.0f, 0.065f, 0.061f), Quaternion.Euler(0, 180, 0), new Vector2(0.3f, 0.04f), 0.25f, Palette.Shadow);
            router.AddComponent<RouterView>();
            for (int p = 0; p < Balance.RouterPorts; p++)
            {
                var port = PortView.Create(rt, Simulation.RouterDeviceId, p, new Vector3(0.12f - p * 0.075f, -0.035f, 0.06f));
                // Scene objects need material assets, not the runtime cache.
                foreach (var r in port.GetComponentsInChildren<Renderer>()) r.sharedMaterial = M("PortSocket", new Color(0.08f, 0.09f, 0.1f), 0.3f);
            }

            // Fuse box for the server circuit
            var fuse = new GameObject("Fuse Box");
            fuse.transform.SetParent(t, false);
            fuse.transform.SetPositionAndRotation(new Vector3(-2.96f, 1.45f, z0 - 2.2f), Quaternion.Euler(0, 90, 0));
            var ft = fuse.transform;
            Prim.Box(ft, "Box", new Vector3(0, 0, 0.05f), new Vector3(0.36f, 0.48f, 0.1f), M("FuseGrey", new Color(0.75f, 0.76f, 0.74f), 0.3f));
            Prim.Box(ft, "Breaker", new Vector3(0, 0.04f, 0.105f), new Vector3(0.06f, 0.12f, 0.02f), M("Breaker", Palette.Shadow, 0.3f), false);
            var lamp = Prim.Box(ft, "Lamp", new Vector3(0.11f, 0.16f, 0.102f), new Vector3(0.03f, 0.03f, 0.01f), M("LedGreen", Palette.Money, 0.5f, Palette.Money * 2.5f), false);
            Prim.Box(ft, "Warn", new Vector3(0, -0.15f, 0.101f), new Vector3(0.12f, 0.1f, 0.002f), M("WarnYellow", new Color(0.95f, 0.8f, 0.2f), 0.3f), false);
            var fb = fuse.AddComponent<FuseBoxView>();
            fb.lamp = lamp.GetComponent<Renderer>();

            // Server-room monitor on the left wall: temperature, heat vs. cooling, failures (phase 6)
            var mon = new GameObject("Server Room Monitor");
            mon.transform.SetParent(t, false);
            mon.transform.SetPositionAndRotation(new Vector3(2.96f, 1.6f, z0 - 2.0f), Quaternion.Euler(0, -90, 0));
            var mt = mon.transform;
            var monFrame = Prim.Box(mt, "Frame", new Vector3(0, 0, 0.02f), new Vector3(1.04f, 0.64f, 0.04f), M("MonitorFrame", Palette.Accent * 0.5f, 0.4f, Palette.Accent * 0.6f));
            Prim.Box(mt, "Screen", new Vector3(0, 0, 0.041f), new Vector3(0.98f, 0.58f, 0.004f), M("MonitorScreen", new Color(0.02f, 0.03f, 0.04f), 0.8f), false);
            var monText = WorldText(mt, "Text", "", new Vector3(0, 0, 0.045f), Quaternion.Euler(0, 180, 0), new Vector2(0.94f, 0.56f), 1.0f, Palette.Text);
            monText.alignment = TMPro.TextAlignmentOptions.Center;
            var monitor = mon.AddComponent<ServerRoomMonitor>();
            monitor.text = monText;
            monitor.frame = monFrame.GetComponent<Renderer>();

            // Build-mode grid overlay (switched on only while placing furniture)
            var grid = new GameObject("Build Grid");
            grid.transform.SetParent(t, false);
            var line = M("GridLine", Palette.Accent * 0.5f, 0.3f, Palette.Accent * 0.7f);
            for (int x = 0; x <= Balance.AnnexCellsX; x++)
                Prim.Box(grid.transform, "GX", new Vector3(AnnexGrid.OriginX + x, 0.004f, zc), new Vector3(0.012f, 0.004f, depth), line, false)
                    .GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            for (int z = 0; z <= Balance.AnnexCellsZ; z++)
                Prim.Box(grid.transform, "GZ", new Vector3(0, 0.004f, z0 - z), new Vector3(6f, 0.004f, 0.012f), line, false)
                    .GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            grid.SetActive(false);
            return grid;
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

        static void BuildSystems(ContentDatabaseAsset content, FirstPersonController fp, Transform hold, Transform spawn, PlayerInteractor interactor,
            Transform head, GameObject grid)
        {
            var sys = new GameObject("Systems");
            var root = sys.AddComponent<GameRoot>();
            Set(root, "contentAsset", content);
            sys.AddComponent<Sfx>();
            sys.AddComponent<Music>();
            var world = sys.AddComponent<WorldController>();
            world.Configure(_baseLit, hold, fp, spawn);
            EditorUtility.SetDirty(world);
            sys.AddComponent<FacilityController>();
            sys.AddComponent<StaffController>();
            sys.AddComponent<RobotController>();
            var cables = sys.AddComponent<CableController>();
            cables.Configure(hold, interactor);
            EditorUtility.SetDirty(cables);
            var build = sys.AddComponent<BuildModeController>();
            build.Configure(head, GhostMaterial(), grid);
            EditorUtility.SetDirty(build);

            var fx = sys.AddComponent<Fx>();
            fx.Configure(ParticleMat(true), ParticleMat(false));
            EditorUtility.SetDirty(fx);

            var ui = new GameObject("UI");
            var hud = ui.AddComponent<Hud>();
            hud.Configure(interactor);
            EditorUtility.SetDirty(hud);
            ui.AddComponent<InventoryUI>();
            ui.AddComponent<TerminalUI>();
            ui.AddComponent<MenuUI>();

            var boot = new GameObject("Boot").AddComponent<BootSequence>();
            boot.Configure(AssetDatabase.LoadAssetAtPath<VideoClip>(Root + "/Video/DesignixIntro.webm"));
            EditorUtility.SetDirty(boot);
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
