using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.PostProcessing;
using UnityEngine.SceneManagement;

namespace City.Building
{
    // Builds the "Controlled City" chapter scene (Scenes/Levels/City.unity) from the generators: a fresh
    // scene each time, so the level is reproducible and every model, light and script reference comes
    // from this one place. Menu: Game Jam > City > Build City chapter.
    //
    // World layout (metres): the hero's lane is z = 0, walking towards +X; the camera looks from -Z.
    //   x -12..-4   end of the ventilation duct on the left building's face, 2.2 m up
    //   x  -4..17   the alley (back wall z ≈ 2.4)
    //   x  17..76   the first street: pavement z < 1.6, road z 1.6..10.5 (lanes 5.2 / 8.4), far side z 13.5+
    public static partial class CityChapterBuilder
    {
        public const string ScenePath = "Assets/_Game/Scenes/Levels/City.unity";
        private const string BankPath = CityAssets.GenDir + "/CityMeshes.asset";

        private static CityMeshBank bank;
        private static readonly Dictionary<string, (Mesh mesh, Material[] mats)> meshCache = new Dictionary<string, (Mesh, Material[])>();
        private static Transform root;
        private static int meshCounter;

        // Scene objects that later steps wire together.
        private static SideViewPlayer hero;
        private static Camera cam;
        private static readonly List<Vector3> puddles = new List<Vector3>();
        private static readonly List<Transform> checkpointMarkers = new List<Transform>();

        public const float RoadY = -0.15f;
        // The hero's pivot is the middle of his 1.8 m capsule.
        public const float HeroPivot = 0.9f;
        public const float NearLane = 5.2f;
        public const float FarLane = 8.4f;

        [MenuItem("Game Jam/City/Build City chapter")]
        public static void Build()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("Stop Play mode before building the city.");
                return;
            }
            CityAssets.ClearCache();
            CityAssets.GenerateTextures();
            CitySoundBake.BakeAll();
            meshCache.Clear();
            puddles.Clear();
            checkpointMarkers.Clear();
            meshCounter = 0;

            if (AssetDatabase.LoadAssetAtPath<Object>(BankPath) != null) AssetDatabase.DeleteAsset(BankPath);
            bank = ScriptableObject.CreateInstance<CityMeshBank>();
            AssetDatabase.CreateAsset(bank, BankPath);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            root = new GameObject("City").transform;

