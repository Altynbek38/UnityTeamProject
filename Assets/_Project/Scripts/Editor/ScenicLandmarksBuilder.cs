#if UNITY_EDITOR
using System.Collections.Generic;
using BushPilot.Flight;
using BushPilot.VFX;
using UnityEditor;
using UnityEngine;

namespace BushPilot.Editor
{
    /// <summary>
    /// Places the 4 playable airstrips, real Bitgem Stylised Water (with subdivided world-UV mesh for
    /// animated waves & shoreline foam), 3 river truss bridges, Timber Lake fishing village + boats,
    /// Mirror Tarn logging camp, 2 alpine radio towers, and 6 floating hot air balloons.
    /// </summary>
    public static class ScenicLandmarksBuilder
    {
        private const string BitgemWavesNormPath = "Assets/Bitgem/StylisedWater/URP/Textures/waves_n.png";
        private const string SkywayWaterMatPath = "Assets/_Project/Settings/M_SkywayStylizedWater.mat";
        private const string WaterMeshAssetPath = "Assets/_Project/Settings/SkywayWaterMesh.asset";

        public static List<Vector3> BuildFourAirstrips(Transform root)
        {
            GameObject rwyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/World/AirstripRunway.prefab");
            GameObject hangar = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/ThirdParty/AirportProps/Hangar.fbx");
            GameObject tower = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/ThirdParty/AirportProps/Airport_ControlTower.fbx");

            HideStrayOldAirportObjects();

            if (!MoveExistingRunway("Runway_Start", "Valley Base", ScenicWorldBuilder.ValleyBasePos, false))
                SpawnAirstrip(root, rwyPrefab, null, null, "Valley Base", ScenicWorldBuilder.ValleyBasePos, 0f);
            if (!MoveExistingRunway("Runway_Destination", "North Outpost", ScenicWorldBuilder.NorthOutpostPos, true))
                SpawnAirstrip(root, rwyPrefab, null, null, "North Outpost", ScenicWorldBuilder.NorthOutpostPos, 0f);

            SpawnBuilding(root, hangar, ScenicWorldBuilder.ValleyBasePos + new Vector3(-36f, 0f, 16f), 90f);
            SpawnBuilding(root, tower, ScenicWorldBuilder.ValleyBasePos + new Vector3(34f, 0f, -18f), 0f);
            SpawnBuilding(root, hangar, ScenicWorldBuilder.NorthOutpostPos + new Vector3(-34f, 0f, 14f), 90f);
            SpawnBuilding(root, tower, ScenicWorldBuilder.NorthOutpostPos + new Vector3(30f, 0f, -15f), 0f);

            SpawnAirstrip(root, rwyPrefab, hangar, null, "Timber Lake Strip", ScenicWorldBuilder.TimberLakeStripPos, 18f);
            SpawnAirstrip(root, rwyPrefab, hangar, tower, "Eagle Ridge Highland", ScenicWorldBuilder.EagleRidgePos, -14f);

            return new List<Vector3>
            {
                ScenicWorldBuilder.ValleyBasePos,
                ScenicWorldBuilder.TimberLakeStripPos,
                ScenicWorldBuilder.EagleRidgePos,
                ScenicWorldBuilder.NorthOutpostPos
            };
        }

        public static void BuildBitgemWaterAndLivingLandmarks(Transform root, Terrain terrain)
        {
            BuildBitgemStylisedWaterSheet(root);
            BuildRiverBridge(root, new Vector3(ScenicWorldBuilder.RiverCenterX(80f), ScenicWorldBuilder.WaterLevelY + 13f, 80f), 12f);
            BuildRiverBridge(root, new Vector3(ScenicWorldBuilder.RiverCenterX(1060f), ScenicWorldBuilder.WaterLevelY + 13f, 1060f), -16f);
            BuildRiverBridge(root, new Vector3(ScenicWorldBuilder.RiverCenterX(1820f), ScenicWorldBuilder.WaterLevelY + 13f, 1820f), 18f);

            BuildTimberLakeVillageAndBoats(root, terrain);
            BuildMirrorTarnLoggingCamp(root, terrain);
            BuildAlpineRadioTower(root, terrain, new Vector2(-840f, 140f), "RadioTower_WestRidge");
            BuildAlpineRadioTower(root, terrain, new Vector2(820f, 1520f), "RadioTower_EastPeak");
            BuildFloatingHotAirBalloons(root);
        }

