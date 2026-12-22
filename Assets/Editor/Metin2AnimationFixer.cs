using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;
using System.IO;

public class Metin2AnimationFixer : EditorWindow
{
    [MenuItem("Metin2/Fix Sura-Ninja-Shaman Animations")]
    public static void FixAnimations()
    {
        Debug.Log("[Metin2 Fixer] Starting automatic Generic animation and rig configuration...");

        string pcPath = "Assets/Metin2/pc";
        if (!Directory.Exists(pcPath))
        {
            Debug.LogError("[Metin2 Fixer] Assets/Metin2/pc folder not found!");
            return;
        }

        // 1. Process all character folders and align animators using Generic Rig (immune to bone length errors)
        FixClassFolder("Sura", "SuraAnimatorController.controller", "Sura/Male/SK_Sura_Novice_Lod01.fbx", "Sura/Male/OnehandSword");
        FixClassFolder("Shaman", "ShamanAnimatorController.controller", "Shaman/Male/SK_Shaman_4_1.fbx", "Shaman/Male/OnehandSword");
        FixClassFolder("Assassin", "NinjaAnimatorController.controller", "Assassin/Male/SK_Assasin_Capoeira1.fbx", "Assassin/Male/OnehandSword");

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("[Metin2 Fixer] All animations and controllers fixed successfully in Generic mode! Ready to play.");
        EditorUtility.DisplayDialog("Metin2 Fixer", "Sura, Ninja ve Şaman animasyonları Generic (Genel) modda başarıyla düzeltildi! Kemik uyumsuzluk hataları giderildi. Oyunu başlatabilirsiniz.", "Tamam");
    }

    private static void FixClassFolder(string className, string controllerName, string relativeModelPath, string relativeAnimPath)
    {
        string modelFullPath = Path.Combine("Assets/Metin2/pc", relativeModelPath);
        string animFullPath = Path.Combine("Assets/Metin2/pc", relativeAnimPath);
        string controllerFullPath = Path.Combine("Assets/Metin2/pc", className, controllerName);

        // A. Setup Model Rig to Generic (AnimationType: 2)
        if (File.Exists(modelFullPath))
        {
            ModelImporter modelImporter = AssetImporter.GetAtPath(modelFullPath) as ModelImporter;
            if (modelImporter != null)
            {
                modelImporter.animationType = ModelImporterAnimationType.Generic;
                modelImporter.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                modelImporter.SaveAndReimport();
                Debug.Log($"[Metin2 Fixer] Set {className} model rig to Generic.");
            }
        }
        else
        {
            Debug.LogWarning($"[Metin2 Fixer] Model not found at: {modelFullPath}");
        }

        // Load generated Generic Avatar
        Avatar classAvatar = AssetDatabase.LoadAssetAtPath<Avatar>(modelFullPath);

        // B. Setup Animation Rigs to Generic and Copy Avatar
        if (Directory.Exists(animFullPath) && classAvatar != null)
        {
            string[] animFiles = Directory.GetFiles(animFullPath, "*.fbx");
            foreach (string animFile in animFiles)
            {
                ModelImporter animImporter = AssetImporter.GetAtPath(animFile) as ModelImporter;
                if (animImporter != null)
                {
                    animImporter.animationType = ModelImporterAnimationType.Generic;
                    animImporter.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                    animImporter.sourceAvatar = classAvatar;
                    animImporter.SaveAndReimport();
                }
            }
            Debug.Log($"[Metin2 Fixer] Linked all Generic animations in {relativeAnimPath} to base Avatar.");
        }

        // C. Programmatically Assign Clips to the Animator Controller
        if (File.Exists(controllerFullPath))
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerFullPath);
            if (controller != null)
            {
                // Find animation clips inside Generic FBX files
                AnimationClip waitClip = FindClipInFBX(Path.Combine(animFullPath, "A_Wait.fbx"));
                AnimationClip runClip = FindClipInFBX(Path.Combine(animFullPath, "A_Run.fbx"));
                AnimationClip attackClip = FindClipInFBX(Path.Combine(animFullPath, "A_Combo01.fbx"));

                var layers = controller.layers;
                if (layers.Length > 0)
                {
                    var stateMachine = layers[0].stateMachine;
                    foreach (var state in stateMachine.states)
                    {
                        string stateName = state.state.name.ToLower().Trim();
                        if (stateName == "noesis frames" || stateName.Contains("wait"))
                        {
                            state.state.motion = waitClip;
                        }
                        else if (stateName == "noesis frames 0" || stateName.Contains("run"))
                        {
                            state.state.motion = runClip;
                        }
                        else if (stateName == "noesis frames 1" || stateName.Contains("attack"))
                        {
                            state.state.motion = attackClip;
                        }
                    }
                }
                EditorUtility.SetDirty(controller);
                Debug.Log($"[Metin2 Fixer] Updated Generic motion clips inside {controllerName} programmatically.");
            }
        }
    }

    private static AnimationClip FindClipInFBX(string path)
    {
        if (!File.Exists(path)) return null;
        
        Object[] assets = AssetDatabase.LoadAllAssetsAtPath(path);
        foreach (Object asset in assets)
        {
            if (asset is AnimationClip && !asset.name.StartsWith("__preview__"))
            {
                return asset as AnimationClip;
            }
        }
        return null;
    }
}
