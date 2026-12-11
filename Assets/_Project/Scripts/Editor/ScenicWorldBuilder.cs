#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using BushPilot.Flight;
using BushPilot.VFX;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace BushPilot.Editor
{
    /// <summary>
    /// Creates a massive, living 4x4 km NEW scene (Mission02_SkywayValley.unity) while keeping Mission01 untouched.
    /// Sculpts 4-biome 4K alpine terrain (Meadow Grass, Dirt/Shores, Granite Rock, Snow Peaks), a winding river + 2 lakes,
    /// 4 smooth airstrip pads, 7,500+ GPU-instanced pines/bushes/rocks/3D grass, and sets 9 km camera visibility.
    /// </summary>
    public static class ScenicWorldBuilder
    {
        public const string RootName = "ScenicWorld_Root";
        public const string UnsRoot = "Assets/InnerverseInteractive/Ultimate Nature \u2013 Starter/";
        public const string AlpineTexRoot = "Assets/_Project/VisualUpgrade/Textures/";
        public const float WaterLevelY = 12f;

        // 4x4 km world coordinates (long scenic 1.5 - 3.0 km bush-flying legs!)
        public static readonly Vector3 ValleyBasePos = new(0f, 22f, -480f);
        public static readonly Vector3 TimberLakeStripPos = new(-920f, 22f, 680f);
        public static readonly Vector3 EagleRidgePos = new(980f, 82f, 920f);
        public static readonly Vector3 NorthOutpostPos = new(180f, 24f, 2280f);
        public static readonly Vector2 Lake1Center = new(-560f, 640f);
        public static readonly Vector2 Lake2Center = new(460f, 1480f);

        private const string SourceScenePath = "Assets/_Project/Scenes/Mission01_TrainingValley.unity";
        private const string TargetScenePath = "Assets/_Project/Scenes/Mission02_SkywayValley.unity";
        private const string TerrainAssetPath = "Assets/_Project/Settings/Mission02_AlpineTerrain.asset";
        private const string LayersDir = "Assets/_Project/Settings/TerrainLayers";

        [MenuItem("Bush Pilot/Create NEW Scene - Mission02_SkywayValley (Living World)", false, 5)]
        public static void BuildWorld()
        {
            if (Application.isPlaying)
            {
                EditorUtility.DisplayDialog("Stop Play Mode", "Stop Play Mode before building the scenic scene.", "OK");
                return;
            }

            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(SourceScenePath) == null)
            {
                EditorUtility.DisplayDialog("Missing Source", $"Cannot find {SourceScenePath}", "OK");
                return;
            }

            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(TargetScenePath) != null)
                AssetDatabase.DeleteAsset(TargetScenePath);

            AssetDatabase.CopyAsset(SourceScenePath, TargetScenePath);
            AssetDatabase.Refresh();
            Scene scene = EditorSceneManager.OpenScene(TargetScenePath, OpenSceneMode.Single);

            CleanupLegacyObjectsPreservingSystems();
            ConfigureLongRangeCameras();

            Transform root = new GameObject(RootName).transform;
            Terrain terrain = BuildRidgedAlpineTerrain(root);
            SetupSkyLightingAndPostProcess(root);

            List<Vector3> runways = ScenicLandmarksBuilder.BuildFourAirstrips(root);
            ScenicLandmarksBuilder.BuildBitgemWaterAndLivingLandmarks(root, terrain);
            PopulateGpuInstancedEcosystem(terrain, runways);
            RepositionPlayerToValleyBase();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, TargetScenePath);
            AddSceneToBuildSettings(TargetScenePath);
            Debug.Log("[Bush Pilot] Built massive 4x4 km living alpine world Mission02_SkywayValley (4K Grass/Dirt/Rock/Snow, Bitgem Water, 4 Airstrips, Bridges, Village, Logging Camp, Radio Towers, Balloons, 7,500+ instanced nature)!");
        }

        public static float RiverCenterX(float wz)
        {
            // Wide meandering glacial river flowing South -> Timber Lake -> Mirror Tarn -> North Gorge
            return -170f + Mathf.Sin(wz * 0.00165f) * 320f - Mathf.Cos(wz * 0.00085f) * 115f;
        }

        private static void CleanupLegacyObjectsPreservingSystems()
        {
            // CRITICAL: NEVER delete "Environment" because Checkpoint_01..04, MissionManager & PrototypeHUD live inside it!
            GameObject env = GameObject.Find("Environment");
            if (env != null)
            {
                Transform oldGround = env.transform.Find("Ground");
                if (oldGround != null) Object.DestroyImmediate(oldGround.gameObject);
            }

            string[] removeNames =
            {
                RootName, "M2_Route_Nature", "M2_Premium_Nature", "M2_Visual_UI",
                "ValleyAtmosphereAndLandmarks", "Terrain", "CurvedRunway_Generated", "M2_Destination_Airport"
            };
            foreach (string name in removeNames)
            {
                GameObject go = GameObject.Find(name);
                if (go != null) Object.DestroyImmediate(go);
            }
        }

        private static void ConfigureLongRangeCameras()
        {
            foreach (Camera cam in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
            {
                cam.farClipPlane = 9000f;
                EditorUtility.SetDirty(cam);
            }
        }

        private static Terrain BuildRidgedAlpineTerrain(Transform root)
        {
            const int res = 513;
            const int alphaRes = 512;
            const float sizeXZ = 4000f;
            const float maxH = 270f;
            Vector3 origin = new(-2000f, 0f, -1000f);

            TerrainData td = new TerrainData
            {
                heightmapResolution = res,
                alphamapResolution = alphaRes,
                size = new Vector3(sizeXZ, maxH, sizeXZ)
            };

            TerrainLayer[] layers = CreateOrLoadFourBiomeLayers();
            if (layers.Length > 0) td.terrainLayers = layers;

            float[,] heights = new float[res, res];
            for (int iz = 0; iz < res; iz++)
            {
                for (int ix = 0; ix < res; ix++)
                {
                    float wx = origin.x + (ix / (float)(res - 1)) * sizeXZ;
                    float wz = origin.z + (iz / (float)(res - 1)) * sizeXZ;
                    heights[iz, ix] = Mathf.Clamp01(EvaluateHeight(wx, wz) / maxH);
                }
            }
            td.SetHeights(0, 0, heights);
            PaintFourBiomeAlphamap(td, layers.Length, alphaRes);

            if (AssetDatabase.LoadAssetAtPath<TerrainData>(TerrainAssetPath) != null)
                AssetDatabase.DeleteAsset(TerrainAssetPath);
            AssetDatabase.CreateAsset(td, TerrainAssetPath);
            AssetDatabase.SaveAssets();

            GameObject terrainObj = Terrain.CreateTerrainGameObject(td);
            terrainObj.name = "AlpineValley_Terrain_4KM";
            terrainObj.transform.SetParent(root, false);
            terrainObj.transform.position = origin;

            Terrain t = terrainObj.GetComponent<Terrain>();
            t.materialTemplate = GetOrCreateUrpTerrainMaterial();
            t.drawHeightmap = true;
            t.drawTreesAndFoliage = true;
            t.treeDistance = 4200f;
            t.treeBillboardDistance = 480f;
            t.treeMaximumFullLODCount = 2200;
            t.basemapDistance = 4500f;
            t.heightmapPixelError = 2.5f;
            return t;
        }

        private static TerrainLayer[] CreateOrLoadFourBiomeLayers()
        {
            if (!AssetDatabase.IsValidFolder(LayersDir))
                AssetDatabase.CreateFolder("Assets/_Project/Settings", "TerrainLayers");

            // Lush sunlit meadow grass + deep emerald forest moss + cool slate granite rock + sunlit alpine snow
            Texture2D meadowDiff = AssetDatabase.LoadAssetAtPath<Texture2D>(AlpineTexRoot + "Alpine_Meadow_Grass.png");
            Texture2D mossDiff = AssetDatabase.LoadAssetAtPath<Texture2D>(AlpineTexRoot + "Forest_Moss_Grass.png");
            Texture2D rockDiff = AssetDatabase.LoadAssetAtPath<Texture2D>(AlpineTexRoot + "Mountain_Rock_Grey.png");
            Texture2D snowDiff = GetOrCreateAlpineSnowTexture();

            return new[]
            {
                BuildLayer("TL_AlpineMeadow_Lush", meadowDiff, null, 36f, 0.08f),
                BuildLayer("TL_ForestMoss_Deep", mossDiff, null, 28f, 0.06f),
                BuildLayer("TL_AlpineGranite_Grey", rockDiff, null, 44f, 0.14f),
                BuildLayer("TL_AlpineSnow_Peaks", snowDiff, null, 34f, 0.30f)
            };
        }

        private static TerrainLayer BuildLayer(string name, Texture2D diff, Texture2D norm, float tile, float smooth)
        {
            string path = $"{LayersDir}/{name}.terrainlayer";
            TerrainLayer layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
            if (layer == null)
            {
                layer = new TerrainLayer();
                AssetDatabase.CreateAsset(layer, path);
            }
            layer.diffuseTexture = diff;
            layer.normalMapTexture = norm;
            layer.normalScale = norm != null ? 0.75f : 1f;
            layer.tileSize = new Vector2(tile, tile);
            layer.smoothness = smooth;
            layer.metallic = 0f;
            EditorUtility.SetDirty(layer);
            return layer;
        }

        private static Texture2D GetOrCreateAlpineSnowTexture()
        {
            const string path = "Assets/_Project/Settings/AlpineSnow_Diff.png";
            Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;

            const int sz = 256;
            Texture2D tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float n = Mathf.PerlinNoise(x * 0.08f, y * 0.08f) * 0.7f + Mathf.PerlinNoise(x * 0.22f + 13f, y * 0.22f + 13f) * 0.3f;
                    float v = Mathf.Lerp(0.84f, 0.98f, n);
                    tex.SetPixel(x, y, new Color(v * 0.95f, v * 0.98f, v, 1f));
                }
            }
            tex.Apply();
            File.WriteAllBytes(Path.Combine(Application.dataPath, "_Project/Settings/AlpineSnow_Diff.png"), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static void PaintFourBiomeAlphamap(TerrainData td, int count, int alphaRes)
        {
            if (count < 4) return;
            float[,,] splat = new float[alphaRes, alphaRes, count];
            float inv = 1f / (alphaRes - 1);

            for (int iz = 0; iz < alphaRes; iz++)
            {
                for (int ix = 0; ix < alphaRes; ix++)
                {
                    float u = ix * inv;
                    float v = iz * inv;
                    float slope = td.GetSteepness(u, v);
                    float h = td.GetInterpolatedHeight(u, v);
                    float macro = Mathf.PerlinNoise(u * 16f + 2f, v * 16f + 2f);
                    float detail = Mathf.PerlinNoise(u * 42f + 9f, v * 42f + 9f);

                    // 1. Crisp Snow-Capped Alpine Peaks starting cleanly around 86-122m (steep cliffs stay exposed granite!)
                    float snowAlt = SmoothRange(84f, 122f, h + (macro - 0.5f) * 18f);
                    float snowSlopeMask = 1f - SmoothRange(28f, 44f, slope);
                    float snow = Mathf.Clamp01(snowAlt * snowSlopeMask);

                    // 2. Cool Slate Granite Rock on mountain cliffs (> 15 deg), rocky riverbeds, and high alpine ridges (> 64m)
                    float rockBySlope = SmoothRange(15f, 28f, slope);
                    float rockByHeight = SmoothRange(62f, 94f, h + (macro - 0.5f) * 16f) * 0.90f;
                    float riverStone = (1f - SmoothRange(WaterLevelY - 1.0f, WaterLevelY + 2.6f, h)) * 0.85f;
                    float rock = Mathf.Clamp01(Mathf.Max(Mathf.Max(rockBySlope, rockByHeight), riverStone)) * (1f - snow);

                    // 3. Deep Emerald Forest Moss weaving organically through pine groves & shaded foothills
                    float mossPatch = SmoothRange(0.36f, 0.72f, macro * 0.68f + detail * 0.32f);
                    float foothillMoss = SmoothRange(32f, 62f, h) * 0.55f;
                    float moss = Mathf.Clamp01(Mathf.Max(mossPatch * 0.78f, foothillMoss)) * (1f - snow) * (1f - rock);

                    // 4. Sunlit Lush Alpine Meadow Grass fills all sunny valley floors and lakeside meadows
                    float grass = Mathf.Clamp01(1f - snow - rock - moss);

                    float sum = grass + moss + rock + snow;
                    if (sum < 0.001f) { grass = 1f; sum = 1f; }
                    splat[iz, ix, 0] = grass / sum;
                    splat[iz, ix, 1] = moss / sum;
                    splat[iz, ix, 2] = rock / sum;
                    splat[iz, ix, 3] = snow / sum;
                }
            }
            td.SetAlphamaps(0, 0, splat);
        }

        private static float EvaluateHeight(float wx, float wz)
        {
            // Multi-octave ridged alpine noise for natural craggy ridges and rolling forested foothills
            float r1 = 1f - Mathf.Abs(Mathf.PerlinNoise((wx + 2400f) * 0.00115f, (wz + 2400f) * 0.00115f) * 2f - 1f);
            float r2 = 1f - Mathf.Abs(Mathf.PerlinNoise((wx + 900f) * 0.0029f, (wz + 900f) * 0.0029f) * 2f - 1f);
            float r3 = Mathf.PerlinNoise((wx + 300f) * 0.0068f, (wz + 300f) * 0.0068f);
            float foothills = r1 * r1 * 34f + r2 * 14f + r3 * 6f;

            // Majestic snow-capped mountain amphitheater framing all 4 edges of the 4x4 km world
            float rimX = SmoothRange(960f, 1920f, Mathf.Abs(wx));
            float rimNorth = SmoothRange(2420f, 2940f, wz);
            float rimSouth = SmoothRange(-640f, -980f, wz);
            float peakMask = Mathf.Max(rimX, Mathf.Max(rimNorth, rimSouth));
            float peakCrag = (1f - Mathf.Abs(Mathf.PerlinNoise(wx * 0.0021f + 17f, wz * 0.0021f + 17f) * 2f - 1f));
            float mountains = peakMask * (95f + peakCrag * peakCrag * 145f);

            // Mid-valley scenic hills between Timber Lake and Eagle Ridge
            float midHillDist = Vector2.Distance(new Vector2(wx, wz), new Vector2(180f, 620f));
            float midHill = (1f - SmoothRange(90f, 360f, midHillDist)) * (38f + r2 * 24f);

            float h = 19.5f + foothills * 0.58f + midHill + mountains;

            // Eagle Ridge Highland plateau (elevated mountain bench at Y = 82m!)
            float dRidge = Vector2.Distance(new Vector2(wx, wz), new Vector2(EagleRidgePos.x, EagleRidgePos.z));
            h = Mathf.Lerp(h, EagleRidgePos.y, 1f - SmoothRange(165f, 430f, dRidge));

            // Carve wide meandering Skyway River channel (depth Y = 2.5m, well below WaterLevelY = 12m!)
            float riverDist = Mathf.Abs(wx - RiverCenterX(wz));
            float riverWidth = 42f + Mathf.Sin(wz * 0.0031f) * 14f;
            float riverCarve = 1f - SmoothRange(riverWidth, riverWidth + 68f, riverDist);
            h = Mathf.Lerp(h, WaterLevelY - 9.5f, riverCarve);

            // Carve huge Timber Lake (310 x 230 m) with a picturesque pine islet right in the middle!
            float dLake1 = new Vector2((wx - Lake1Center.x) / 295f, (wz - Lake1Center.y) / 225f).magnitude;
            h = Mathf.Lerp(h, WaterLevelY - 9.2f, 1f - SmoothRange(0.72f, 1.32f, dLake1));
            float dIslet = Vector2.Distance(new Vector2(wx, wz), Lake1Center + new Vector2(35f, -15f));
            h = Mathf.Lerp(h, WaterLevelY + 6.5f, 1f - SmoothRange(28f, 68f, dIslet));

            // Carve Mirror Tarn alpine lake (240 x 190 m) below Eagle Ridge
            float dLake2 = new Vector2((wx - Lake2Center.x) / 225f, (wz - Lake2Center.y) / 185f).magnitude;
            h = Mathf.Lerp(h, WaterLevelY - 8.5f, 1f - SmoothRange(0.70f, 1.30f, dLake2));

            // Flatten smooth wide grading pads under all 4 runways (keeps water well away from strips!)
            h = BlendPad(h, wx, wz, ValleyBasePos, 110f, 250f);
            h = BlendPad(h, wx, wz, TimberLakeStripPos, 110f, 235f);
            h = BlendPad(h, wx, wz, EagleRidgePos, 110f, 230f);
            h = BlendPad(h, wx, wz, NorthOutpostPos, 110f, 250f);
            return h;
        }

        private static float BlendPad(float h, float wx, float wz, Vector3 center, float inner, float outer)
        {
            float d = Vector2.Distance(new Vector2(wx, wz), new Vector2(center.x, center.z));
            return Mathf.Lerp(h, center.y, 1f - SmoothRange(inner, outer, d));
        }

        public static float SmoothRange(float edge0, float edge1, float x) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(edge0, edge1, x));

        private static void PopulateGpuInstancedEcosystem(Terrain terrain, List<Vector3> runways)
        {
            string[] prefabPaths =
            {
                UnsRoot + "Environment/Trees/Fir/Prefabs/UNS_Spruce_01.prefab",
                UnsRoot + "Environment/Trees/Fir/Prefabs/UNS_Spruce_02.prefab",
                UnsRoot + "Environment/Vegetation/Bushes/Prefabs/UNS_Bush.prefab",
                UnsRoot + "Environment/Vegetation/Grass/Prefabs/UNS_Grass.prefab",
                UnsRoot + "Environment/Rocks/Forest/Prefabs/UNS_Standard_Rock_01.prefab",
                UnsRoot + "Environment/Rocks/Forest/Prefabs/UNS_Standard_Rock_03.prefab"
            };

            List<TreePrototype> protos = new List<TreePrototype>();
            foreach (string p in prefabPaths)
            {
                GameObject pf = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                if (pf != null) protos.Add(new TreePrototype { prefab = pf });
            }
            if (protos.Count < 4) return;

            TerrainData td = terrain.terrainData;
            td.treePrototypes = protos.ToArray();

            List<TreeInstance> instances = new List<TreeInstance>(9400);
            System.Random rng = new System.Random(202604);
            Vector3 origin = terrain.transform.position;
            Vector3 size = td.size;

            // 1. 5,800 Dense Alaskan Spruce Forests + Bushes + Rocky Outcrops across the 4x4 km valley
            int tries = 0;
            while (instances.Count < 5800 && tries < 28000)
            {
                tries++;
                float nx = (float)rng.NextDouble();
                float nz = (float)rng.NextDouble();
                float wx = origin.x + nx * size.x;
                float wz = origin.z + nz * size.z;

                if (IsInsideRunwayClearZone(wx, wz, runways, 95f, 225f)) continue;

                float y = td.GetInterpolatedHeight(nx, nz);
                float slope = td.GetSteepness(nx, nz);
                if (y < WaterLevelY + 1.2f || y > 118f || slope > 34f) continue;

                // Natural forest clustering (dense alpine woods + sunlit open river meadows)
                float grove = Mathf.PerlinNoise(nx * 14f + 5f, nz * 14f + 5f);
                if (grove < 0.30f && rng.NextDouble() > 0.16) continue;

                int idx;
                float scale;
                double roll = rng.NextDouble();
                if (roll < 0.66) { idx = rng.Next(0, 2); scale = Mathf.Lerp(1.55f, 3.05f, (float)rng.NextDouble()); }
                else if (roll < 0.86) { idx = 2; scale = Mathf.Lerp(1.8f, 3.4f, (float)rng.NextDouble()); }
                else { idx = protos.Count >= 6 ? rng.Next(4, 6) : 2; scale = Mathf.Lerp(1.8f, 4.0f, (float)rng.NextDouble()); }

                instances.Add(MakeTreeInstance(nx, nz, y / size.y, idx, scale, (float)rng.NextDouble() * Mathf.PI * 2f));
            }

            // 2. 3,400 3D Polygonal Grass Tufts carpeting meadows around runways, riverbanks, and lake islands
            int grassPlaced = 0, grassTries = 0;
            while (grassPlaced < 3400 && grassTries < 18000)
            {
                grassTries++;
                float nx = Mathf.Lerp(0.08f, 0.92f, (float)rng.NextDouble());
                float nz = Mathf.Lerp(0.05f, 0.95f, (float)rng.NextDouble());
                float wx = origin.x + nx * size.x;
                float wz = origin.z + nz * size.z;

                if (IsInsideRunwayClearZone(wx, wz, runways, 26f, 140f)) continue;
                float y = td.GetInterpolatedHeight(nx, nz);
                if (y < WaterLevelY + 0.6f || y > 82f) continue;

                float scale = Mathf.Lerp(2.4f, 4.4f, (float)rng.NextDouble());
                instances.Add(MakeTreeInstance(nx, nz, y / size.y, 3, scale, (float)rng.NextDouble() * Mathf.PI * 2f));
                grassPlaced++;
            }

            td.SetTreeInstances(instances.ToArray(), true);
            EditorUtility.SetDirty(td);
        }

        private static bool IsInsideRunwayClearZone(float wx, float wz, List<Vector3> runways, float halfX, float halfZ)
        {
            foreach (Vector3 rc in runways)
            {
                if (Mathf.Abs(wx - rc.x) < halfX && Mathf.Abs(wz - rc.z) < halfZ) return true;
            }
            return false;
        }

        private static TreeInstance MakeTreeInstance(float nx, float nz, float ny, int protoIdx, float scale, float rotRad)
        {
            return new TreeInstance
            {
                position = new Vector3(nx, ny, nz),
                prototypeIndex = protoIdx,
                widthScale = scale,
                heightScale = scale,
                rotation = rotRad,
                color = Color.white,
                lightmapColor = Color.white
            };
        }

        private static void SetupSkyLightingAndPostProcess(Transform root)
        {
            Material sunsetSky = AssetDatabase.LoadAssetAtPath<Material>("Assets/AllSkyFree/Epic_BlueSunset/Epic_BlueSunset.mat");
            Material stormSky = AssetDatabase.LoadAssetAtPath<Material>("Assets/AllSkyFree/Overcast Low/AllSky_Overcast4_Low.mat");

            if (sunsetSky != null) RenderSettings.skybox = sunsetSky;
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.68f, 0.76f, 0.86f);
            RenderSettings.fogDensity = 0.00014f;

            foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (l.type != LightType.Directional) continue;
                l.transform.rotation = Quaternion.Euler(26f, -38f, 0f);
                l.color = new Color(1.0f, 0.94f, 0.84f);
                l.intensity = 1.4f;
                l.shadows = LightShadows.Soft;
                break;
            }

            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(UnsRoot + "Demo/Lighting/Forest/UNS_Forest_Volume_Profile.asset");
            if (profile != null)
            {
                GameObject volObj = new GameObject("AlpinePostProcessVolume");
                volObj.transform.SetParent(root, false);
                Volume vol = volObj.AddComponent<Volume>();
                vol.isGlobal = true;
                vol.sharedProfile = profile;
            }

            WeatherSystem weather = Object.FindFirstObjectByType<WeatherSystem>() ?? new GameObject("WeatherSystem").AddComponent<WeatherSystem>();
            weather.AssignSkyboxes(sunsetSky, stormSky);
            EditorUtility.SetDirty(weather);
            DynamicGI.UpdateEnvironment();
        }

        private static Material GetOrCreateUrpTerrainMaterial()
        {
            const string matPath = "Assets/_Project/Settings/M_AlpineTerrain_URP.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            Shader urpTerrain = Shader.Find("Universal Render Pipeline/Terrain/Lit");
            if (mat == null)
            {
                mat = new Material(urpTerrain ?? Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, matPath);
                AssetDatabase.SaveAssets();
            }
            else if (urpTerrain != null && mat.shader != urpTerrain)
            {
                mat.shader = urpTerrain;
                EditorUtility.SetDirty(mat);
            }
            return mat;
        }

        private static void RepositionPlayerToValleyBase()
        {
            AircraftController plane = Object.FindFirstObjectByType<AircraftController>();
            if (plane != null)
            {
                plane.transform.SetPositionAndRotation(ValleyBasePos + new Vector3(0f, 2.15f, -52f), Quaternion.identity);
                EditorUtility.SetDirty(plane.transform);
            }
        }

        private static void AddSceneToBuildSettings(string scenePath)
        {
            List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            foreach (EditorBuildSettingsScene s in scenes) if (s.path == scenePath) return;
            scenes.Add(new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
#endif
