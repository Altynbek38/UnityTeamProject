#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Bush Pilot: Skyway Deliveries — Milestone 2.
// Put this file into Assets/Editor/. Run Tools > Bush Pilot > Generate Route Nature.
// Creates decorative, collider-free low-poly nature. Does NOT change terrain data,
// aircraft, runways, landing triggers, checkpoints or existing buildings.
public static class BushPilotNatureGenerator
{
    private const string RootName = "M2_Route_Nature";
    private const string AssetFolder = "Assets/_Project/ThirdParty/M2Nature";
    private const int Seed = 20261130;

    [MenuItem("Tools/Bush Pilot/Generate Route Nature")]
    public static void Generate()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Bush Pilot", "Stop Play Mode before generating decorations.", "OK");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.name.Contains("Mission01_TrainingValley"))
        {
            EditorUtility.DisplayDialog("Wrong scene", "Open Assets/_Project/Scenes/Mission01_TrainingValley first.", "OK");
            return;
        }

        Terrain terrain = Object.FindFirstObjectByType<Terrain>();
        if (terrain == null || terrain.terrainData == null)
        {
            EditorUtility.DisplayDialog("No Terrain", "Enable/select the Terrain in the scene first.", "OK");
            return;
        }
        GameObject previous = GameObject.Find(RootName);
        if (previous != null && !EditorUtility.DisplayDialog("Replace nature?",
            "Existing M2_Route_Nature will be removed and regenerated. Other objects are untouched.", "Replace", "Cancel")) return;

        EnsureFolder("Assets/_Project");
        EnsureFolder("Assets/_Project/ThirdParty");
        EnsureFolder(AssetFolder);
        Material[] greens = {
            MaterialAsset("PineDeep.mat", new Color(.13f,.29f,.19f)),
            MaterialAsset("PineGreen.mat", new Color(.17f,.37f,.23f)),
            MaterialAsset("PineLight.mat", new Color(.23f,.43f,.27f)),
            MaterialAsset("PineBlue.mat", new Color(.18f,.34f,.32f))
        };
        Material bark = MaterialAsset("Bark.mat", new Color(.34f,.25f,.17f));
        Material[] stones = {
            MaterialAsset("RockGrey.mat",new Color(.43f,.45f,.44f)),
            MaterialAsset("RockWarm.mat",new Color(.48f,.44f,.37f)),
            MaterialAsset("RockDark.mat",new Color(.35f,.37f,.35f))
        };
        Mesh cone = MeshAsset("PineCone.mesh", CreateCone(7));
        Mesh rockMesh = MeshAsset("FacetedRock.mesh", CreateRock());

        if (previous != null) Undo.DestroyObjectImmediate(previous);
        GameObject root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Generate Bush Pilot nature");
        GameObject treeParent = new GameObject("Pines_160");
        treeParent.transform.SetParent(root.transform, false);
        GameObject rockParent = new GameObject("Rocks_45");
        rockParent.transform.SetParent(root.transform, false);
        GameObject note = new GameObject("DECOR_ONLY__no_colliders__safe_route_gap");
        note.transform.SetParent(root.transform, false);

