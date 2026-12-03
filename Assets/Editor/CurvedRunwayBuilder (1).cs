#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class CurvedRunwayBuilder
{
    const string RootName = "CurvedRunway_Generated";
    const string Folder = "Assets/_Project/GeneratedCurvedRunway";
    const float Length = 180f;
    const float Width = 26f;
    const float Bend = 14f; // Increase carefully: 8 = easy, 14 = medium, 20 = harder.
    const int Steps = 120;

    [MenuItem("Tools/Bush Pilot/Build Curved Destination Runway")]
    public static void Build()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Stop Play Mode", "Stop Play Mode before editing the runway.", "OK");
            return;
        }
        Transform runway = Find("Runway_Destination");
        if (runway == null)
        {
            EditorUtility.DisplayDialog("Runway missing", "Open Mission01_TrainingValley and try again.", "OK");
            return;
        }

        Transform surface = runway.Find("RunwaySurface");
        if (surface == null)
        {
            EditorUtility.DisplayDialog("Surface missing", "Could not locate RunwaySurface under Runway_Destination.", "OK");
            return;
        }

        float topY = surface.localPosition.y + surface.localScale.y * 0.5f + 0.025f;
        Transform previous = runway.Find(RootName);
        if (previous != null) Object.DestroyImmediate(previous.gameObject);

        EnsureFolder("Assets/_Project");
        EnsureFolder(Folder);
        Material asphalt = GetMaterial("Curved_Asphalt", new Color(.115f, .135f, .16f), false);
        Material white = GetMaterial("Curved_White", new Color(.94f, .96f, .91f), false);
        Material yellow = GetMaterial("Curved_Yellow", new Color(1f, .75f, .18f), false);
        Material blueLight = GetMaterial("Curved_LightBlue", new Color(.05f, .55f, 1f), true);

        GameObject root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Create curved runway");
        root.transform.SetParent(runway, false);
        root.transform.localPosition = Vector3.zero;
        root.transform.localRotation = Quaternion.identity;
        root.transform.localScale = Vector3.one;

        Mesh roadMesh = CreateRoadMesh(topY);
        SaveMesh("Curved_SurfaceMesh", roadMesh);
        GameObject road = new GameObject("CurvedRunwaySurface");
        road.transform.SetParent(root.transform, false);
        road.AddComponent<MeshFilter>().sharedMesh = roadMesh;
        road.AddComponent<MeshRenderer>().sharedMaterial = asphalt;
        road.AddComponent<MeshCollider>().sharedMesh = roadMesh; // LandingDetector finds LandingZone on its parent.

        // Left and right solid side-lines.
        Mesh edges = CreateMarks(topY + .035f, 0);
        SaveMesh("Curved_EdgeLines", edges);
        AddVisualMesh(root.transform, "Runway_WhiteEdgeLines", edges, white);

        // Dashed yellow middle line, deliberately raised to avoid z-fighting.
        Mesh center = CreateMarks(topY + .045f, 1);
        SaveMesh("Curved_CenterDashes", center);
        AddVisualMesh(root.transform, "Runway_CenterDashes", center, yellow);

        // Glowing-looking blue edge markers. No colliders, so they don't obstruct landing.
        for (int i = 0; i <= 18; i++)
        {
            float t = i / 18f;
            Vector3 middle = Point(t, topY + .13f);
            Vector3 side = Side(t);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                GameObject light = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                light.name = "EdgeLight_" + i + "_" + sign;
                light.transform.SetParent(root.transform, false);
                light.transform.localPosition = middle + side * (sign * (Width * .5f + 1.5f));
                light.transform.localScale = Vector3.one * .43f;
                light.GetComponent<Renderer>().sharedMaterial = blueLight;
                Object.DestroyImmediate(light.GetComponent<Collider>());
            }
        }

        // Hide ONLY the original flat surface and its stripes; keep LandingZone and other airport objects.
        foreach (Transform child in runway)
        {
            if (child == root.transform) continue;
            if (child.name == "RunwaySurface" || child.name.StartsWith("Stripe_"))
            {
                Undo.RecordObject(child.gameObject, "Hide old straight runway");
                child.gameObject.SetActive(false);
            }
        }
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Selection.activeGameObject = root;
        EditorUtility.DisplayDialog("Done", "Curved runway generated. Save scene (Ctrl+S), then test approach and touchdown.", "OK");
    }

    [MenuItem("Tools/Bush Pilot/Restore Straight Destination Runway")]
    public static void Restore()
    {
        if (Application.isPlaying) return;
        Transform runway = Find("Runway_Destination");
        if (runway == null) return;
        Transform generated = runway.Find(RootName);
        if (generated != null) Object.DestroyImmediate(generated.gameObject);
        foreach (Transform child in runway)
            if (child.name == "RunwaySurface" || child.name.StartsWith("Stripe_"))
            {
                Undo.RecordObject(child.gameObject, "Restore old runway");
                child.gameObject.SetActive(true);
            }
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
    }

    static Transform Find(string name)
    {
        foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
        return null;
    }

    static Vector3 Point(float t, float y)
    {
        float a = Mathf.Sin(Mathf.PI * t);
        float x = Bend * a * a; // Smooth curve with a straight tangent at both ends.
        return new Vector3(x, y, (t - .5f) * Length);
    }

    static Vector3 Side(float t)
    {
        float a = Mathf.PI * t;
        float dx = Bend * Mathf.PI * Mathf.Sin(2f * a) / Length;
        return new Vector3(1f, 0f, -dx).normalized;
    }

    static Mesh CreateRoadMesh(float y)
    {
        var verts = new List<Vector3>(); var uv = new List<Vector2>(); var triangles = new List<int>();
        for (int i = 0; i <= Steps; i++)
        {
            float t = i / (float)Steps;
            Vector3 mid = Point(t, y), side = Side(t);
            verts.Add(mid - side * Width * .5f);
            verts.Add(mid + side * Width * .5f);
            uv.Add(new Vector2(0f, t * 10f)); uv.Add(new Vector2(1f, t * 10f));
            if (i == 0) continue;
            int p = (i - 1) * 2;
            triangles.Add(p); triangles.Add(p + 2); triangles.Add(p + 1);
            triangles.Add(p + 1); triangles.Add(p + 2); triangles.Add(p + 3);
        }
        Mesh m = new Mesh { name = "CurvedSurface" };
        m.SetVertices(verts); m.SetUVs(0, uv); m.SetTriangles(triangles, 0);
        m.RecalculateNormals(); m.RecalculateBounds(); return m;
    }

    static Mesh CreateMarks(float y, int style)
    {
        var verts = new List<Vector3>(); var triangles = new List<int>();
        if (style == 0)
        {
            for (int i = 0; i < Steps; i++)
            {
                float t0 = i / (float)Steps, t1 = (i + 1f) / Steps;
                AddQuad(verts, triangles, t0, t1, -Width * .5f + .7f, .22f, y);
                AddQuad(verts, triangles, t0, t1, Width * .5f - .7f, .22f, y);
            }
        }
        else
        {
            for (int i = 0; i < 16; i++)
            {
                float t0 = (i + .12f) / 16f, t1 = (i + .65f) / 16f;
                AddQuad(verts, triangles, t0, t1, 0, .30f, y);
            }
        }
        Mesh m = new Mesh { name = style == 0 ? "EdgeLines" : "CenterDashes" };
        m.SetVertices(verts); m.SetTriangles(triangles, 0);
        m.RecalculateNormals(); m.RecalculateBounds(); return m;
    }

    static void AddQuad(List<Vector3> verts, List<int> tris, float t0, float t1, float offset, float halfWidth, float y)
    {
        int n = verts.Count;
        Vector3 a = Point(t0, y), b = Point(t1, y);
        Vector3 sa = Side(t0), sb = Side(t1);
        verts.Add(a + sa * (offset - halfWidth));
        verts.Add(a + sa * (offset + halfWidth));
        verts.Add(b + sb * (offset - halfWidth));
        verts.Add(b + sb * (offset + halfWidth));
        tris.Add(n); tris.Add(n + 2); tris.Add(n + 1);
        tris.Add(n + 1); tris.Add(n + 2); tris.Add(n + 3);
    }

    static void AddVisualMesh(Transform parent, string name, Mesh mesh, Material material)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = material;
    }

    static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder)) return;
        int slash = folder.LastIndexOf('/');
        AssetDatabase.CreateFolder(folder.Substring(0, slash), folder.Substring(slash + 1));
    }

    static void SaveMesh(string name, Mesh mesh)
    {
        string path = Folder + "/" + name + ".asset";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(mesh, path);
    }

    static Material GetMaterial(string name, Color color, bool emissive)
    {
        string path = Folder + "/" + name + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            mat = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.color = color;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (emissive)
        {
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", color * 2.5f);
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }
}
#endif
