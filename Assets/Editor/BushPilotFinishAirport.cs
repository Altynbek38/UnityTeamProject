#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using System.Collections.Generic;

// Editor-only. Designed for Mission01_TrainingValley. Does not edit TerrainData or the flight scripts.
public class BushPilotFinishAirport : EditorWindow
{
    const string RootName = "M2_Destination_Airport";
    bool moveExistingTower = true;
    bool createCargo = true;
    bool addColliders = true;
    bool buildHangar = true;
    Terrain sceneTerrain;
    Transform destination;
    Transform hangar;
    Transform tower;

    [MenuItem("Tools/Bush Pilot/Milestone 2 - Finish Airport")]
    public static void Open() { GetWindow<BushPilotFinishAirport>("Finish Airport M2").minSize = new Vector2(430, 370); }

    void OnEnable() { Refresh(); }
    void Refresh()
    {
        sceneTerrain = Object.FindAnyObjectByType<Terrain>();
        destination = FindScene("Runway_Destination");
        hangar = FindScene("Hangar");
        tower = FindScene("Airport_ControlTower 2");
    }
    static Transform FindScene(string name)
    {
        foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            var trs = root.GetComponentsInChildren<Transform>(true);
            foreach (var t in trs) if (t.name == name) return t;
        }
        return null;
    }
    void OnGUI()
    {
        EditorGUILayout.HelpBox("Use in edit mode only. Adds destination scenery beside runway. Current Terrain, flight systems, checkpoints, and UI are untouched. Save/checkpoint the team project first.", MessageType.Info);
        if (SceneManager.GetActiveScene().name != "Mission01_TrainingValley")
            EditorGUILayout.HelpBox("Open Mission01_TrainingValley first!", MessageType.Warning);
        if (GUILayout.Button("Refresh scene references")) Refresh();
        sceneTerrain = (Terrain)EditorGUILayout.ObjectField("Terrain", sceneTerrain, typeof(Terrain), true);
        destination = (Transform)EditorGUILayout.ObjectField("Destination runway", destination, typeof(Transform), true);
        hangar = (Transform)EditorGUILayout.ObjectField("Original Hangar", hangar, typeof(Transform), true);
        tower = (Transform)EditorGUILayout.ObjectField("Tower 2 to move", tower, typeof(Transform), true);
        EditorGUILayout.Space(10);
        buildHangar = EditorGUILayout.ToggleLeft("Clone existing hangar at destination", buildHangar);
        moveExistingTower = EditorGUILayout.ToggleLeft("Move existing Tower 2 beside destination", moveExistingTower);
        createCargo = EditorGUILayout.ToggleLeft("Add decorative containers and cargo", createCargo);
        addColliders = EditorGUILayout.ToggleLeft("Add building colliders if missing", addColliders);
        EditorGUILayout.Space(10);
        using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || destination == null || sceneTerrain == null || (buildHangar && hangar == null) || (moveExistingTower && tower == null)))
        {
            if (GUILayout.Button("BUILD DESTINATION AIRPORT", GUILayout.Height(38))) Build();
        }
        if (GUILayout.Button("REMOVE GENERATED DESTINATION DECOR")) Remove();
        EditorGUILayout.HelpBox("A second click will rebuild the generated decoration (no duplicate). Tower movement is Undo-able with Ctrl+Z immediately after building. The removal button does not move Tower 2 back.", MessageType.None);
    }
    float GroundY(float x, float z)
    {
        return sceneTerrain.SampleHeight(new Vector3(x, 0, z)) + sceneTerrain.transform.position.y;
    }
    static float BottomOffset(GameObject obj)
    {
        var renderers = obj.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return 0;
        float bottom = float.PositiveInfinity;
        foreach (var r in renderers) bottom = Mathf.Min(bottom, r.bounds.min.y);
        return obj.transform.position.y - bottom;
    }
    void PlaceToGround(GameObject obj, float x, float z, float gap = 0f)
    {
        float offset = BottomOffset(obj);
        obj.transform.position = new Vector3(x, GroundY(x, z) + gap + offset, z);
    }
    static void EnsureCollider(GameObject g)
    {
        if (g.GetComponentInChildren<Collider>(true) != null) return;
        var renderers = g.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return;
        Bounds b = renderers[0].bounds;
        foreach(var r in renderers) b.Encapsulate(r.bounds);
        Vector3[] pts = new Vector3[8]; int k=0;
        foreach(int ix in new[]{-1,1}) foreach(int iy in new[]{-1,1}) foreach(int iz in new[]{-1,1})
            pts[k++] = g.transform.InverseTransformPoint(b.center + Vector3.Scale(b.extents,new Vector3(ix,iy,iz)));
        var box = Undo.AddComponent<BoxCollider>(g);
        var local = new Bounds(pts[0], Vector3.zero);
        foreach(var p in pts) local.Encapsulate(p);
        box.center = local.center; box.size = local.size;
    }
    static Material Mat(string name, Color col, bool metallic=false)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material m = new Material(shader) { name = name };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
        else m.color = col;
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", metallic ? 0.42f : 0.2f);
        return m;
    }
    static GameObject Primitive(Transform parent, string name, PrimitiveType type, Vector3 position, Vector3 scale, Material material)
    {
        var go = GameObject.CreatePrimitive(type);
        Undo.RegisterCreatedObjectUndo(go, "M2 airport scenery");
        go.name = name;
        go.transform.SetParent(parent, true);
        go.transform.position = position; go.transform.localScale = scale;
        var renderer = go.GetComponent<Renderer>();
        if (renderer) renderer.sharedMaterial = material;
        // Decoration colliders are disabled so the mission physics is not accidentally altered.
        var collider = go.GetComponent<Collider>(); if (collider) Object.DestroyImmediate(collider);
        return go;
    }
    void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!EditorUtility.DisplayDialog("Build destination scenery", "Make sure you saved the scene / committed a safe checkpoint. Continue?", "Build", "Cancel")) return;
        Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("M2 destination scenery");
        var old = FindScene(RootName); if (old) Undo.DestroyObjectImmediate(old.gameObject);
        var parent = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(parent, "M2 destination scenery");
        // Coordinates based on user-provided scene: Runway_Destination ~ (120, 0.2, 1650).
        Vector3 d = destination.position;
        if (buildHangar && hangar)
        {
            GameObject copy = Object.Instantiate(hangar.gameObject);
            copy.name = "M2_Hangar_Finish";
            Undo.RegisterCreatedObjectUndo(copy, "M2 finish hangar");
            copy.transform.SetParent(parent.transform, true);
            PlaceToGround(copy, d.x - 67f, d.z, 0.02f);
            if (addColliders) EnsureCollider(copy);
        }
        if (moveExistingTower && tower)
        {
            Undo.RecordObject(tower, "Move Tower 2 to destination");
            Undo.RecordObject(tower.gameObject, "Move Tower 2 to destination");
            PlaceToGround(tower.gameObject, d.x + 82f, d.z, 0.02f);
            if (addColliders) EnsureCollider(tower.gameObject);
        }
        if (createCargo)
        {
            var freight = new GameObject("M2_Cargo_Yard"); Undo.RegisterCreatedObjectUndo(freight, "Cargo yard"); freight.transform.SetParent(parent.transform, true);
            var blue = Mat("M2 container ocean blue", new Color(.13f,.32f,.40f));
            var red = Mat("M2 container brick red",new Color(.45f,.19f,.15f));
            var sand = Mat("M2 warm cargo",new Color(.49f,.38f,.22f));
            var wood = Mat("M2 crate wood",new Color(.40f,.26f,.13f));
            var trim = Mat("M2 container stripes",new Color(.67f,.68f,.62f),true);
            var dark = Mat("M2 rubber",new Color(.08f,.10f,.11f));
            // Place containers on hangar side, behind finish threshold; away from the runway centerline.
            float[][] spots = { new[]{d.x-69f,d.z+38f},new[]{d.x-69f,d.z+53f},new[]{d.x-49f,d.z+53f} };
            Material[] mats={blue,red,sand};
            for(int i=0;i<spots.Length;i++)
            {
                float x=spots[i][0],z=spots[i][1], y=GroundY(x,z);
                Primitive(freight.transform,"ShippingContainer_"+(i+1),PrimitiveType.Cube,new Vector3(x,y+1.3f,z),new Vector3(5.8f,2.6f,12f),mats[i]);
                for(int stripe=0;stripe<4;stripe++)
                    Primitive(freight.transform,"ContainerPanel_"+i+"_"+stripe,PrimitiveType.Cube,new Vector3(x+2.94f,y+1.3f,z-4.1f+stripe*2.75f),new Vector3(.07f,2.3f,.12f),trim);
            }
            for(int i=0;i<11;i++)
            {
                float x=d.x-54f+(i%4)*3.1f, z=d.z-36f+(i/4)*3.4f, s=1.3f+(i%3)*.36f;
                Primitive(freight.transform,"WoodenCrate_"+(i+1),PrimitiveType.Cube,new Vector3(x,GroundY(x,z)+s*.5f,z),Vector3.one*s,wood);
            }
            for(int i=0;i<6;i++)
            {
                float x=d.x-43f+(i%3)*2.4f,z=d.z+31f+(i/3)*2.4f;
                Primitive(freight.transform,"CargoBarrel_"+(i+1),PrimitiveType.Cylinder,new Vector3(x,GroundY(x,z)+.55f,z),new Vector3(.50f,.55f,.50f),i%2==0?blue:dark);
            }
        }
        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Selection.activeGameObject=parent;
        EditorUtility.DisplayDialog("Destination created", "Inspect the new hangar / containers in Scene view. Test the final approach in Play Mode before pushing to Git.", "OK");
    }
    void Remove()
    {
        var old=FindScene(RootName);
        if (old) { Undo.DestroyObjectImmediate(old.gameObject); EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene()); }
    }
}
#endif