        Random.State oldState = Random.state;
        Random.InitState(Seed);
        int treeCount = 0, rockCount = 0;
        // Interleaved groves on both sides of the route.
        // Coordinates anchored to the known mission path x=0..120, z=0..1650.
        float[] groveZ = {180,285,395,505,615,735,845,955,1065,1175,1285,1410,1500};
        float[] distances = {140,205,275};
        List<Vector2> taken = new List<Vector2>();
        for (int g=0; g<groveZ.Length; ++g)
        {
            int side = g%2==0 ? 1 : -1;
            float baseX = RouteX(groveZ[g]) + side*distances[g%distances.Length];
            float baseZ = groveZ[g];
            // 12-13 trees in each grove; usually 160 total.
            int count = g<4 ? 13 : 12;
            for (int k=0; k<count; ++k)
            {
                bool made=false;
                for(int attempt=0; attempt<65 && !made; attempt++)
                {
                    float x=baseX+Random.Range(-38f,38f);
                    float z=baseZ+Random.Range(-46f,46f);
                    if(!Allowed(terrain,x,z,taken,7f)) continue;
                    float y=WorldHeight(terrain,x,z);
                    float h=Random.Range(8f,15f);
                    CreatePine(treeParent.transform,new Vector3(x,y,z),h,
                        greens[Random.Range(0,greens.Length)],bark,cone,treeCount+1);
                    taken.Add(new Vector2(x,z));
                    treeCount++;
                    made=true;
                }
            }
        }
        // Stones cluster mostly by groves but do not obstruct the flight corridor.
        for (int i=0;i<45;i++)
        {
            float z=Random.Range(160f,1500f);
            float x=RouteX(z)+(Random.value>.5f?1f:-1f)*Random.Range(110f,300f);
            if(!Allowed(terrain,x,z,null,0)) continue;
            float y=WorldHeight(terrain,x,z);
            float s=Random.Range(2.1f,5.8f);
            CreateStone(rockParent.transform,new Vector3(x,y-.24f*s,z),
                new Vector3(s,Random.Range(.55f,.94f)*s,s*Random.Range(.7f,1.3f)),
                stones[Random.Range(0,stones.Length)],rockMesh,rockCount+1);
            rockCount++;
        }
        Random.state=oldState;
        EditorUtility.SetDirty(root);
        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();
        Selection.activeGameObject=root;
        EditorGUIUtility.PingObject(root);
        EditorUtility.DisplayDialog("Route nature generated",
            "Created " + treeCount + " low-poly pines and " + rockCount +
            " stones. Runways and checkpoints are kept clear. Save scene (Ctrl+S).\n\n"+
            "To undo: Tools > Bush Pilot > Remove Route Nature.", "OK");
    }

    [MenuItem("Tools/Bush Pilot/Remove Route Nature")]
    public static void Remove()
    {
        if(Application.isPlaying) return;
        GameObject found=GameObject.Find(RootName);
        if(found==null){EditorUtility.DisplayDialog("Bush Pilot","No generated nature found.","OK");return;}
        Undo.DestroyObjectImmediate(found);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log("Bush Pilot: generated nature removed. Reusable materials remain in " + AssetFolder);
    }

    private static float RouteX(float z)
    {
        // Piecewise-linear path through actual checkpoint X,Z coordinates.
        float[] zs={0,340,700,1060,1380,1650};
        float[] xs={0,0,35,95,110,120};
        for(int i=1;i<zs.Length;i++) if(z<=zs[i]) return Mathf.Lerp(xs[i-1],xs[i],Mathf.InverseLerp(zs[i-1],zs[i],z));
        return 120;
    }

    private static bool Allowed(Terrain terrain,float x,float z,List<Vector2> existing,float minDist)
    {
        Vector3 p=terrain.transform.position;
        Vector3 size=terrain.terrainData.size;
        if(x<p.x+20 || x>p.x+size.x-20 || z<p.z+20 || z>p.z+size.z-20) return false;
        if(Mathf.Abs(x-RouteX(z))<95f) return false;
        // Keep both airport zones clear, including approach corridors.
        if(z<185 && Mathf.Abs(x)<240) return false;
        if(z>1470 && Mathf.Abs(x-120)<245) return false;
        float nx=(x-p.x)/size.x, nz=(z-p.z)/size.z;
        if(terrain.terrainData.GetSteepness(nx,nz)>26f) return false;
        // Reject extreme high mountains: props should decorate the valley.
        if(WorldHeight(terrain,x,z)>65f) return false;
        if(existing!=null) for(int i=0;i<existing.Count;i++)
            if((existing[i]-new Vector2(x,z)).sqrMagnitude<minDist*minDist) return false;
        return true;
    }
    private static float WorldHeight(Terrain terrain,float x,float z)
    { return terrain.SampleHeight(new Vector3(x,0,z))+terrain.transform.position.y; }

    private static void CreatePine(Transform parent,Vector3 at,float height,Material leaves,Material bark,Mesh cone,int index)
    {
        GameObject tree=new GameObject("Pine_"+index.ToString("000"));
        tree.transform.SetParent(parent,false);
        tree.transform.position=at;
        tree.transform.rotation=Quaternion.Euler(0,Random.Range(0f,360f),0);
        float radius=height*Random.Range(.24f,.32f);
        // primitive cylinders and shared 7-sided cone mesh keep cost low.
        GameObject trunk=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        trunk.name="Trunk";
        trunk.transform.SetParent(tree.transform,false);
        trunk.transform.localPosition=new Vector3(0,height*.29f,0);
        trunk.transform.localScale=new Vector3(height*.075f,height*.29f,height*.075f);
        trunk.GetComponent<Renderer>().sharedMaterial=bark;
        Object.DestroyImmediate(trunk.GetComponent<Collider>());
        for(int part=0;part<3;part++)
        {
            GameObject crown=new GameObject("Needles_"+(part+1));
            crown.transform.SetParent(tree.transform,false);
            crown.transform.localPosition=new Vector3(0,height*(.38f+part*.19f),0);
            crown.transform.localScale=new Vector3(radius*(1f-part*.19f),height*.43f,radius*(1f-part*.19f));
            crown.AddComponent<MeshFilter>().sharedMesh=cone;
            crown.AddComponent<MeshRenderer>().sharedMaterial=leaves;
        }
    }
    private static void CreateStone(Transform parent,Vector3 at,Vector3 scale,Material mat,Mesh mesh,int index)
    {
        GameObject obj=new GameObject("Rock_"+index.ToString("000"));
        obj.transform.SetParent(parent,false);
        obj.transform.position=at;
        obj.transform.rotation=Quaternion.Euler(0,Random.Range(0f,360f),Random.Range(-12f,12f));
        obj.transform.localScale=scale;
        obj.AddComponent<MeshFilter>().sharedMesh=mesh;
        obj.AddComponent<MeshRenderer>().sharedMaterial=mat;
    }
    private static Mesh CreateCone(int sides)
    {
        List<Vector3> v=new List<Vector3>(); List<int> tris=new List<int>();
        for(int i=0;i<sides;i++)
        {
            float a=i*Mathf.PI*2/sides,b=(i+1)*Mathf.PI*2/sides;
            int n=v.Count;
            v.Add(new Vector3(Mathf.Cos(a),0,Mathf.Sin(a)));
            v.Add(new Vector3(0,1,0));
            v.Add(new Vector3(Mathf.Cos(b),0,Mathf.Sin(b)));
            tris.Add(n);tris.Add(n+1);tris.Add(n+2);
        }
        Mesh mesh=new Mesh();mesh.name="BushPineCone";mesh.SetVertices(v);mesh.SetTriangles(tris,0);
        mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
    }
    private static Mesh CreateRock()
    {
        // 8-faceted octahedron: intentionally stylized low-poly stone.
        Vector3[] p={new Vector3(0,1,0),new Vector3(1,0,0),new Vector3(0,0,1),new Vector3(-1,0,0),
            new Vector3(0,0,-1),new Vector3(0,-.65f,0)};
        int[,] faces={{0,1,2},{0,2,3},{0,3,4},{0,4,1},{5,2,1},{5,3,2},{5,4,3},{5,1,4}};
        var verts=new List<Vector3>();var tris=new List<int>();
        for(int i=0;i<8;i++) {int b=verts.Count;for(int j=0;j<3;j++) verts.Add(p[faces[i,j]]);tris.Add(b);tris.Add(b+1);tris.Add(b+2);}
        Mesh m=new Mesh();m.name="BushFacetedRock";m.SetVertices(verts);m.SetTriangles(tris,0);m.RecalculateNormals();m.RecalculateBounds();return m;
    }
    private static void EnsureFolder(string path)
    {
        if(AssetDatabase.IsValidFolder(path))return;
        int slash=path.LastIndexOf('/');
        string parent=path.Substring(0,slash),name=path.Substring(slash+1);
        if(!AssetDatabase.IsValidFolder(parent))EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent,name);
    }
    private static Material MaterialAsset(string name,Color tint)
    {
        string path=AssetFolder+"/"+name;
        Material found=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(found!=null)return found;
        Shader shader=Shader.Find("Universal Render Pipeline/Lit");
        if(shader==null)shader=Shader.Find("Standard");
        if(shader==null)shader=Shader.Find("Unlit/Color");
        Material mat=new Material(shader);mat.name=name;
        if(mat.HasProperty("_BaseColor"))mat.SetColor("_BaseColor",tint);
        if(mat.HasProperty("_Color"))mat.SetColor("_Color",tint);
        if(mat.HasProperty("_Smoothness"))mat.SetFloat("_Smoothness",0f);
        AssetDatabase.CreateAsset(mat,path);return mat;
    }
    private static Mesh MeshAsset(string name,Mesh mesh)
    {
        string path=AssetFolder+"/"+name;
        Mesh found=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if(found!=null){Object.DestroyImmediate(mesh);return found;}
        AssetDatabase.CreateAsset(mesh,path);return mesh;
    }
}
#endif