            Lighting();
            hero = CopyHero(scene);
            cam = BuildCamera();
            BuildGround();
            BuildVentAndAlley();
            BuildStreet();
            BuildFarSide();
            BuildSkyline();
            PatrolTruck truck = BuildTruck();
            BuildSystems(truck);
            BuildBeats(truck, builtPatrol, builtDetection, builtLevel);

            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettings();
            Debug.Log($"City chapter built: {meshCounter} meshes → {ScenePath}");
        }

        // ------------------------------------------------------------------ helpers

        public static Transform Group(string name, Transform parent = null)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent != null ? parent : root, false);
            return t;
        }

        // Turns a filled MeshKit into a renderer in the scene (mesh stored in the bank). key: reuse a mesh
        // already generated under that key (the kit is then ignored).
        public static GameObject Place(string name, Transform parent, MeshKit kit, Vector3 position, Quaternion rotation,
            bool isStatic = true, bool castShadows = true, string key = null)
        {
            (Mesh mesh, Material[] mats) entry;
            if (key == null || !meshCache.TryGetValue(key, out entry))
            {
                if (kit == null || kit.IsEmpty) return null;
                Mesh mesh = kit.ToMesh(name, out int[] used);
                mesh.name = $"{name} {meshCounter++}";
                AssetDatabase.AddObjectToAsset(mesh, bank);
                entry = (mesh, CityAssets.Materials(used));
                if (key != null) meshCache[key] = entry;
            }
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, rotation);
            go.AddComponent<MeshFilter>().sharedMesh = entry.mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = entry.mats;
            r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
            if (isStatic) GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic
                                                                     | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic);
            return go;
        }

        public static GameObject Place(string name, Transform parent, MeshKit kit, Vector3 position, float yaw = 0f, bool isStatic = true,
            bool castShadows = true, string key = null) =>
            Place(name, parent, kit, position, Quaternion.Euler(0f, yaw, 0f), isStatic, castShadows, key);

        public static MeshKit Kit() => new MeshKit((int)Mat.Count);

        public static BoxCollider Box(GameObject go, Vector3 center, Vector3 size)
        {
            var b = go.AddComponent<BoxCollider>();
            b.center = center;
            b.size = size;
            return b;
        }

        public static BoxCollider SolidBox(string name, Transform parent, Vector3 center, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            var b = go.AddComponent<BoxCollider>();
            b.size = size;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            return b;
        }

        // A flat additive card (light pool on the ground, glow around a lamp, beam slices).
        public static MeshRenderer GlowCard(string name, Transform parent, Material mat, Vector3 position, Quaternion rotation, Vector2 size,
            Color tint)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, rotation);
            var mesh = QuadMesh(size, tint);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return r;
        }

        private static readonly Dictionary<string, Mesh> quadCache = new Dictionary<string, Mesh>();

        public static Mesh QuadMesh(Vector2 size, Color tint)
        {
            string key = $"{size.x:F2}x{size.y:F2} {tint}";
            if (quadCache.TryGetValue(key, out Mesh m) && m != null) return m;
            float hx = size.x * 0.5f, hy = size.y * 0.5f;
            m = new Mesh
            {
                name = "Glow card " + key,
                vertices = new[] { new Vector3(-hx, -hy, 0), new Vector3(-hx, hy, 0), new Vector3(hx, hy, 0), new Vector3(hx, -hy, 0) },
                uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) },
                colors = new[] { tint, tint, tint, tint },
                normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back },
                triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };
            AssetDatabase.AddObjectToAsset(m, bank);
            quadCache[key] = m;
            return m;
        }

        // A soft light cone (street lamp, headlight): apex at the origin, opening along +Z.
        public static MeshRenderer GlowCone(string name, Transform parent, Material mat, Vector3 apex, Quaternion rotation, float angle, float length,
            Color tint)
        {
            const int seg = 14;
            float radius = Mathf.Tan(angle * 0.5f * Mathf.Deg2Rad) * length;
            var verts = new List<Vector3>(); var normals = new List<Vector3>(); var uvs = new List<Vector2>(); var cols = new List<Color>();
            var tris = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                Vector3 radial = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                verts.Add(radial * 0.05f); verts.Add(radial * radius + Vector3.forward * length);
                Vector3 n = (radial - Vector3.forward * (radius / length)).normalized;
                normals.Add(n); normals.Add(n);
                uvs.Add(new Vector2(0.5f, 0.99f)); uvs.Add(new Vector2(0.5f, 0f));
                cols.Add(tint); cols.Add(tint);
            }
            for (int i = 0; i < seg; i++)
            {
                int k = i * 2;
                tris.AddRange(new[] { k, k + 1, k + 2, k + 1, k + 3, k + 2 });
            }
            var mesh = new Mesh { name = name + " cone" };
            mesh.SetVertices(verts); mesh.SetNormals(normals); mesh.SetUVs(0, uvs); mesh.SetColors(cols); mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            AssetDatabase.AddObjectToAsset(mesh, bank);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(apex, rotation);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return r;
        }

        public static Light PointLight(string name, Transform parent, Vector3 position, Color color, float intensity, float range,
            LightRenderMode mode = LightRenderMode.Auto)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.renderMode = mode;
            l.shadows = LightShadows.None;
            return l;
        }

        public static Light SpotLight(string name, Transform parent, Vector3 position, Quaternion rotation, Color color, float intensity, float range,
            float angle, LightShadows shadows, LightRenderMode mode = LightRenderMode.Auto)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, rotation);
            var l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.spotAngle = angle;
            l.innerSpotAngle = angle * 0.6f;
            l.renderMode = mode;
            l.shadows = shadows;
            l.shadowStrength = 0.92f;
            l.shadowBias = 0.03f;
            l.shadowNormalBias = 0.3f;
            return l;
        }

        public static AudioSource Sound(GameObject go, AudioClip clip, float volume, float minDistance, float maxDistance, bool loop)
        {
            var s = go.AddComponent<AudioSource>();
            s.clip = clip;
            s.volume = volume;
            s.loop = loop;
            s.playOnAwake = loop;
            s.spatialBlend = 1f;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = minDistance;
            s.maxDistance = maxDistance;
            s.dopplerLevel = 0.2f;
            return s;
        }

        public static void SetRef(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            if (p == null) { Debug.LogWarning($"{target.GetType().Name}.{field} not found"); return; }
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetFloat(Object target, string field, float value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            if (p == null) { Debug.LogWarning($"{target.GetType().Name}.{field} not found"); return; }
            p.floatValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetBool(Object target, string field, bool value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            if (p == null) { Debug.LogWarning($"{target.GetType().Name}.{field} not found"); return; }
            p.boolValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetArray<T>(Object target, string field, IList<T> values) where T : Object
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            if (p == null) { Debug.LogWarning($"{target.GetType().Name}.{field} not found"); return; }
            p.arraySize = values.Count;
            for (int i = 0; i < values.Count; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ------------------------------------------------------------------ scene basics

        private static void Lighting()
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.17f, 0.18f, 0.195f);
            RenderSettings.fogStartDistance = 16f;
            RenderSettings.fogEndDistance = 150f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.4f, 0.42f, 0.45f);
            RenderSettings.ambientEquatorColor = new Color(0.3f, 0.3f, 0.31f);
            RenderSettings.ambientGroundColor = new Color(0.17f, 0.17f, 0.17f);
            RenderSettings.skybox = null;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.reflectionIntensity = 1f;
            Lightmapping.lightingSettings = LightingSettingsAsset();

            // Moonlight through the overcast: dim, cold, from high behind-left. Shadows are left to the searchlight.
            var moon = new GameObject("Moonlight").AddComponent<Light>();
            moon.transform.SetParent(root, false);
            moon.type = LightType.Directional;
            moon.color = new Color(0.66f, 0.72f, 0.82f);
            moon.intensity = 0.55f;
            moon.shadows = LightShadows.None;
            moon.renderMode = LightRenderMode.Auto;
            moon.transform.rotation = Quaternion.Euler(38f, 28f, 0f);
        }

        private static LightingSettings LightingSettingsAsset()
        {
            const string path = CityAssets.Root + "/City Lighting.lighting";
            var s = AssetDatabase.LoadAssetAtPath<LightingSettings>(path);
            if (s == null)
            {
                s = new LightingSettings { name = "City Lighting" };
                AssetDatabase.CreateAsset(s, path);
            }
            s.bakedGI = false;
            s.realtimeGI = false;
            return s;
        }

        private static SideViewPlayer CopyHero(Scene city)
        {
            const string source = "Assets/_Game/Scenes/Levels/Kitchen_Ventilation.unity";
            Scene vent = EditorSceneManager.OpenScene(source, OpenSceneMode.Additive);
            SideViewPlayer original = null;
            foreach (GameObject g in vent.GetRootGameObjects())
            {
                original = g.GetComponentInChildren<SideViewPlayer>(true);
                if (original != null) break;
            }
            GameObject copy = Object.Instantiate(original.gameObject);
            copy.name = "Prisoner";
            SceneManager.MoveGameObjectToScene(copy, city);
            EditorSceneManager.CloseScene(vent, true);
            var player = copy.GetComponent<SideViewPlayer>();
            // Start inside the duct, crouched (CityVentExit forces the crouch).
            Vector3 start = new Vector3(-10.4f, DuctFloorY + HeroPivot + 0.02f, 0f);
            copy.transform.SetPositionAndRotation(start, Quaternion.identity);
            return player;
        }

        private static Camera BuildCamera()
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            var c = go.AddComponent<Camera>();
            c.clearFlags = CameraClearFlags.SolidColor;
            c.backgroundColor = new Color(0.09f, 0.1f, 0.12f);
            c.nearClipPlane = 0.3f;
            c.farClipPlane = 260f;
            c.fieldOfView = 32f;
            go.AddComponent<AudioListener>();
            var layer = go.AddComponent<PostProcessLayer>();
            layer.volumeLayer = 1 << 9;
            layer.volumeTrigger = go.transform;
            layer.antialiasingMode = PostProcessLayer.Antialiasing.SubpixelMorphologicalAntialiasing;
            var cc = go.AddComponent<CityCamera>();
            SetRef(cc, "target", hero.transform);
            var so = new SerializedObject(cc);
            var frames = so.FindProperty("framings");
            var list = new[]
            {
                // fromX, distance, height, lookHeight, lookDepth, fov, lead, followHeight, minY
                new CityCamera.Framing { fromX = -40f, distance = 8.5f, height = 2.9f, lookHeight = 2.1f, lookDepth = 1.5f, fov = 32f, lead = 1.4f, minY = -100f },
                new CityCamera.Framing { fromX = -3f, distance = 10f, height = 2.7f, lookHeight = 1.9f, lookDepth = 1.6f, fov = 32f, lead = 1.6f, minY = -100f },
                new CityCamera.Framing { fromX = 15f, distance = 19f, height = 5.2f, lookHeight = 3.8f, lookDepth = 7f, fov = 35f, lead = 3.5f, minY = -100f },
                new CityCamera.Framing { fromX = 26f, distance = 16f, height = 4.1f, lookHeight = 2.5f, lookDepth = 4.5f, fov = 33f, lead = 2.8f, minY = -100f },
                new CityCamera.Framing { fromX = 78f, distance = 15f, height = 3.6f, lookHeight = 2f, lookDepth = 3.5f, fov = 33f, lead = 2.5f, minY = -100f },
                new CityCamera.Framing { fromX = 99.2f, distance = 11.5f, height = 2.4f, lookHeight = 1.4f, lookDepth = 1.2f, fov = 34f, lead = 1.4f, followHeight = 1f, minY = -100f },
                new CityCamera.Framing { fromX = 100f, distance = 25f, height = 5f, lookHeight = 2.5f, lookDepth = 25f, fov = 38f, lead = 4f, followHeight = 1f, minY = 15f },
                new CityCamera.Framing { fromX = 128f, distance = 19f, height = 3.2f, lookHeight = 1.5f, lookDepth = 10f, fov = 36f, lead = 3.5f, followHeight = 1f, minY = 13f },
                new CityCamera.Framing { fromX = 205.3f, distance = 14f, height = 1.2f, lookHeight = 0.3f, lookDepth = 5f, fov = 36f, lead = 0f, followHeight = 1f, minY = 3f },
                // Close on the booth so the switch panel and its labels read on a phone, then wide on the square.
                new CityCamera.Framing { fromX = 206.6f, distance = 6.8f, height = 2.1f, lookHeight = 1.6f, lookDepth = 1.0f, fov = 34f, lead = 0.5f, minY = -100f, maxY = 3.2f },
                new CityCamera.Framing { fromX = 219f, distance = 22f, height = 6f, lookHeight = 3f, lookDepth = 12f, fov = 36f, lead = 3f, minY = -100f },
                new CityCamera.Framing { fromX = 253f, distance = 15f, height = 3.4f, lookHeight = 1.6f, lookDepth = 4f, fov = 34f, lead = 4.5f, minY = -100f },
                new CityCamera.Framing { fromX = 304f, distance = 18f, height = 4f, lookHeight = 0.8f, lookDepth = 10f, fov = 37f, lead = 4f, followHeight = 0.6f, minY = -100f },
            };
            frames.arraySize = list.Length;
            for (int i = 0; i < list.Length; i++)
            {
                var e = frames.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("fromX").floatValue = list[i].fromX;
                e.FindPropertyRelative("distance").floatValue = list[i].distance;
                e.FindPropertyRelative("height").floatValue = list[i].height;
                e.FindPropertyRelative("lookHeight").floatValue = list[i].lookHeight;
                e.FindPropertyRelative("lookDepth").floatValue = list[i].lookDepth;
                e.FindPropertyRelative("fov").floatValue = list[i].fov;
                e.FindPropertyRelative("lead").floatValue = list[i].lead;
                e.FindPropertyRelative("followHeight").floatValue = list[i].followHeight;
                e.FindPropertyRelative("minY").floatValue = list[i].minY;
                e.FindPropertyRelative("maxY").floatValue = list[i].maxY;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            go.transform.position = hero.transform.position + new Vector3(0f, 2.5f, -8.5f);

            // Post-processing: the game's Concrete & Fog grade, tuned for the night city.
            var volume = new GameObject("Look Volume");
            volume.transform.SetParent(root, false);
            volume.layer = 9;
            var v = volume.AddComponent<PostProcessVolume>();
            v.isGlobal = true;
            v.priority = 1f;
            v.sharedProfile = PostProfile();
            return c;
        }

        private static PostProcessProfile PostProfile()
        {
            const string path = CityAssets.Root + "/CityNight_Post.asset";
            var p = AssetDatabase.LoadAssetAtPath<PostProcessProfile>(path);
            if (p == null)
            {
                AssetDatabase.CopyAsset("Assets/_Game/Art/Look/ConcreteFog_Post.asset", path);
                p = AssetDatabase.LoadAssetAtPath<PostProcessProfile>(path);
            }
            if (p.TryGetSettings(out Bloom bloom))
            {
                bloom.intensity.Override(2.2f);
                bloom.threshold.Override(0.95f);
                bloom.softKnee.Override(0.6f);
                bloom.diffusion.Override(7f);
            }
            if (p.TryGetSettings(out ColorGrading grading))
            {
                grading.temperature.Override(-2f);
                grading.saturation.Override(-12f);
                grading.contrast.Override(14f);
            }
            if (p.TryGetSettings(out Vignette vignette))
                vignette.intensity.Override(0.38f);
            EditorUtility.SetDirty(p);
            return p;
        }

        private static void AddToBuildSettings()
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!scenes.Exists(s => s.path == ScenePath))
            {
                scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
                EditorBuildSettings.scenes = scenes.ToArray();
            }
        }
    }
}