        private static void BuildBitgemStylisedWaterSheet(Transform root)
        {
            Mesh waterMesh = CreateOrLoadSubdividedWaterMesh(3900f, 110, 18f);
            Material waterMat = CreateOrLoadTunedBitgemWaterMaterial();

            GameObject waterObj = new GameObject("Bitgem_SkywayRiverAndLakes_Water");
            waterObj.transform.SetParent(root, false);
            waterObj.transform.position = new Vector3(0f, ScenicWorldBuilder.WaterLevelY, 1000f);

            MeshFilter mf = waterObj.AddComponent<MeshFilter>();
            mf.sharedMesh = waterMesh;
            MeshRenderer mr = waterObj.AddComponent<MeshRenderer>();
            mr.sharedMaterial = waterMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = true;
        }

        private static Mesh CreateOrLoadSubdividedWaterMesh(float worldSize, int segments, float metersPerUvTile)
        {
            if (AssetDatabase.LoadAssetAtPath<Mesh>(WaterMeshAssetPath) != null)
                AssetDatabase.DeleteAsset(WaterMeshAssetPath);

            int vertsPerSide = segments + 1;
            Vector3[] verts = new Vector3[vertsPerSide * vertsPerSide];
            Vector3[] norms = new Vector3[verts.Length];
            Vector2[] uvs = new Vector2[verts.Length];
            int[] tris = new int[segments * segments * 6];

            float half = worldSize * 0.5f;
            float step = worldSize / segments;

            int v = 0;
            for (int iz = 0; iz < vertsPerSide; iz++)
            {
                for (int ix = 0; ix < vertsPerSide; ix++)
                {
                    float x = -half + ix * step;
                    float z = -half + iz * step;
                    verts[v] = new Vector3(x, 0f, z);
                    norms[v] = Vector3.up;
                    // World-meter UVs so Bitgem waves & foam tile crisply across the entire 4 km valley!
                    uvs[v] = new Vector2(x / metersPerUvTile, z / metersPerUvTile);
                    v++;
                }
            }

            int t = 0;
            for (int iz = 0; iz < segments; iz++)
            {
                for (int ix = 0; ix < segments; ix++)
                {
                    int bl = iz * vertsPerSide + ix;
                    int br = bl + 1;
                    int tl = bl + vertsPerSide;
                    int tr = tl + 1;
                    tris[t++] = bl; tris[t++] = tl; tris[t++] = tr;
                    tris[t++] = bl; tris[t++] = tr; tris[t++] = br;
                }
            }

            Mesh mesh = new Mesh { name = "SkywayBitgemWaterMesh", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();

            AssetDatabase.CreateAsset(mesh, WaterMeshAssetPath);
            AssetDatabase.SaveAssets();
            return mesh;
        }

        private static Material CreateOrLoadTunedBitgemWaterMaterial()
        {
            Shader waterShader = Shader.Find("BushPilot/URP/SkywayStylizedWater");
            if (waterShader == null)
                waterShader = Shader.Find("Universal Render Pipeline/Lit");

            if (AssetDatabase.LoadAssetAtPath<Material>(SkywayWaterMatPath) != null)
                AssetDatabase.DeleteAsset(SkywayWaterMatPath);

            Material mat = new Material(waterShader) { name = "M_SkywayStylizedWater" };
            Texture2D wavesNorm = AssetDatabase.LoadAssetAtPath<Texture2D>(BitgemWavesNormPath);
            if (wavesNorm != null && mat.HasProperty("_NormalMap")) mat.SetTexture("_NormalMap", wavesNorm);

            // Crystal-clear glacial turquoise shallows, deep sapphire alpine lake center, animated waves & shoreline foam!
            SetColorIfPresent(mat, "_ShallowColor", new Color(0.06f, 0.66f, 0.78f, 0.84f));
            SetColorIfPresent(mat, "_DeepColor", new Color(0.03f, 0.21f, 0.44f, 0.96f));
            SetColorIfPresent(mat, "_SkyReflectColor", new Color(0.56f, 0.78f, 0.95f, 1.0f));
            SetColorIfPresent(mat, "_FoamColor", new Color(0.95f, 0.99f, 1.0f, 1.0f));
            SetFloatIfPresent(mat, "_WaveScale", 0.042f);
            SetFloatIfPresent(mat, "_WaveSpeed", 0.045f);
            SetFloatIfPresent(mat, "_NormalStrength", 0.58f);
            SetFloatIfPresent(mat, "_VertexWaveHeight", 0.16f);
            SetFloatIfPresent(mat, "_DepthFade", 7.8f);
            SetFloatIfPresent(mat, "_FoamDistance", 1.55f);
            SetFloatIfPresent(mat, "_SpecularPower", 96f);
            SetFloatIfPresent(mat, "_SpecularIntensity", 1.2f);

            AssetDatabase.CreateAsset(mat, SkywayWaterMatPath);
            AssetDatabase.SaveAssets();
            return mat;
        }

        private static void BuildRiverBridge(Transform root, Vector3 center, float yawDeg)
        {
            Material wood = CreateLitMat(new Color(0.42f, 0.28f, 0.16f), 0.15f);
            Material steel = CreateLitMat(new Color(0.76f, 0.19f, 0.14f), 0.45f);
            Material stone = CreateLitMat(new Color(0.45f, 0.48f, 0.52f), 0.1f);

            Transform bridge = new GameObject("RiverTrussBridge").transform;
            bridge.SetParent(root, false);
            bridge.SetPositionAndRotation(center, Quaternion.Euler(0f, yawDeg, 0f));

            // Sleek open-frame red steel truss bridge with vertical posts, top chords & stone river piers
            MakeBox("Deck", bridge, Vector3.zero, new Vector3(185f, 1.6f, 12.5f), wood);
            MakeBox("TopChord_N", bridge, new Vector3(0f, 9.2f, 5.8f), new Vector3(172f, 1.1f, 0.9f), steel);
            MakeBox("TopChord_S", bridge, new Vector3(0f, 9.2f, -5.8f), new Vector3(172f, 1.1f, 0.9f), steel);
            MakeBox("GuardRail_N", bridge, new Vector3(0f, 1.8f, 5.8f), new Vector3(185f, 0.9f, 0.7f), steel);
            MakeBox("GuardRail_S", bridge, new Vector3(0f, 1.8f, -5.8f), new Vector3(185f, 0.9f, 0.7f), steel);
            for (int p = -4; p <= 4; p++)
            {
                float x = p * 21f;
                MakeBox($"Post_N_{p}", bridge, new Vector3(x, 5.0f, 5.8f), new Vector3(1.1f, 8.6f, 0.9f), steel);
                MakeBox($"Post_S_{p}", bridge, new Vector3(x, 5.0f, -5.8f), new Vector3(1.1f, 8.6f, 0.9f), steel);
                if (p % 2 == 0)
                    MakeBox($"CrossBracing_{p}", bridge, new Vector3(x, 9.4f, 0f), new Vector3(1.1f, 0.9f, 12.2f), steel);
            }
            MakeBox("Pillar_L", bridge, new Vector3(-52f, -12.5f, 0f), new Vector3(5.2f, 25f, 11.5f), stone);
            MakeBox("Pillar_R", bridge, new Vector3(52f, -12.5f, 0f), new Vector3(5.2f, 25f, 11.5f), stone);
        }

        private static void BuildTimberLakeVillageAndBoats(Transform root, Terrain terrain)
        {
            Material timber = CreateLitMat(new Color(0.52f, 0.33f, 0.18f), 0.12f);
            Material roofRed = CreateLitMat(new Color(0.66f, 0.19f, 0.14f), 0.25f);
            Material roofBlue = CreateLitMat(new Color(0.18f, 0.34f, 0.48f), 0.25f);
            Material warmWin = CreateEmissiveMat(new Color(1.0f, 0.82f, 0.42f), 2.2f);
            Material hullWhite = CreateLitMat(new Color(0.92f, 0.93f, 0.95f), 0.55f);

            Transform village = new GameObject("TimberLake_FishingVillage").transform;
            village.SetParent(root, false);

            Vector3 dockPos = new(ScenicWorldBuilder.Lake1Center.x - 210f, ScenicWorldBuilder.WaterLevelY + 1.0f, ScenicWorldBuilder.Lake1Center.y + 40f);
            MakeBox("MainPier", village, dockPos, new Vector3(56f, 0.9f, 8f), timber);
            MakeBox("PierTHead", village, dockPos + new Vector3(28f, 0f, 0f), new Vector3(10f, 0.9f, 24f), timber);

            // 3 gently bobbing fishing boats on Timber Lake
            Vector3[] boatCoords =
            {
                dockPos + new Vector3(22f, -0.35f, 14f),
                dockPos + new Vector3(52f, -0.35f, -22f),
                new Vector3(ScenicWorldBuilder.Lake1Center.x + 85f, ScenicWorldBuilder.WaterLevelY + 0.5f, ScenicWorldBuilder.Lake1Center.y + 55f)
            };
            for (int i = 0; i < boatCoords.Length; i++)
            {
                Transform boat = new GameObject($"LakeBoat_{i + 1}").transform;
                boat.SetParent(village, false);
                boat.SetPositionAndRotation(boatCoords[i], Quaternion.Euler(0f, i * 52f - 20f, 0f));
                MakeBox("Hull", boat, Vector3.zero, new Vector3(9.5f, 1.6f, 3.6f), i == 1 ? hullWhite : roofRed);
                MakeBox("Cabin", boat, new Vector3(-1.5f, 1.6f, 0f), new Vector3(3.4f, 2.0f, 2.6f), hullWhite);
                ScenicWorldMotion bob = boat.gameObject.AddComponent<ScenicWorldMotion>();
                bob.bobAmplitude = 0.22f;
                bob.bobSpeed = 1.6f;
                bob.yawSpinSpeed = 0f;
            }

            // 5 cozy alpine lakeside cabins with glowing warm windows
            Vector3[] cabinOffsets =
            {
                new(-48f, 0f, -26f), new(-58f, 0f, 24f), new(-34f, 0f, 56f),
                new(-72f, 0f, -54f), new(-42f, 0f, -72f)
            };
            for (int i = 0; i < cabinOffsets.Length; i++)
            {
                Vector3 cPos = dockPos + cabinOffsets[i];
                cPos.y = SampleTerrainY(terrain, cPos);
                BuildAlpineCabin(village, $"LakesideCabin_{i + 1}", cPos, i * 24f - 18f, timber, i % 2 == 0 ? roofRed : roofBlue, warmWin);
            }

            PlaceUnsLogsNear(village, terrain, dockPos + new Vector3(-38f, 0f, -6f), 8);
        }

        private static void BuildMirrorTarnLoggingCamp(Transform root, Terrain terrain)
        {
            Material timber = CreateLitMat(new Color(0.48f, 0.30f, 0.16f), 0.12f);
            Material roofMetal = CreateLitMat(new Color(0.28f, 0.36f, 0.30f), 0.35f);
            Material tankRed = CreateLitMat(new Color(0.78f, 0.20f, 0.15f), 0.55f);
            Material warmWin = CreateEmissiveMat(new Color(1.0f, 0.78f, 0.38f), 2.0f);

            Transform camp = new GameObject("MirrorTarn_LoggingCamp").transform;
            camp.SetParent(root, false);

            Vector3 campCenter = new(ScenicWorldBuilder.Lake2Center.x - 195f, 0f, ScenicWorldBuilder.Lake2Center.y - 65f);
            campCenter.y = SampleTerrainY(terrain, campCenter);

            // Sawmill + 2 worker cabins + fuel silo + stacked UNS timber logs
            BuildAlpineCabin(camp, "SawmillMain", campCenter, 15f, timber, roofMetal, warmWin, 1.55f);
            BuildAlpineCabin(camp, "ForemanCabin", campCenter + new Vector3(-28f, 0f, 22f), -12f, timber, roofMetal, warmWin);
            MakeCylinder("FuelTank_01", camp, campCenter + new Vector3(24f, 4.5f, 14f), new Vector3(6.5f, 4.5f, 6.5f), tankRed);
            MakeCylinder("FuelTank_02", camp, campCenter + new Vector3(33f, 4.5f, 14f), new Vector3(6.5f, 4.5f, 6.5f), tankRed);
            PlaceUnsLogsNear(camp, terrain, campCenter + new Vector3(18f, 0f, -18f), 12);
        }

        private static void BuildAlpineRadioTower(Transform root, Terrain terrain, Vector2 xz, string name)
        {
            Material red = CreateLitMat(new Color(0.84f, 0.16f, 0.12f), 0.4f);
            Material white = CreateLitMat(new Color(0.95f, 0.95f, 0.96f), 0.4f);
            Material beacon = CreateEmissiveMat(new Color(1.0f, 0.14f, 0.08f), 4.5f);

            float groundY = SampleTerrainY(terrain, new Vector3(xz.x, 0f, xz.y));
            Transform tower = new GameObject(name).transform;
            tower.SetParent(root, false);
            tower.position = new Vector3(xz.x, groundY, xz.y);

            // Alternating red-and-white 64m alpine aviation mast + glowing red strobe beacon on top
            for (int i = 0; i < 6; i++)
            {
                float w = Mathf.Lerp(5.5f, 1.6f, i / 5f);
                MakeBox($"MastSeg_{i}", tower, new Vector3(0f, 5.5f + i * 10.5f, 0f), new Vector3(w, 10.5f, w), i % 2 == 0 ? red : white);
            }
            GameObject topOrb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            topOrb.name = "AviationBeacon";
            topOrb.transform.SetParent(tower, false);
            topOrb.transform.localPosition = new Vector3(0f, 65.5f, 0f);
            topOrb.transform.localScale = Vector3.one * 4.2f;
            topOrb.GetComponent<Renderer>().sharedMaterial = beacon;
        }

        private static void BuildFloatingHotAirBalloons(Transform root)
        {
            Vector3[] positions =
            {
                new(-340f, 118f, 120f),
                new(280f, 142f, 380f),
                new(-580f, 130f, 890f),
                new(460f, 158f, 1340f),
                new(-180f, 145f, 1660f),
                new(310f, 132f, 2020f)
            };
            Color[] colors =
            {
                new(0.92f, 0.24f, 0.16f), new(0.96f, 0.72f, 0.12f), new(0.16f, 0.62f, 0.88f),
                new(0.90f, 0.38f, 0.12f), new(0.24f, 0.74f, 0.42f), new(0.76f, 0.24f, 0.68f)
            };
            Material basketMat = CreateLitMat(new Color(0.45f, 0.28f, 0.14f), 0.15f);
            Material bandMat = CreateLitMat(new Color(0.98f, 0.96f, 0.90f), 0.25f);

            Transform grp = new GameObject("ValleyHotAirBalloons").transform;
            grp.SetParent(root, false);

            for (int i = 0; i < positions.Length; i++)
            {
                Transform b = new GameObject($"HotAirBalloon_{i + 1}").transform;
                b.SetParent(grp, false);
                b.position = positions[i];

                Material envMat = CreateLitMat(colors[i], 0.25f);
                GameObject envelope = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                envelope.name = "Envelope";
                envelope.transform.SetParent(b, false);
                envelope.transform.localScale = new Vector3(17f, 22f, 17f);
                envelope.GetComponent<Renderer>().sharedMaterial = envMat;
                Object.DestroyImmediate(envelope.GetComponent<Collider>());

                MakeCylinder("StripeBand", b, Vector3.zero, new Vector3(17.4f, 2.2f, 17.4f), bandMat);
                MakeBox("WickerBasket", b, new Vector3(0f, -15.5f, 0f), new Vector3(4.2f, 3.2f, 4.2f), basketMat);

                ScenicWorldMotion motion = b.gameObject.AddComponent<ScenicWorldMotion>();
                motion.bobAmplitude = 3.2f;
                motion.bobSpeed = 0.35f + i * 0.05f;
                motion.yawSpinSpeed = 5f;
            }
        }

        private static void BuildAlpineCabin(Transform parent, string name, Vector3 pos, float yaw, Material wood, Material roof, Material win, float scale = 1f)
        {
            Transform cab = new GameObject(name).transform;
            cab.SetParent(parent, false);
            cab.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            cab.localScale = Vector3.one * scale;
            MakeBox("Walls", cab, new Vector3(0f, 3.4f, 0f), new Vector3(11f, 6.8f, 8.6f), wood);
            MakeBox("Roof", cab, new Vector3(0f, 7.6f, 0f), new Vector3(12.6f, 2.2f, 10.2f), roof);
            MakeBox("Window_Front", cab, new Vector3(0f, 3.6f, 4.38f), new Vector3(3.4f, 1.9f, 0.2f), win);
            MakeBox("Window_Side", cab, new Vector3(5.58f, 3.6f, 0f), new Vector3(0.2f, 1.9f, 2.8f), win);
        }

        private static void PlaceUnsLogsNear(Transform parent, Terrain terrain, Vector3 anchor, int count)
        {
            GameObject log = AssetDatabase.LoadAssetAtPath<GameObject>(ScenicWorldBuilder.UnsRoot + "Environment/Props/Logs/Prefabs/UNS_Log.prefab");
            GameObject stump = AssetDatabase.LoadAssetAtPath<GameObject>(ScenicWorldBuilder.UnsRoot + "Environment/Props/Logs/Prefabs/UNS_Stump.prefab");
            for (int i = 0; i < count; i++)
            {
                GameObject pf = (i % 3 == 0 && stump != null) ? stump : log;
                if (pf == null) continue;
                Vector3 lp = anchor + new Vector3((i % 4) * 5.2f - 8f, 0f, (i / 4) * 5.5f - 4f);
                lp.y = SampleTerrainY(terrain, lp);
                GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(pf, parent);
                inst.transform.SetPositionAndRotation(lp, Quaternion.Euler(0f, i * 37f, 0f));
                inst.transform.localScale = Vector3.one * 2.5f;
            }
        }

        private static float SampleTerrainY(Terrain terrain, Vector3 worldPos) =>
            terrain != null ? terrain.SampleHeight(worldPos) + terrain.transform.position.y : ScenicWorldBuilder.WaterLevelY + 4f;

        private static bool MoveExistingRunway(string goName, string title, Vector3 padPos, bool isDest)
        {
            GameObject go = GameObject.Find(goName);
            if (go == null) return false;
            go.transform.position = padPos + Vector3.up * 0.42f;
            LandingZone lz = go.GetComponent<LandingZone>() ?? go.AddComponent<LandingZone>();
            lz.runwayName = title;
            lz.isDestinationRunway = isDest;
            EditorUtility.SetDirty(lz);
            return true;
        }

        private static void HideStrayOldAirportObjects()
        {
            foreach (GameObject go in Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None))
            {
                if (go.transform.parent != null) continue;
                if (go.name.StartsWith("Airport_ControlTower") || go.name.StartsWith("Hangar") || go.name.StartsWith("runway1"))
                    go.SetActive(false);
            }
        }

