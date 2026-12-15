using System;
using System.IO;
using System.Linq;
using KnockoutKing.Characters;
using KnockoutKing.Gameplay;
using KnockoutKing.UI;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace KnockoutKing.EditorTools
{
    /// <summary>
    /// Rebuilds the project's generated content from source art, idempotently:
    /// player settings, materials, VFX textures, prefabs (obstacles, environment, fighters) and the arena scene.
    /// Menu: Knockout King/Rebuild Everything.  Batch: -executeMethod KnockoutKing.EditorTools.ProjectSetup.ApplyBatch
    /// </summary>
    public static class ProjectSetup
    {
        public const string ArenaScene = "Assets/Scenes/GameMaps/Arena_SkyIslands.unity";
        const string Mat = "Assets/Art/Materials";
        const string Vfx = "Assets/Art/VFX";
        const string Obst = "Assets/Art/Props/Obstacles";
        const string Env = "Assets/Art/Environments/SkyIslands";
        const string PProps = "Assets/Prefabs/Props";
        const string PEnv = "Assets/Prefabs/Environment";
        const string PChar = "Assets/Prefabs/Characters";

        [MenuItem("Knockout King/Rebuild Everything")]
        public static void Apply()
        {
            ApplyPlayerSettings();
            AssetDatabase.Refresh();
            var mats = BuildMaterials();
            BuildObstaclePrefabs(mats);
            BuildEnvironmentPrefabs(mats);
            BuildFighterPrefabs(mats);
            BuildAudioBank();
            BuildArenaScene(mats);
            AssetDatabase.SaveAssets();
            Debug.Log("[KK] Setup complete.");
        }

        public static void ApplyBatch()
        {
            try { Apply(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        // ---------------------------------------------------------------- settings
        static void ApplyPlayerSettings()
        {
            PlayerSettings.companyName = "BANIANTREEE";
            PlayerSettings.productName = "Knockout King";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.baniantreee.knockoutking");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.forceInternetPermission = true; // online play (Photon Fusion)
            PlayerSettings.runInBackground = true;                 // keep the host ticking if its screen dims
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.bundleVersion = "0.1.0";
            PlayerSettings.Android.bundleVersionCode = 1;
            EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;
        }

        // ---------------------------------------------------------------- materials
        public class Mats
        {
            public Material Palette, Sea, Star, Smoke, Spark;
            public Material[] Fighters;
        }

        static readonly (string name, Color col)[] FighterColours =
        {
            ("Blue", Hex("3FA9F5")), ("Red", Hex("E8453C")), ("Green", Hex("5DBB46")),
            ("Yellow", Hex("F7C531")), ("Purple", Hex("8E5BD9")), ("Pink", Hex("F27BB0")),
        };

        static Mats BuildMaterials()
        {
            Directory.CreateDirectory(Mat); Directory.CreateDirectory(Vfx);
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var m = new Mats();
            var palTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/KK_Palette.png");
            m.Palette = LitMat("KK_Palette", lit, Color.white, palTex, 0.15f);
            m.Sea = LitMat("KK_Sea", lit, Hex("3FD6D0"), null, 0.85f);
            m.Fighters = FighterColours.Select(c => LitMat("KK_Fighter_" + c.name, lit, c.col, null, 0.35f)).ToArray();

            var dot = MakeTexture("KK_SoftDot", (u, v) => Mathf.Clamp01(1 - Mathf.Sqrt(u * u + v * v)) );
            var star = MakeTexture("KK_Star", StarShape);
            // Prefer Kenney Particle Pack textures when downloaded (CC0)
            var kStar = FindKenneyParticle("star_06") ?? star;
            var kSmoke = FindKenneyParticle("smoke_07") ?? dot;
            var kSpark = FindKenneyParticle("circle_05") ?? dot;
            m.Star = ParticleMat("KK_VFX_Star", kStar, true);
            m.Smoke = ParticleMat("KK_VFX_Smoke", kSmoke, false);
            m.Spark = ParticleMat("KK_VFX_Spark", kSpark, true);
            return m;
        }

        static Texture2D FindKenneyParticle(string prefix)
        {
            var guid = AssetDatabase.FindAssets(prefix + " t:Texture2D", new[] { "Assets/Art/VFX" }).FirstOrDefault();
            return guid == null ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GUIDToAssetPath(guid));
        }

        static Material LitMat(string name, Shader shader, Color c, Texture tex, float smooth)
        {
            string path = $"{Mat}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); }
            mat.shader = shader;
            mat.SetColor("_BaseColor", c);
            mat.SetTexture("_BaseMap", tex);
            mat.SetFloat("_Smoothness", smooth);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material ParticleMat(string name, Texture tex, bool additive)
        {
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            string path = $"{Mat}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); }
            mat.shader = shader;
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Surface", 1); // transparent
            mat.SetFloat("_Blend", additive ? 2 : 0); // 2 = additive, 0 = alpha
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            mat.SetFloat("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.SetOverrideTag("RenderType", "Transparent");
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static float StarShape(float u, float v)
        {
            float a = Mathf.Atan2(v, u), r = Mathf.Sqrt(u * u + v * v);
            float edge = 0.55f + 0.35f * Mathf.Cos(5 * a);
            return Mathf.Clamp01((edge - r) * 12f);
        }

        static Texture2D MakeTexture(string name, Func<float, float, float> alpha)
        {
            string path = $"{Vfx}/{name}.png";
            if (!File.Exists(path))
            {
                const int n = 128;
                var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float u = (x + 0.5f) / n * 2 - 1, v = (y + 0.5f) / n * 2 - 1;
                        t.SetPixel(x, y, new Color(1, 1, 1, alpha(u, v)));
                    }
                File.WriteAllBytes(path, t.EncodeToPNG());
                Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(path);
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ---------------------------------------------------------------- prefabs
        static GameObject StartFromModel(string fbx, Material palette)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            if (model == null) throw new FileNotFoundException("Missing model " + fbx);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
            {
                r.sharedMaterial = palette;
                r.shadowCastingMode = ShadowCastingMode.On;
            }
            return go;
        }

        static GameObject Save(GameObject go, string folder, string name)
        {
            Directory.CreateDirectory(folder);
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{folder}/{name}.prefab");
            Object.DestroyImmediate(go);
            return prefab;
        }

        static Transform Find(GameObject root, string name) =>
            root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name)
            ?? throw new Exception($"{root.name}: child '{name}' not found");

        static T Add<T>(GameObject go) where T : Component { var c = go.GetComponent<T>(); return c != null ? c : go.AddComponent<T>(); }

        static void Kinematic(GameObject go) { var rb = Add<Rigidbody>(go); rb.isKinematic = true; rb.useGravity = false; rb.interpolation = RigidbodyInterpolation.None; }

        static GameObject Child(Transform parent, string name, Vector3 localPos)
        {
            var c = new GameObject(name); c.transform.SetParent(parent, false); c.transform.localPosition = localPos; return c;
        }

        static void BuildObstaclePrefabs(Mats m)
        {
            // Swinging hammer: frame is solid, head is a sweeping knockback trigger.
            {
                var go = StartFromModel($"{Obst}/KK_SwingHammer.fbx", m.Palette);
                Add<MeshCollider>(Find(go, "Frame").gameObject);
                var swing = Find(go, "Swing");
                Kinematic(swing.gameObject);
                var hit = Child(swing, "HeadHit", new Vector3(0, -4.2f, 0));
                var box = hit.AddComponent<BoxCollider>(); box.size = new Vector3(1.6f, 1.6f, 3.3f);
                var kz = hit.AddComponent<KnockbackZone>(); kz.Mode = KnockMode.Sweep; kz.Force = 18; kz.Lift = 7;
                var p = go.AddComponent<Pendulum>(); p.Part = swing; p.LocalAxis = Vector3.forward; p.Amplitude = 30; p.Frequency = 0.5f; // sideways, clears the posts
                Save(go, PProps, "PF_SwingHammer");
            }
            // Spinner
            {
                var go = StartFromModel($"{Obst}/KK_Spinner.fbx", m.Palette);
                var cap = Add<CapsuleCollider>(Find(go, "Base").gameObject); cap.radius = 0.65f; cap.height = 1.3f; cap.center = new Vector3(0, 0.65f, 0);
                var arm = Find(go, "Arm");
                Kinematic(arm.gameObject);
                var box = arm.gameObject.AddComponent<BoxCollider>(); box.size = new Vector3(8.8f, 0.6f, 0.6f);
                var kz = arm.gameObject.AddComponent<KnockbackZone>(); kz.Mode = KnockMode.Sweep; kz.Force = 15; kz.Lift = 6;
                var r = go.AddComponent<Rotator>(); r.Part = arm; r.DegreesPerSecond = 100;
                Save(go, PProps, "PF_Spinner");
            }
            // Rotating disc (rideable)
            {
                var go = StartFromModel($"{Obst}/KK_RotatingDisc.fbx", m.Palette);
                var disc = Find(go, "Disc");
                Kinematic(disc.gameObject);
                var mc = Add<MeshCollider>(disc.gameObject); mc.convex = true;
                var r = go.AddComponent<Rotator>(); r.Part = disc; r.DegreesPerSecond = 35;
                Save(go, PProps, "PF_RotatingDisc");
            }
            // Bumper
            {
                var go = StartFromModel($"{Obst}/KK_Bumper.fbx", m.Palette);
                var body = Find(go, "Bumper");
                var cap = Add<CapsuleCollider>(body.gameObject); cap.radius = 0.6f; cap.height = 1.8f; cap.center = new Vector3(0, 0.9f, 0);
                var hit = Child(go.transform, "Hit", Vector3.zero);
                Kinematic(hit);
                var hc = hit.AddComponent<CapsuleCollider>(); hc.radius = 1.0f; hc.height = 2f; hc.center = new Vector3(0, 1f, 0);
                var kz = hit.AddComponent<KnockbackZone>(); kz.Mode = KnockMode.Radial; kz.Force = 20; kz.Lift = 5; kz.Cooldown = 0.4f;
                go.AddComponent<BumperBounce>().Visual = body;
                Save(go, PProps, "PF_Bumper");
            }
            // Bounce pad
            {
                var go = StartFromModel($"{Obst}/KK_BouncePad.fbx", m.Palette);
                var cyl = Add<CapsuleCollider>(Find(go, "Base").gameObject); cyl.radius = 1.1f; cyl.height = 0.6f; cyl.center = new Vector3(0, 0.3f, 0);
                var trig = Child(go.transform, "Trigger", new Vector3(0, 1.0f, 0));
                Kinematic(trig);
                var tb = trig.AddComponent<BoxCollider>(); tb.isTrigger = true; tb.size = new Vector3(1.8f, 0.5f, 1.8f);
                var bp = go.AddComponent<BouncePad>(); bp.Pad = Find(go, "Pad"); bp.LaunchSpeed = 18;
                // forward the trigger to the BouncePad on the root
                trig.AddComponent<TriggerRelay>().Target = go;
                Save(go, PProps, "PF_BouncePad");
            }
            // Falling tile
            {
                var go = StartFromModel($"{Obst}/KK_FallingTile.fbx", m.Palette);
                var solid = go.AddComponent<BoxCollider>(); solid.size = new Vector3(2f, 0.6f, 2f); solid.center = new Vector3(0, -0.3f, 0);
                var trig = Child(go.transform, "StandTrigger", new Vector3(0, 0.3f, 0));
                Kinematic(trig);
                var tb = trig.AddComponent<BoxCollider>(); tb.isTrigger = true; tb.size = new Vector3(1.8f, 0.5f, 1.8f);
                go.AddComponent<FallingTile>();
                trig.AddComponent<TriggerRelay>().Target = go;
                Save(go, PProps, "PF_FallingTile");
            }
        }

        static void BuildEnvironmentPrefabs(Mats m)
        {
            foreach (var n in new[] { "Island_Large", "Island_Small" })
            {
                var go = StartFromModel($"{Env}/KK_{n}.fbx", m.Palette);
                Add<MeshCollider>(Find(go, "Island").gameObject);
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI | StaticEditorFlags.OccluderStatic);
                foreach (Transform t in go.GetComponentsInChildren<Transform>()) GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI);
                Save(go, PEnv, "PF_" + n);
            }
            {
                var go = StartFromModel($"{Env}/KK_Bridge.fbx", m.Palette);
                var b = Find(go, "Bridge").gameObject;
                var box = b.AddComponent<BoxCollider>(); box.size = new Vector3(2.5f, 0.25f, 8f); box.center = new Vector3(0, -0.12f, 0);
                foreach (Transform t in go.GetComponentsInChildren<Transform>()) GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI);
                Save(go, PEnv, "PF_Bridge");
            }
        }

        /// <summary>
        /// Fighters: Kenney Mini Characters (animated) under Visual plus a team-colour ring; falls back to
        /// placeholder "beans" (capsule body, gloves, eyes) when the pack is not imported.
        /// </summary>
        // Kenney Mini Characters, one per colour (Blue is the local player)
        static readonly string[] FighterModels =
            { "character-male-a", "character-female-b", "character-robot", "character-male-e", "character-alien", "character-female-d" };

        static void BuildFighterPrefabs(Mats m)
        {
            var white = LitMat("KK_White", Shader.Find("Universal Render Pipeline/Lit"), Hex("F4F1EA"), null, 0.3f);
            var ink = LitMat("KK_Ink", Shader.Find("Universal Render Pipeline/Lit"), Hex("2B2B2B"), null, 0.6f);
            var controller = KenneyCharacters.Available ? KenneyCharacters.BuildController() : null;
            for (int i = 0; i < FighterColours.Length; i++)
            {
                var root = new GameObject("PF_Fighter_" + FighterColours[i].name);
                var cc = root.AddComponent<CharacterController>();
                cc.height = 1.7f; cc.radius = 0.45f; cc.center = new Vector3(0, 0.87f, 0); cc.stepOffset = 0.35f; cc.slopeLimit = 50; cc.skinWidth = 0.05f;
                var f = root.AddComponent<Fighter>();
                f.TeamColour = FighterColours[i].col;
                f.JumpHeight = 2.0f;

                var visual = new GameObject("Visual"); visual.transform.SetParent(root.transform, false);
                if (controller != null && KenneyCharacters.Attach(FighterModels[i], visual.transform, controller) != null)
                {
                    // team-colour ring at the feet so every fighter reads at a glance
                    var ring = Prim(PrimitiveType.Cylinder, root.transform, "TeamRing", new Vector3(0, 0.03f, 0), new Vector3(1.15f, 0.012f, 1.15f), m.Fighters[i]);
                    ring.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                }
                else
                {
                    Prim(PrimitiveType.Capsule, visual.transform, "Body", new Vector3(0, 0.85f, 0), new Vector3(0.9f, 0.8f, 0.9f), m.Fighters[i]);
                    Prim(PrimitiveType.Sphere, visual.transform, "GloveL", new Vector3(-0.5f, 0.85f, 0.25f), Vector3.one * 0.32f, white);
                    Prim(PrimitiveType.Sphere, visual.transform, "GloveR", new Vector3(0.5f, 0.85f, 0.25f), Vector3.one * 0.32f, white);
                    Prim(PrimitiveType.Sphere, visual.transform, "EyeL", new Vector3(-0.15f, 1.3f, 0.38f), new Vector3(0.17f, 0.22f, 0.1f), white);
                    Prim(PrimitiveType.Sphere, visual.transform, "EyeR", new Vector3(0.15f, 1.3f, 0.38f), new Vector3(0.17f, 0.22f, 0.1f), white);
                    Prim(PrimitiveType.Sphere, visual.transform, "PupilL", new Vector3(-0.15f, 1.3f, 0.43f), new Vector3(0.08f, 0.11f, 0.05f), ink);
                    Prim(PrimitiveType.Sphere, visual.transform, "PupilR", new Vector3(0.15f, 1.3f, 0.43f), new Vector3(0.08f, 0.11f, 0.05f), ink);
                }

                var anim = root.AddComponent<FighterAnimator>(); anim.Fighter = f; anim.VisualRoot = visual.transform;
                root.AddComponent<Fusion.NetworkObject>();
                root.AddComponent<Fusion.NetworkCharacterController>();
                var nf = root.AddComponent<NetworkFighter>(); nf.Visual = visual.transform;
                var ringT = root.transform.Find("TeamRing"); if (ringT != null) nf.TeamRing = ringT.gameObject;
                Save(root, PChar, root.name);
            }
        }

        static GameObject Prim(PrimitiveType t, Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var g = GameObject.CreatePrimitive(t);
            g.name = name;
            Object.DestroyImmediate(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false); g.transform.localPosition = pos; g.transform.localScale = scale;
            g.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return g;
        }

        // ---------------------------------------------------------------- scene
        static GameObject Place(string prefabPath, Transform parent, Vector3 pos, float yaw = 0, float scale = 1)
        {
            var p = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(p, parent);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            go.transform.localScale = Vector3.one * scale;
            return go;
        }

        static void BuildArenaScene(Mats m)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ArenaScene));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, ArenaScene); // save the empty scene first so Fusion can bake network objects on later saves

            // lighting: warm sun, bright sky ambient, light fog for depth
            var sun = Object.FindAnyObjectByType<Light>();
            sun.transform.rotation = Quaternion.Euler(48, -35, 0);
            sun.color = Hex("FFF1D6"); sun.intensity = 1.25f; sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.55f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Hex("BFE3FF"); RenderSettings.ambientEquatorColor = Hex("CDEBD9"); RenderSettings.ambientGroundColor = Hex("6F8FA0");
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = Hex("CFEAFF");
            RenderSettings.fogStartDistance = 55; RenderSettings.fogEndDistance = 150;

            var cam = Camera.main;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Hex("A9DBFF");
            cam.fieldOfView = 50; cam.farClipPlane = 220;
            var follow = cam.gameObject.AddComponent<FollowCamera>();
            follow.SnapTo(Vector3.zero);

            var env = new GameObject("Environment").transform;
            var props = new GameObject("Obstacles").transform;

            // central island + spinner + bumpers
            Place($"{PEnv}/PF_Island_Large.prefab", env, Vector3.zero);
            Place($"{PProps}/PF_Spinner.prefab", props, Vector3.zero);
            Place($"{PProps}/PF_Bumper.prefab", props, new Vector3(2.92f, 0, 4.78f));   // r 5.6 at 58.6°: clear of spawns, trees and the spinner tip (r 4.5)
            Place($"{PProps}/PF_Bumper.prefab", props, new Vector3(-2.92f, 0, -4.78f));

            // north: bridge with a hammer swinging across it, then a small island with a bounce pad
            Place($"{PEnv}/PF_Bridge.prefab", env, new Vector3(0, 0, 12.5f));
            Place($"{PProps}/PF_SwingHammer.prefab", props, new Vector3(0, 0, 12.5f)); // posts beside the bridge
            Place($"{PEnv}/PF_Island_Small.prefab", env, new Vector3(0, 0, 20.5f));
            Place($"{PProps}/PF_BouncePad.prefab", props, new Vector3(0, 0, 21.5f));

            // east: bridge + small island with a hammer
            Place($"{PEnv}/PF_Bridge.prefab", env, new Vector3(12.5f, 0, 0), 90);
            Place($"{PEnv}/PF_Island_Small.prefab", env, new Vector3(20.5f, 0, 0));
            Place($"{PProps}/PF_Bumper.prefab", props, new Vector3(21.5f, 0, 1.5f));

            // south: bridge onto a rotating disc
            Place($"{PEnv}/PF_Bridge.prefab", env, new Vector3(0, 0, -12f));
            Place($"{PProps}/PF_RotatingDisc.prefab", props, new Vector3(0, 0, -18.6f));

            // west: falling-tile path to a small island
            for (int i = 0; i < 4; i++) Place($"{PProps}/PF_FallingTile.prefab", props, new Vector3(-9.9f - i * 2.05f, 0, 0));
            Place($"{PEnv}/PF_Island_Small.prefab", env, new Vector3(-21.3f, 0, 0));
            Place($"{PProps}/PF_SwingHammer.prefab", props, new Vector3(-21.3f, 0, 0));

            // distant decorative islands (no colliders)
            var deco = new GameObject("Backdrop").transform;
            var rnd = new System.Random(7);
            for (int i = 0; i < 9; i++)
            {
                float a = i / 9f * Mathf.PI * 2 + 0.2f, r = 48 + (float)rnd.NextDouble() * 22;
                var d = Place($"{PEnv}/PF_Island_Small.prefab", deco, new Vector3(Mathf.Cos(a) * r, -6 + (float)rnd.NextDouble() * 10, Mathf.Sin(a) * r), (float)rnd.NextDouble() * 360, 0.6f + (float)rnd.NextDouble() * 0.9f);
                foreach (var c in d.GetComponentsInChildren<Collider>()) c.enabled = false;
            }
            KenneyDecor.Place(env, deco);

            // sea far below
            var sea = GameObject.CreatePrimitive(PrimitiveType.Plane);
            sea.name = "Sea"; sea.transform.position = new Vector3(0, -16, 0); sea.transform.localScale = new Vector3(40, 1, 40);
            Object.DestroyImmediate(sea.GetComponent<Collider>());
            sea.GetComponent<MeshRenderer>().sharedMaterial = m.Sea;
            sea.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            // spawns
            var spawnRoot = new GameObject("SpawnPoints").transform;
            var spawns = new Transform[8];
            for (int i = 0; i < 6; i++)
            {
                float a = (i / 6f) * Mathf.PI * 2 + 0.5f;
                spawns[i] = Child(spawnRoot, "Spawn" + i, new Vector3(Mathf.Cos(a) * 6.8f, 0.1f, Mathf.Sin(a) * 6.8f)).transform;
            }
            spawns[6] = Child(spawnRoot, "Spawn6", new Vector3(20.5f, 0.1f, -1.5f)).transform;
            spawns[7] = Child(spawnRoot, "Spawn7", new Vector3(-1.5f, 0.1f, 19.5f)).transform;

            // systems
            var sys = new GameObject("Systems");
            sys.AddComponent<Fusion.NetworkObject>();
            var match = sys.AddComponent<MatchManager>();
            match.SpawnPoints = spawns;
            match.PlayerPrefab = AssetDatabase.LoadAssetAtPath<NetworkFighter>($"{PChar}/PF_Fighter_Blue.prefab");
            match.BotPrefabs = FighterColours.Skip(1).Select(c => AssetDatabase.LoadAssetAtPath<NetworkFighter>($"{PChar}/PF_Fighter_{c.name}.prefab")).ToArray();
            match.KillHeight = -12; match.ArenaCentre = Vector3.zero;
            sys.AddComponent<ArenaSync>();
            var vfx = sys.AddComponent<VfxLibrary>(); vfx.StarMaterial = m.Star; vfx.SmokeMaterial = m.Smoke; vfx.SparkMaterial = m.Spark;
            sys.AddComponent<Hud>();

            EditorSceneManager.SaveScene(scene, ArenaScene);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene); // second save: Fusion bakes scene network objects once the scene has a path
            BuildMenuScene();
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(MenuScene, true), new EditorBuildSettingsScene(ArenaScene, true) };
            Fusion.Editor.NetworkProjectConfigUtilities.RebuildPrefabTable();
        }

        public const string MenuScene = "Assets/Scenes/Menu.unity";

        /// <summary>Resources/KK_AudioBank: every clip from Assets/Audio (made by Audio/generate_audio.py).</summary>
        static void BuildAudioBank()
        {
            const string path = "Assets/Resources/KK_AudioBank.asset";
            Directory.CreateDirectory("Assets/Resources");
            var bank = AssetDatabase.LoadAssetAtPath<KnockoutKing.Audio.AudioBank>(path);
            if (bank == null) { bank = ScriptableObject.CreateInstance<KnockoutKing.Audio.AudioBank>(); AssetDatabase.CreateAsset(bank, path); }
            AudioClip C(string n) => AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/Audio/{n}.wav");
            bank.PunchSwing = C("SFX/KK_PunchSwing");
            bank.Hits = new[] { C("SFX/KK_Hit1"), C("SFX/KK_Hit2"), C("SFX/KK_Hit3") };
            bank.Whoosh = C("SFX/KK_Whoosh"); bank.Jump = C("SFX/KK_Jump"); bank.Land = C("SFX/KK_Land");
            bank.BouncePad = C("SFX/KK_BouncePad"); bank.Bumper = C("SFX/KK_Bumper"); bank.KnockedOut = C("SFX/KK_KnockedOut");
            bank.Count = C("SFX/KK_Count"); bank.Go = C("SFX/KK_Go"); bank.Victory = C("SFX/KK_Victory");
            bank.Defeat = C("SFX/KK_Defeat"); bank.Click = C("SFX/KK_Click");
            bank.MenuMusic = C("Music/KK_Menu"); bank.BattleMusic = C("Music/KK_Battle");
            int missing = new Object[] { bank.PunchSwing, bank.Whoosh, bank.Jump, bank.Land, bank.BouncePad, bank.Bumper, bank.KnockedOut,
                bank.Count, bank.Go, bank.Victory, bank.Defeat, bank.Click, bank.MenuMusic, bank.BattleMusic }.Concat(bank.Hits).Count(o => o == null);
            if (missing > 0) Debug.LogWarning($"[KK] Audio bank: {missing} clip(s) missing — run Audio/generate_audio.py");
            EditorUtility.SetDirty(bank);
        }

        /// <summary>Title screen: sky-coloured camera + MenuUI (Quick Play / Play vs Bots), built at runtime.</summary>
        static void BuildMenuScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var cam = Camera.main;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Hex("7CC8F6");
            new GameObject("Menu").AddComponent<MenuUI>();
            EditorSceneManager.SaveScene(scene, MenuScene);
        }

        public static Color Hex(string h)
        {
            ColorUtility.TryParseHtmlString("#" + h, out var c);
            return c;
        }
    }
}
