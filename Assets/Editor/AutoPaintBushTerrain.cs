#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

public class AutoPaintBushTerrain : EditorWindow
{
    public Terrain terrain;
    public TerrainLayer grass;
    public TerrainLayer rock;
    public TerrainLayer path;
    public float grassMaxHeight = 12f;
    public float rockSlopeStart = 27f;
    public bool paintAirportPaths = true;

    [MenuItem("Tools/Bush Pilot/Auto Paint Terrain")]
    public static void Open()
    {
        var w = GetWindow<AutoPaintBushTerrain>("Auto Paint Terrain");
        w.terrain = Selection.activeGameObject ? Selection.activeGameObject.GetComponent<Terrain>() : FindFirstObjectByType<Terrain>();
        w.AutoPickLayers();
        w.Show();
    }

    private void AutoPickLayers()
    {
        if (!terrain || !terrain.terrainData) return;
        foreach (var layer in terrain.terrainData.terrainLayers)
        {
            if (!layer) continue;
            string n = (layer.name + " " + (layer.diffuseTexture ? layer.diffuseTexture.name : "")).ToLowerInvariant();
            if (n.Contains("grass_ground") || n.Contains("grassground")) grass = layer;
            if (n.Contains("rock_ground") || n.Contains("rockground")) rock = layer;
            if (n.Contains("grass_path") || n.Contains("grasspath")) path = layer;
        }
        // Search project assets in case the terrain uses generic NewLayer names.
        foreach (string guid in AssetDatabase.FindAssets("t:TerrainLayer"))
        {
            var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(AssetDatabase.GUIDToAssetPath(guid));
            if (!layer) continue;
            string n = (layer.name + " " + (layer.diffuseTexture ? layer.diffuseTexture.name : "")).ToLowerInvariant();
            if (!grass && n.Contains("grass_ground")) grass = layer;
            if (!rock && n.Contains("rock_ground")) rock = layer;
            if (!path && n.Contains("grass_path")) path = layer;
        }
    }

    private void OnGUI()
    {
        EditorGUILayout.HelpBox("Paints flat low areas with grass and steep/high mountains with rock. Optionally adds narrow dirt strips next to runways. It creates a NEW TerrainData copy to avoid modifying the original shared asset.", MessageType.Info);
        terrain = (Terrain)EditorGUILayout.ObjectField("Terrain", terrain, typeof(Terrain), true);
        grass = (TerrainLayer)EditorGUILayout.ObjectField("Grass layer", grass, typeof(TerrainLayer), false);
        rock = (TerrainLayer)EditorGUILayout.ObjectField("Rock layer", rock, typeof(TerrainLayer), false);
        path = (TerrainLayer)EditorGUILayout.ObjectField("Path layer (optional)", path, typeof(TerrainLayer), false);
        grassMaxHeight = EditorGUILayout.Slider("Grass maximum world height", grassMaxHeight, 3f, 80f);
        rockSlopeStart = EditorGUILayout.Slider("Rock starts at slope", rockSlopeStart, 5f, 60f);
        paintAirportPaths = EditorGUILayout.Toggle("Add airport dirt strips", paintAirportPaths);
        if (GUILayout.Button("Find layers by texture names")) AutoPickLayers();
        if (GUILayout.Button("AUTO PAINT (creates backup copy)")) Paint();
    }

    private void Paint()
    {
        if (!terrain || !grass || !rock) { EditorUtility.DisplayDialog("Missing references", "Select Terrain, Grass layer and Rock layer first.", "OK"); return; }
        if (EditorApplication.isPlaying) { EditorUtility.DisplayDialog("Stop Play Mode", "Stop Play Mode before painting.", "OK"); return; }
        var original = terrain.terrainData;
        if (!original) return;
        string folder = "Assets/_Project/ThirdParty/M2Generated";
        string[] parts = folder.Split('/');
        string current = parts[0];
        for (int i=1; i<parts.Length; i++) { string next = current + "/" + parts[i]; if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]); current = next; }
        var data = Instantiate(original);
        data.name = original.name + "_M2Painted";
        string target = AssetDatabase.GenerateUniqueAssetPath(folder + "/" + data.name + ".asset");
        AssetDatabase.CreateAsset(data, target);
        var layers = (TerrainLayer[])original.terrainLayers.Clone();
        var list = new System.Collections.Generic.List<TerrainLayer>(layers);
        if (!list.Contains(grass)) list.Add(grass);
        if (!list.Contains(rock)) list.Add(rock);
        if (paintAirportPaths && path && !list.Contains(path)) list.Add(path);
        data.terrainLayers = list.ToArray();
        int w = data.alphamapWidth, h = data.alphamapHeight, count = data.terrainLayers.Length;
        var map = new float[h, w, count];
        int gi = list.IndexOf(grass), ri = list.IndexOf(rock), pi = list.IndexOf(path);
        Vector3 pos = terrain.transform.position;
        Vector3 sz = data.size;
        for (int y=0; y<h; y++)
        {
            float nz = y / (float)(h-1);
            for (int x=0; x<w; x++)
            {
                float nx = x / (float)(w-1);
                float height = data.GetInterpolatedHeight(nx,nz) + pos.y;
                float steep = data.GetSteepness(nx,nz);
                float bySlope = Mathf.SmoothStep(0,1,Mathf.InverseLerp(rockSlopeStart - 6, rockSlopeStart + 12, steep));
                float byHeight = Mathf.SmoothStep(0,1,Mathf.InverseLerp(grassMaxHeight, grassMaxHeight + 22, height));
                float rockWeight = Mathf.Max(bySlope, byHeight * .88f);
                float dirt = 0;
                if (paintAirportPaths && pi >= 0 && height < grassMaxHeight + 5 && steep < 14)
                {
                    float worldX = pos.x + nx * sz.x;
                    float worldZ = pos.z + nz * sz.z;
                    // Dirt access roads on the side of the start and destination runways.
                    float startRoad = Mathf.Abs(worldX - (-43f)) < 9 && Mathf.Abs(worldZ) < 100 ? 1f : 0f;
                    float finishRoad = Mathf.Abs(worldX - 70f) < 9 && Mathf.Abs(worldZ - 1650f) < 100 ? 1f : 0f;
                    dirt = Mathf.Max(startRoad, finishRoad) * .7f * (1f-rockWeight);
                }
                map[y,x,pi >= 0 ? pi : gi] = dirt;
                map[y,x,ri] = rockWeight * (1f - dirt);
                map[y,x,gi] += (1f-rockWeight)*(1f-dirt);
            }
        }
        try
        {
            data.SetAlphamaps(0,0,map);
            Undo.RecordObject(terrain, "Assign painted TerrainData");
            terrain.terrainData = data;
            var collider = terrain.GetComponent<TerrainCollider>();
            if (collider) { Undo.RecordObject(collider, "Assign painted TerrainData collider"); collider.terrainData = data; EditorUtility.SetDirty(collider); }
            EditorUtility.SetDirty(terrain);
            AssetDatabase.SaveAssets();
            EditorUtility.DisplayDialog("Done", "New TerrainData created at:\n" + target + "\nSave scene with Ctrl+S. Original TerrainData was not changed.", "OK");
        }
        catch (Exception ex) { Debug.LogException(ex); EditorUtility.DisplayDialog("Paint failed", ex.Message, "OK"); }
    }
}
#endif
