#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Optional, editor-only visual polish for Mission01_TrainingValley.
/// Never touches plane, checkpoints, runways, towers, or gameplay scripts.</summary>
public class BushPilotVisualUpgrade : EditorWindow
{
    const string Root = "M2_Premium_Nature";
    const string Folder = "Assets/_Project/VisualUpgrade";
    const string Generated = Folder + "/Generated";
    const string HudRoot = "M2_Visual_UI";
    Terrain selectedTerrain;

    [MenuItem("Tools/Bush Pilot/Visual Upgrade - Landscape and UI")]
    static void Open() { GetWindow<BushPilotVisualUpgrade>(false, "Bush Pilot Visual Upgrade").Show(); }

    void OnEnable() { selectedTerrain = UnityEngine.Object.FindFirstObjectByType<Terrain>(); }
    void OnGUI()
    {
        EditorGUILayout.LabelField("BUSH PILOT / MILESTONE 2", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Use on Mission01_TrainingValley with Play Mode OFF. Saves NEW TerrainData; original remains intact. Save scene before using. Commit the entire Assets/_Project/VisualUpgrade folder.", MessageType.Info);
        selectedTerrain = (Terrain)EditorGUILayout.ObjectField("Terrain", selectedTerrain, typeof(Terrain), true);
        GUILayout.Space(8);
        if (GUILayout.Button("1  Paint Alpine Grass + Rock + Paths", GUILayout.Height(38))) Paint();
        if (GUILayout.Button("2  Replace Simple Trees with Richer Forest", GUILayout.Height(38))) Nature();
        if (GUILayout.Button("3  Add Minimal Flight UI Overlay (optional)", GUILayout.Height(38))) Hud();
        if (GUILayout.Button("Remove New Forest", GUILayout.Height(28))) Remove(Root);
        if (GUILayout.Button("Remove New UI Overlay", GUILayout.Height(28))) Remove(HudRoot);
        EditorGUILayout.HelpBox("This UI is decorative and does not show fake aircraft telemetry. Your existing cockpit gauges remain unchanged. If the old M2_Route_Nature trees remain, disable that object yourself after generating the new forest.", MessageType.None);
    }
    static bool Check()
    {
        if (Application.isPlaying) { EditorUtility.DisplayDialog("Stop Play", "Exit Play Mode first.", "OK"); return false; }
        if (SceneManager.GetActiveScene().name != "Mission01_TrainingValley") { EditorUtility.DisplayDialog("Wrong scene", "Open Mission01_TrainingValley first.", "OK"); return false; }
        return true;
    }
    static void Ensure(string p)
    {
        if (AssetDatabase.IsValidFolder(p)) return;
        int i = p.LastIndexOf('/'); string parent=p.Substring(0,i);
        if (!AssetDatabase.IsValidFolder(parent)) Ensure(parent);
        AssetDatabase.CreateFolder(parent, p.Substring(i+1));
    }
    void Paint()
    {
        if (!Check()) return;
        if (!selectedTerrain || !selectedTerrain.terrainData) { EditorUtility.DisplayDialog("Missing Terrain", "Assign Terrain.", "OK"); return; }
        string[] names = {"Alpine_Meadow_Grass", "Forest_Moss_Grass", "Mountain_Rock_Grey", "Mountain_Dirt_Path"};
        Texture2D[] textures = new Texture2D[4];
        for(int i=0;i<4;i++)
        {
            string p=Folder+"/Textures/"+names[i]+".png";
            textures[i]=AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            if (!textures[i]) {EditorUtility.DisplayDialog("Missing texture", "Couldn't find "+p+". Import the WHOLE Assets folder from the ZIP.", "OK");return;}
        }
        if(!EditorUtility.DisplayDialog("Apply landscape?", "A NEW terrain data copy and four new layers will be created. The original terrain asset is preserved. Existing painted data on the active Terrain will be replaced visually. Continue?", "Apply", "Cancel")) return;
        Ensure(Generated);
        TerrainData old = selectedTerrain.terrainData;
        TerrainData td = Instantiate(old);
        td.name="M2_Alpine_TerrainData";
        string dataPath=AssetDatabase.GenerateUniqueAssetPath(Generated+"/M2_Alpine_TerrainData.asset");
        AssetDatabase.CreateAsset(td,dataPath);
        TerrainLayer[] layers=new TerrainLayer[4];
        for(int i=0;i<4;i++)
        {
            TerrainLayer l=new TerrainLayer();
            l.name="M2_"+names[i];
            l.diffuseTexture=textures[i];
            l.tileSize=new Vector2(i==2 ? 22 : 16, i==2 ? 22 : 16);
            layers[i]=l;
            AssetDatabase.CreateAsset(l, AssetDatabase.GenerateUniqueAssetPath(Generated+"/"+l.name+".terrainlayer"));
        }
        td.terrainLayers=layers;
        int w=td.alphamapWidth,h=td.alphamapHeight;
        var weights=new float[h,w,4];
        Vector3 origin=selectedTerrain.transform.position; Vector3 size=td.size;
        for(int y=0;y<h;y++)
        {
            float nz=(float)y/(h-1), wz=origin.z+nz*size.z;
            for(int x=0;x<w;x++)
            {
                float nx=(float)x/(w-1), wx=origin.x+nx*size.x;
                float ht=td.GetInterpolatedHeight(nx,nz)+origin.y;
                float slope=td.GetSteepness(nx,nz);
                float irregular=Mathf.PerlinNoise(wx*.012f,wz*.013f);
                float rocky=Mathf.Clamp01((slope-19f)/24f);
                rocky=Mathf.Max(rocky, Mathf.Clamp01((ht-55f)/60f));
                rocky=Mathf.Clamp01(rocky*(.86f+.20f*irregular));
                float forest=Mathf.Clamp01((irregular-.44f)*1.9f)*(.5f-rocky*.2f);
                float dirt=0f;
                // Road shoulder areas only, not directly under runway: x/z world coordinates.
                float start=Mathf.Sqrt(Mathf.Pow((wx+70f)/85f,2)+Mathf.Pow(wz/145f,2));
                float end=Mathf.Sqrt(Mathf.Pow((wx-50f)/110f,2)+Mathf.Pow((wz-1650f)/145f,2));
                dirt=Mathf.Max(1f-Mathf.SmoothStep(.42f,1.05f,start),1f-Mathf.SmoothStep(.42f,1.05f,end))*.48f;
                dirt*=1f-rocky;
                float grass=Mathf.Max(.03f,1-rocky-forest-dirt);
                float total=grass+forest+rocky+dirt;
                weights[y,x,0]=grass/total;
                weights[y,x,1]=forest/total;
                weights[y,x,2]=rocky/total;
                weights[y,x,3]=dirt/total;
            }
        }
        td.SetAlphamaps(0,0,weights);
        Undo.RecordObject(selectedTerrain,"Apply M2 Alpine Terrain");
        TerrainCollider oldCollider = selectedTerrain.GetComponent<TerrainCollider>();
        if(oldCollider) Undo.RecordObject(oldCollider,"Apply M2 Terrain Collider");
        selectedTerrain.terrainData=td;
        TerrainCollider tc=selectedTerrain.GetComponent<TerrainCollider>(); if(tc)tc.terrainData=td;
        AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorUtility.DisplayDialog("Landscape updated", "Alpine grass, forest grass, grey rock and dirt are ready. Original TerrainData is preserved. Save scene Ctrl+S.", "OK");
    }
    static float RouteX(float z)
    {
        float[] zz={0,340,700,1060,1380,1650},xx={0,0,35,95,110,120};
        for(int k=1;k<zz.Length;k++) if(z<=zz[k]) return Mathf.Lerp(xx[k-1],xx[k],Mathf.InverseLerp(zz[k-1],zz[k],z));
        return 120;
    }
    static Material MakeMat(string name, Color c)
    {
        string path=Generated+"/"+name+".mat";
        Material old=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(old) return old;
        Shader s=Shader.Find("Universal Render Pipeline/Lit"); if(!s)s=Shader.Find("Standard");
        Material m=new Material(s);m.name=name;
        if(m.HasProperty("_BaseColor"))m.SetColor("_BaseColor",c);
        if(m.HasProperty("_Color"))m.SetColor("_Color",c);
        if(m.HasProperty("_Smoothness"))m.SetFloat("_Smoothness",0f);
        AssetDatabase.CreateAsset(m,path);return m;
    }
    static GameObject Primitive(PrimitiveType kind,Transform parent,string name,Material mat,Vector3 p,Vector3 s)
    {
        GameObject o=GameObject.CreatePrimitive(kind);o.name=name;o.transform.SetParent(parent,false);
        o.transform.localPosition=p;o.transform.localScale=s;
        o.GetComponent<MeshRenderer>().sharedMaterial=mat;
        Collider c=o.GetComponent<Collider>();if(c)DestroyImmediate(c);
        return o;
    }
    void Nature()
    {
        if(!Check())return;
        Terrain terrain=selectedTerrain?selectedTerrain:UnityEngine.Object.FindFirstObjectByType<Terrain>();
        if(!terrain){EditorUtility.DisplayDialog("No Terrain","Select Terrain first.","OK");return;}
        GameObject previous=GameObject.Find(Root);
        if(previous && !EditorUtility.DisplayDialog("Replace new forest?", "The existing M2_Premium_Nature will be replaced. Other objects stay untouched.","Replace","Cancel"))return;
        Ensure(Generated);
        Material[] needle={MakeMat("Forest_Pine_01",new Color(.10f,.26f,.17f)),MakeMat("Forest_Pine_02",new Color(.14f,.32f,.20f)),MakeMat("Forest_Pine_03",new Color(.18f,.36f,.25f)),MakeMat("Forest_Pine_04",new Color(.18f,.32f,.29f))};
        Material trunk=MakeMat("Forest_Trunk",new Color(.30f,.23f,.17f));
        Material[] rocks={MakeMat("Rock_Slate",new Color(.34f,.37f,.36f)),MakeMat("Rock_Warm",new Color(.43f,.42f,.37f))};
        if(previous)Undo.DestroyObjectImmediate(previous);
        GameObject root=new GameObject(Root);Undo.RegisterCreatedObjectUndo(root,"M2 new forest");
        var rng=new System.Random(20261201);
        int trees=0, shrubs=0, stones=0;
        Vector3 p=terrain.transform.position, size=terrain.terrainData.size;
        for(int attempt=0;attempt<2600 && trees<450;attempt++)
        {
            float z=90+(float)rng.NextDouble()*1490;
            float side=rng.Next(2)==0?-1:1;
            float x=RouteX(z)+side*(106+(float)rng.NextDouble()*370);
            if(x<p.x+15||x>p.x+size.x-15||z<p.z+15||z>p.z+size.z-15)continue;
            // Avoid both runways, approach lanes, existing aviation assets.
            if(z<205 && Mathf.Abs(x)<245)continue;
            if(z>1435 && Mathf.Abs(x-120)<245)continue;
            float nx=(x-p.x)/size.x,nz=(z-p.z)/size.z;
            float height=terrain.SampleHeight(new Vector3(x,0,z))+p.y;
            if(terrain.terrainData.GetSteepness(nx,nz)>35||height>100)continue;
            float h=10+(float)rng.NextDouble()*14;
            GameObject tree=new GameObject("Alpine_Pine_"+(++trees).ToString("000"));tree.transform.SetParent(root.transform);
            tree.transform.position=new Vector3(x,height,z);tree.transform.rotation=Quaternion.Euler(0,(float)rng.NextDouble()*360,0);
            Material m=needle[rng.Next(needle.Length)];
            Primitive(PrimitiveType.Cylinder,tree.transform,"Trunk",trunk,new Vector3(0,h*.30f,0),new Vector3(h*.07f,h*.30f,h*.07f));
            for(int k=0;k<4;k++)
            {
                float r=h*(.34f-k*.06f);
                // Use 8-sided cone saved as a mesh (fast and low poly).
                GameObject crown=new GameObject("Pine_Tier_"+k);crown.transform.SetParent(tree.transform,false);
                crown.transform.localPosition=new Vector3(0,h*(.31f+k*.16f),0);
                crown.transform.localScale=new Vector3(r,h*.34f,r);
                crown.AddComponent<MeshFilter>().sharedMesh=ConeAsset();
                crown.AddComponent<MeshRenderer>().sharedMaterial=m;
            }
        }
        for(int attempt=0;attempt<1300 && shrubs<150;attempt++)
        {
            float z=80+(float)rng.NextDouble()*1530;float x=RouteX(z)+(rng.Next(2)==0?-1:1)*(85+(float)rng.NextDouble()*330);
            if(x<p.x+15||x>p.x+size.x-15||z<p.z+15||z>p.z+size.z-15)continue;
            if(z<205&&Mathf.Abs(x)<240 || z>1435&&Mathf.Abs(x-120)<240)continue;
            float nx=(x-p.x)/size.x,nz=(z-p.z)/size.z;
            if(terrain.terrainData.GetSteepness(nx,nz)>29)continue;
            float y=terrain.SampleHeight(new Vector3(x,0,z))+p.y;
            if(y>85)continue;
            float scale=1.2f+(float)rng.NextDouble()*1.6f;
            Primitive(PrimitiveType.Sphere,root.transform,"Ground_Bush_"+(++shrubs),needle[rng.Next(needle.Length)],new Vector3(x,y+scale*.4f,z),new Vector3(scale*1.6f,scale*.8f,scale*1.3f));
        }
        for(int attempt=0;attempt<600 && stones<70;attempt++)
        {
            float z=100+(float)rng.NextDouble()*1470;float x=RouteX(z)+(rng.Next(2)==0?-1:1)*(110+(float)rng.NextDouble()*360);
            if(x<p.x+15||x>p.x+size.x-15||z<p.z+15||z>p.z+size.z-15)continue;
            if(z<205&&Mathf.Abs(x)<240 || z>1435&&Mathf.Abs(x-120)<240)continue;
            float nx=(x-p.x)/size.x,nz=(z-p.z)/size.z;
            if(terrain.terrainData.GetSteepness(nx,nz)>35)continue;
            float y=terrain.SampleHeight(new Vector3(x,0,z))+p.y;
            if(y>95)continue;
            float sc=1.7f+(float)rng.NextDouble()*3.8f;
            Primitive(PrimitiveType.Sphere,root.transform,"Boulder_"+(++stones),rocks[rng.Next(rocks.Length)],new Vector3(x,y+.18f*sc,z),new Vector3(sc,sc*.48f,sc*.74f));
        }
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());AssetDatabase.SaveAssets();
        Selection.activeGameObject=root;
        EditorUtility.DisplayDialog("Forest ready",$"Added {trees} trees, {shrubs} shrubs and {stones} boulders. Disable old M2_Route_Nature in Hierarchy so the two sets do not overlap. Save Ctrl+S.","OK");
    }
    static Mesh _cone;
    static Mesh ConeAsset()
    {
        if(_cone)return _cone;
        string path=Generated+"/Pine_Cone.mesh";
        _cone=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(_cone)return _cone;
        List<Vector3> v=new List<Vector3>();List<int> tris=new List<int>();
        for(int i=0;i<9;i++)
        {
            float a=i*2*Mathf.PI/9,b=(i+1)*2*Mathf.PI/9;
            int k=v.Count;v.Add(new Vector3(Mathf.Cos(a),0,Mathf.Sin(a)));v.Add(new Vector3(0,1,0));v.Add(new Vector3(Mathf.Cos(b),0,Mathf.Sin(b)));
            tris.Add(k);tris.Add(k+1);tris.Add(k+2);
        }
        _cone=new Mesh();_cone.name="M2_Pine_Cone";_cone.SetVertices(v);_cone.SetTriangles(tris,0);_cone.RecalculateNormals();
        AssetDatabase.CreateAsset(_cone,path);return _cone;
    }
    void Hud()
    {
        if(!Check())return;
        if(GameObject.Find(HudRoot) && !EditorUtility.DisplayDialog("Replace UI?","Recreate existing M2_Visual_UI?","Replace","Cancel"))return;
        RemoveQuiet(HudRoot);
        GameObject baseGO=new GameObject(HudRoot,typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
        Undo.RegisterCreatedObjectUndo(baseGO,"M2 UI overlay");
        Canvas canvas=baseGO.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=40;
        CanvasScaler scaler=baseGO.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1920,1080);scaler.matchWidthOrHeight=.5f;
        // Top translucent bar, away from existing analogue gauges.
        Panel(baseGO.transform,"TopBar",new Color(.045f,.10f,.13f,.74f),new Vector2(0,1),new Vector2(1,1),new Vector2(0,-86),new Vector2(0,0));
        Label(baseGO.transform,"Title","BUSH PILOT  /  SKYWAY DELIVERIES",new Vector2(0,1),new Vector2(34,-19),new Vector2(660,42),27,FontStyle.Bold,new Color(.95f,.97f,.96f));
        Label(baseGO.transform,"Location","TRAINING FLIGHT     ·     MOUNTAIN VALLEY",new Vector2(1,1),new Vector2(-35,-25),new Vector2(615,35),20,FontStyle.Normal,new Color(.73f,.91f,.83f),TextAnchor.MiddleRight);
        Panel(baseGO.transform,"BottomHint",new Color(.045f,.10f,.13f,.73f),new Vector2(1,0),new Vector2(1,0),new Vector2(-535,20),new Vector2(-30,67));
        Label(baseGO.transform,"ControlHint","V  FLAPS      C  CAMERA",new Vector2(1,0),new Vector2(-40,27),new Vector2(485,47),21,FontStyle.Bold,new Color(.91f,.93f,.86f),TextAnchor.MiddleCenter);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());Selection.activeGameObject=baseGO;
        EditorUtility.DisplayDialog("UI overlay created","Added a subtle title/control overlay. It intentionally does not invent altitude, speed or checkpoint values. Existing flight instruments remain untouched. If it overlaps your HUD, disable M2_Visual_UI.","OK");
    }
    static RectTransform Panel(Transform parent,string name,Color color,Vector2 amin,Vector2 amax,Vector2 offMin,Vector2 offMax)
    {
        GameObject obj=new GameObject(name,typeof(RectTransform),typeof(Image));obj.transform.SetParent(parent,false);
        RectTransform rect=obj.GetComponent<RectTransform>();rect.anchorMin=amin;rect.anchorMax=amax;rect.offsetMin=offMin;rect.offsetMax=offMax;
        Image img=obj.GetComponent<Image>();img.color=color;img.raycastTarget=false;return rect;
    }
    static void Label(Transform parent,string name,string value,Vector2 pivotAnchor,Vector2 pos,Vector2 dims,int size,FontStyle weight,Color color,TextAnchor align=TextAnchor.MiddleLeft)
    {
        GameObject obj=new GameObject(name,typeof(RectTransform),typeof(Text));obj.transform.SetParent(parent,false);
        RectTransform rect=obj.GetComponent<RectTransform>();rect.anchorMin=pivotAnchor;rect.anchorMax=pivotAnchor;rect.pivot=pivotAnchor;
        rect.anchoredPosition=pos;rect.sizeDelta=dims;
        Text text=obj.GetComponent<Text>();text.font=Font.CreateDynamicFontFromOSFont("Arial",size);text.text=value;text.fontSize=size;text.fontStyle=weight;text.color=color;text.alignment=align;text.raycastTarget=false;
    }
    void Remove(string root)
    {
        if(!Check())return;
        RemoveQuiet(root);EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
    }
    static void RemoveQuiet(string root)
    {
        var old=GameObject.Find(root);if(old)Undo.DestroyObjectImmediate(old);
    }
}
#endif