        private static void SpawnAirstrip(Transform root, GameObject prefab, GameObject hangar, GameObject tower, string title, Vector3 pos, float yaw)
        {
            if (prefab == null) return;
            GameObject rwy = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
            rwy.name = title.Replace(" ", "_");
            rwy.transform.SetPositionAndRotation(pos + Vector3.up * 0.42f, Quaternion.Euler(0f, yaw, 0f));

            LandingZone lz = rwy.GetComponent<LandingZone>() ?? rwy.AddComponent<LandingZone>();
            lz.runwayName = title;
            lz.isDestinationRunway = false;

            if (hangar != null) SpawnBuilding(rwy.transform, hangar, new Vector3(-32f, -0.3f, 15f), 90f, true);
            if (tower != null) SpawnBuilding(rwy.transform, tower, new Vector3(30f, -0.3f, -18f), 0f, true);
        }

        private static void SpawnBuilding(Transform parent, GameObject prefab, Vector3 pos, float yaw, bool local = false)
        {
            if (prefab == null) return;
            GameObject b = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            if (local) { b.transform.localPosition = pos; b.transform.localRotation = Quaternion.Euler(0f, yaw, 0f); }
            else { b.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f)); }
        }

        private static Material CreateLitMat(Color color, float smoothness)
        {
            const string dir = "Assets/_Project/Settings/LandmarkMaterials";
            if (!AssetDatabase.IsValidFolder(dir))
                AssetDatabase.CreateFolder("Assets/_Project/Settings", "LandmarkMaterials");

            string hex = ColorUtility.ToHtmlStringRGB(color);
            string path = $"{dir}/M_Prop_{hex}_{Mathf.RoundToInt(smoothness * 100)}.mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = color };
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
                AssetDatabase.CreateAsset(m, path);
            }
            return m;
        }

        private static Material CreateEmissiveMat(Color color, float intensity)
        {
            const string dir = "Assets/_Project/Settings/LandmarkMaterials";
            if (!AssetDatabase.IsValidFolder(dir))
                AssetDatabase.CreateFolder("Assets/_Project/Settings", "LandmarkMaterials");

            string hex = ColorUtility.ToHtmlStringRGB(color);
            string path = $"{dir}/M_Emissive_{hex}_{Mathf.RoundToInt(intensity * 10)}.mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = color };
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.3f);
                m.EnableKeyword("_EMISSION");
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", color * intensity);
                AssetDatabase.CreateAsset(m, path);
            }
            return m;
        }

        private static void MakeBox(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private static void MakeCylinder(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            Object.DestroyImmediate(go.GetComponent<Collider>());
        }

        private static void SetColorIfPresent(Material m, string prop, Color c) { if (m.HasProperty(prop)) m.SetColor(prop, c); }
        private static void SetFloatIfPresent(Material m, string prop, float v) { if (m.HasProperty(prop)) m.SetFloat(prop, v); }
    }
}
#endif
