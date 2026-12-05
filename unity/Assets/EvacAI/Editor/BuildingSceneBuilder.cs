#if UNITY_EDITOR
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using EvacAI.M1Simulation;

namespace EvacAI.EditorTools
{
    public static class BuildingSceneBuilder
    {
        const string MatDir = "Assets/EvacAI/Materials";
        const string ScenePath = "Assets/EvacAI/Scenes/Building_SingleFloor.unity";
        const string ExitPrefabPath = "Assets/EvacAI/Prefabs/Exit.prefab";

        const float W = 30f, D = 20f, WallH = 3f, T = 0.2f, DoorH = 2.5f, ExitW = 2.4f;

        [MenuItem("EvacAI/EV-12/Build Single-Floor Building")]
        public static void Build()
        {
            if (TMP_Settings.instance == null)
            {
                Debug.LogError("Import TMP Essentials first: Window > TextMeshPro > Import TMP Essential Resources.");
                return;
            }

            var floorMat = Mat("M_Floor", new Color(0.55f, 0.55f, 0.58f));
            var wallMat  = Mat("M_Wall", new Color(0.88f, 0.88f, 0.85f));
            var doorMat  = Mat("M_ClosedDoor", new Color(0.45f, 0.20f, 0.12f));
            var signMat  = Mat("M_ExitSign", new Color(0.0f, 0.65f, 0.25f), true);

            var exitPrefab = CreateExitPrefab(signMat);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var building = new GameObject("Building");
            var controller = building.AddComponent<BuildingController>();

            var geo = Child(building.transform, "Static_Geometry");
            var exitsRoot = Child(building.transform, "Exits");
            var doors = Child(building.transform, "ClosedDoors");
            var slotsRoot = Child(building.transform, "ObstacleSlots");

            Cube(geo.transform, "Floor", new Vector3(W / 2, -0.1f, D / 2), new Vector3(W, 0.2f, D), floorMat);

            var walls = Child(geo.transform, "Walls_Perimeter");
            Run(walls.transform, "South", true, 0f, 0f, W, 6f, ExitW, wallMat);   // EXIT-C
            Run(walls.transform, "North", true, D, 0f, W, 24f, ExitW, wallMat);   // EXIT-B
            Run(walls.transform, "West", false, 0f, 0f, D, 10f, ExitW, wallMat);  // EXIT-A
            Run(walls.transform, "East", false, W, 0f, D, 0f, 0f, wallMat);

            var room = Child(geo.transform, "Walls_StartRoom");
            Run(room.transform, "North", true, 13f, 10f, 20f, 15f, 1.6f, wallMat);
            Run(room.transform, "South", true, 7f, 10f, 20f, 15f, 1.6f, wallMat);
            Run(room.transform, "West", false, 10f, 7f, 13f, 0f, 0f, wallMat);
            Run(room.transform, "East", false, 20f, 7f, 13f, 10f, 1.6f, wallMat);

            Cube(doors.transform, "Door_Closed_East", new Vector3(20f, DoorH / 2, 10f), new Vector3(T, DoorH, 1.6f), doorMat);

            var start = new GameObject("StartPoint");
            start.transform.SetParent(building.transform, false);
            start.transform.position = new Vector3(15f, 0f, 10f);

            var slots = new List<Transform>();
            Vector3[] slotPos = { new Vector3(15, 0, 16.5f), new Vector3(15, 0, 3.5f), new Vector3(4, 0, 15), new Vector3(4, 0, 5) };
            for (int i = 0; i < slotPos.Length; i++)
            {
                var s = new GameObject($"ObstacleSlot_{i + 1:00}");
                s.transform.SetParent(slotsRoot.transform, false);
                s.transform.position = slotPos[i];
                slots.Add(s.transform);
            }

            var a = PlaceExit(exitPrefab, exitsRoot.transform, "EXIT-A", "West Exit", new Vector3(0, 0, 10), Vector3.left);
            var b = PlaceExit(exitPrefab, exitsRoot.transform, "EXIT-B", "North Exit", new Vector3(24, 0, 20), Vector3.forward);
            var c = PlaceExit(exitPrefab, exitsRoot.transform, "EXIT-C", "South Exit", new Vector3(6, 0, 0), Vector3.back);

            controller.Configure(1, new[] { a, b, c }, start.transform, slots);

            if (Camera.main != null) Camera.main.transform.position = new Vector3(15f, 1.6f, 10f);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = building;
            var r = controller.Validate();
            Debug.Log(r.IsValid ? "EV-12 building built and VALID." : "EV-12 built but INVALID:\n" + string.Join("\n", r.Errors));
        }

