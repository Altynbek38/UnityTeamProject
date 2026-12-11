#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BushPilot.Editor
{
    public static class Milestone1SetupWizard
    {
        [MenuItem("Bush Pilot/Apply Cessna Livery & Save Prefab (Safe)", false, 10)]
        public static void ApplyLiveryAndSaveSafe()
        {
            const string matPath = "Assets/_Project/Art/Models/Materials/Body_MAT.mat";
            const string extMatPath = "Assets/_Project/Art/Materials/M_Cessna_Exterior.mat";
            const string liveryTexPath = "Assets/_Project/Art/Models/textures/Cessna_BushLivery_BaseColor.png";

            Texture2D liveryTex = AssetDatabase.LoadAssetAtPath<Texture2D>(liveryTexPath);
            if (liveryTex != null)
            {
                AssignBaseMap(AssetDatabase.LoadAssetAtPath<Material>(matPath), liveryTex);
                AssignBaseMap(AssetDatabase.LoadAssetAtPath<Material>(extMatPath), liveryTex);
            }

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            Debug.Log("[Bush Pilot] Cessna Bush Livery safely applied! No scene objects or transforms were overwritten.");
        }

        private static void AssignBaseMap(Material mat, Texture2D tex)
        {
            if (mat == null || tex == null) return;
            mat.mainTexture = tex;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            EditorUtility.SetDirty(mat);
        }
    }

    /// <summary>
    /// Automatically configures all HUD gauge textures in Resources/HUDGauges as uncompressed, mipmap-free HD sprites
    /// so analog aviation dials look razor-sharp on screen.
    /// </summary>
    public class HudGaugeTexturePostprocessor : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (!assetPath.Contains("Resources/HUDGauges/") && !assetPath.Contains("Resources/MenuUI/")) return;

            TextureImporter importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = 2048;
        }

        [InitializeOnLoadMethod]
        private static void EnsureHudGaugesCrispOnLoad()
        {
            EditorApplication.delayCall += () =>
            {
                string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/_Project/Resources/HUDGauges" });
                foreach (string guid in guids)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    TextureImporter imp = AssetImporter.GetAtPath(path) as TextureImporter;
                    if (imp != null && (imp.mipmapEnabled || imp.textureCompression != TextureImporterCompression.Uncompressed))
                    {
                        imp.textureType = TextureImporterType.Sprite;
                        imp.mipmapEnabled = false;
                        imp.textureCompression = TextureImporterCompression.Uncompressed;
                        imp.filterMode = FilterMode.Bilinear;
                        imp.SaveAndReimport();
                    }
                }
            };
        }
    }
}
#endif
