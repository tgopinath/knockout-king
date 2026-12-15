using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace KnockoutKing.EditorTools
{
    /// <summary>
    /// Dresses the arena with Kenney (CC0) props from Assets/Art/ThirdParty/Kenney:
    /// Nature Kit trees/bushes/rocks/flowers, Platformer Kit flags, Mini Arena banners at the bridge heads.
    /// Trees and banners get small colliders; ground clutter has none. Nothing is placed on a bridge line,
    /// a spawn point or an obstacle's sweep. Without the packs the arena still builds, just bare.
    /// </summary>
    public static class KenneyDecor
    {
        public const string Root = "Assets/Art/ThirdParty/Kenney";

        public static GameObject Find(string fileName)
        {
            var guid = AssetDatabase.FindAssets(fileName + " t:Model", new[] { Root })
                .FirstOrDefault(g => System.IO.Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(g)) == fileName);
            return guid == null ? null : AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
        }

        static GameObject Put(string model, Transform parent, Vector3 pos, float yaw, float scale, bool shadows = true)
        {
            var src = Find(model);
            if (src == null) { Debug.LogWarning("[KK] Kenney model missing: " + model); return null; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(src, parent);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            go.transform.localScale = Vector3.one * scale;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
                r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            foreach (var t in go.GetComponentsInChildren<Transform>())
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);
            return go;
        }

        static void Solid(GameObject go, float radius, float height)
        {
            if (go == null) return;
            var c = go.AddComponent<CapsuleCollider>();
            float s = go.transform.localScale.x;
            c.radius = radius / s; c.height = height / s; c.center = new Vector3(0, height * 0.5f / s, 0);
        }

        static Vector3 Polar(Vector3 centre, float deg, float r) =>
            centre + new Vector3(Mathf.Cos(deg * Mathf.Deg2Rad) * r, 0, Mathf.Sin(deg * Mathf.Deg2Rad) * r);

        public static void Place(Transform env, Transform backdrop)
        {
            if (!AssetDatabase.IsValidFolder(Root)) { Debug.Log("[KK] Kenney packs not imported yet: arena built without decor."); return; }
            var decor = new GameObject("Decor").transform;
            decor.SetParent(env, false);
            var rnd = new System.Random(11);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);

            // Central island (r = 9). Bridges leave at 0/90/180/270 deg, spawns sit every 60 deg from 28.6, bumpers at 39/219.
            // Trees go at the rim halfway between spawns, away from bridges and out of the bumpers' bounce lines.
            string[] trees = { "tree_oak", "tree_pineRoundA", "tree_default", "tree_fat" };
            float[] treeAngles = { 58.6f, 118.6f, 238.6f, 298.6f };
            for (int i = 0; i < 4; i++)
            {
                float a = treeAngles[i];
                Solid(Put(trees[i], decor, Polar(Vector3.zero, a, 7.9f), R(0, 360), 3.2f), 0.55f, 3.5f);
                Put("plant_bushLarge", decor, Polar(Vector3.zero, a + 9, 8.1f), R(0, 360), 3.2f);
                Put("rock_largeA", decor, Polar(Vector3.zero, a - 10, 8.2f), R(0, 360), 1.6f);
            }
            // flowers and grass tufts around the rim, clear of the bridge mouths
            string[] small = { "flower_redA", "flower_yellowA", "flower_purpleA", "grass_large", "mushroom_redGroup" };
            for (int i = 0; i < 28; i++)
            {
                float a = R(0, 360);
                float off = Mathf.Abs(Mathf.DeltaAngle(a, Mathf.Round(a / 90) * 90));
                if (off < 16) continue;
                Put(small[i % small.Length], decor, Polar(Vector3.zero, a, R(7.4f, 8.5f)), R(0, 360), R(2.2f, 3f), false);
            }
            // Mini Arena banners either side of each bridge head
            for (int i = 0; i < 4; i++)
            {
                float a = i * 90;
                foreach (var side in new[] { -13f, 13f })
                {
                    var b = Put("banner", decor, Polar(Vector3.zero, a + side, 8.5f), 90 - a, 1.8f);
                    Solid(b, 0.3f, 1.8f);
                }
            }

            // Small islands (r = 4.5): a tree on the far side, flags on the flanks, clutter.
            void Small(Vector3 c, float outward, string tree)
            {
                Solid(Put(tree, decor, Polar(c, outward + 35, 3.4f), R(0, 360), 2.6f), 0.45f, 3f);
                Put("flag", decor, Polar(c, outward - 40, 3.6f), -outward, 2.4f);
                Put("plant_bush", decor, Polar(c, outward + 70, 3.7f), R(0, 360), 3f);
                Put("flower_yellowA", decor, Polar(c, outward - 75, 3.8f), R(0, 360), 2.4f, false);
                Put("grass_large", decor, Polar(c, outward + 110, 3.6f), R(0, 360), 2.4f, false);
            }
            Small(new Vector3(0, 0, 20.5f), 90, "tree_pineRoundA");   // north (bounce pad at its middle)
            Small(new Vector3(20.5f, 0, 0), 0, "tree_oak");           // east
            Small(new Vector3(-21.3f, 0, 0), 180, "tree_default");    // west (hammer sweeps along x: decor sits on the diagonals)

            // Backdrop islands: a tree or two each, no colliders
            if (backdrop != null)
                foreach (Transform island in backdrop)
                {
                    var t = Put(trees[rnd.Next(trees.Length)], island, island.position, R(0, 360), 3f);
                    if (t != null) t.transform.localPosition = new Vector3(R(-1.5f, 1.5f), 0, R(-1.5f, 1.5f));
                    if (rnd.NextDouble() > 0.4)
                    {
                        var t2 = Put(trees[rnd.Next(trees.Length)], island, island.position, R(0, 360), 2.4f);
                        if (t2 != null) t2.transform.localPosition = new Vector3(R(-2.5f, 2.5f), 0, R(-2.5f, 2.5f));
                    }
                }
        }
    }
}