        static BuildingExit PlaceExit(GameObject prefab, Transform parent, string id, string label, Vector3 pos, Vector3 outward)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = "Exit_" + id;
            go.transform.position = pos;
            go.transform.rotation = Quaternion.LookRotation(outward, Vector3.up);
            var e = go.GetComponent<BuildingExit>();
            e.SetIdentity(id, label);
            go.GetComponentInChildren<TMP_Text>().text = "EXIT " + id.Replace("EXIT-", "");
            return e;
        }

        static GameObject CreateExitPrefab(Material signMat)
        {
            var root = new GameObject("Exit");
            var exit = root.AddComponent<BuildingExit>();

            var trig = new GameObject("ExitTrigger");
            trig.transform.SetParent(root.transform, false);
            trig.transform.localPosition = new Vector3(0, DoorH / 2f, 0);
            var box = trig.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(ExitW, DoorH, 1.2f);

            var sign = new GameObject("ExitSign");
            sign.transform.SetParent(root.transform, false);
            sign.transform.localPosition = new Vector3(0, 2.75f, -0.13f);
            var panel = Cube(sign.transform, "Panel", Vector3.zero, new Vector3(1.4f, 0.4f, 0.05f), signMat, false);
            Object.DestroyImmediate(panel.GetComponent<Collider>());

            var textGo = new GameObject("Text");
            textGo.transform.SetParent(sign.transform, false);
            var tmp = textGo.AddComponent<TextMeshPro>();
            textGo.transform.localPosition = new Vector3(0, 0, -0.03f);
            tmp.text = "EXIT";
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = Color.white;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 1f; tmp.fontSizeMax = 4f;
            tmp.rectTransform.sizeDelta = new Vector2(1.3f, 0.35f);

            exit.Configure("", "", sign, box);
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, ExitPrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        static void Run(Transform parent, string name, bool alongX, float fixedC, float min, float max, float gapC, float gapW, Material m)
        {
            if (gapW <= 0f) { Seg(parent, name, alongX, fixedC, min, max, m); return; }
            Seg(parent, name + "_1", alongX, fixedC, min, gapC - gapW / 2f, m);
            Seg(parent, name + "_2", alongX, fixedC, gapC + gapW / 2f, max, m);
            float h = WallH - DoorH;
            Vector3 pos = alongX ? new Vector3(gapC, DoorH + h / 2f, fixedC) : new Vector3(fixedC, DoorH + h / 2f, gapC);
            Vector3 scl = alongX ? new Vector3(gapW, h, T) : new Vector3(T, h, gapW);
            Cube(parent, name + "_Lintel", pos, scl, m);
        }

        static void Seg(Transform parent, string name, bool alongX, float fixedC, float a, float b, Material m)
        {
            float len = b - a, mid = (a + b) / 2f;
            if (len <= 0.001f) return;
            Vector3 pos = alongX ? new Vector3(mid, WallH / 2f, fixedC) : new Vector3(fixedC, WallH / 2f, mid);
            Vector3 scl = alongX ? new Vector3(len, WallH, T) : new Vector3(T, WallH, len);
            Cube(parent, name, pos, scl, m);
        }

        static GameObject Cube(Transform parent, string name, Vector3 localPos, Vector3 scale, Material m, bool isStatic = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = m;
            go.isStatic = isStatic;
            return go;
        }

        static GameObject Child(Transform parent, string name)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            return g;
        }

        static Material Mat(string name, Color c, bool emissive = false)
        {
            string path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                var shader = Shader.Find(GraphicsSettings.currentRenderPipeline == null ? "Standard" : "Universal Render Pipeline/Lit");
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.color = c;
            if (emissive)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", new Color(c.r * 1.5f, c.g * 1.5f, c.b * 1.5f));
            }
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
#endif
