using UnityEditor;
using UnityEditor.Build;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.Management;

namespace Guild.Editor
{
    /// <summary>Player, OpenXR and rendering settings for PC VR and standalone Quest.</summary>
    public static class ProjectConfig
    {
        [MenuItem("Guild/Configure Project")]
        public static void Apply()
        {
            PlayerSettings.companyName = "PortalGuild";
            PlayerSettings.productName = "PortalGuildVR";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.portalguild.vr");
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, "com.portalguild.vr");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)32;
            PlayerSettings.Android.forceInternetPermission = true; // local co-op
            PlayerSettings.runInBackground = true; // two windows on one computer
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });

            SetLayer(8, "Player");
            SetLayer(9, "Item");
            SetLayer(10, "Enemy");
            SetLayer(Nature.SmallLayer, "Nature Small");
            SetLayer(Nature.TreeLayer, "Nature Tree");
            Physics.IgnoreLayerCollision(9, 8);  // held items must not push the player
            Physics.IgnoreLayerCollision(9, 10); // sword hits are detected by Sword itself

            var mobile = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/Mobile_RPAsset.asset");
            mobile.supportsHDR = false;
            mobile.msaaSampleCount = 4;
            mobile.renderScale = 1f;
            EditorUtility.SetDirty(mobile);

            EnableOpenXR(BuildTargetGroup.Standalone);
            EnableOpenXR(BuildTargetGroup.Android);
            AssetDatabase.SaveAssets();
        }

        static void EnableOpenXR(BuildTargetGroup group)
        {
            if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.settingsKey, out XRGeneralSettingsPerBuildTarget all))
            {
                if (!AssetDatabase.IsValidFolder("Assets/XR")) AssetDatabase.CreateFolder("Assets", "XR");
                all = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(all, "Assets/XR/XRGeneralSettingsPerBuildTarget.asset");
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.settingsKey, all, true);
            }
            if (!all.HasManagerSettingsForBuildTarget(group)) all.CreateDefaultManagerSettingsForBuildTarget(group);
            if (!XRPackageMetadataStore.AssignLoader(all.ManagerSettingsForBuildTarget(group), "UnityEngine.XR.OpenXR.OpenXRLoader", group))
                Debug.LogError($"OpenXR loader was not assigned for {group}");
            EditorUtility.SetDirty(all);

            FeatureHelpers.RefreshFeatures(group);
            EnableFeature(group, "com.unity.openxr.feature.input.oculustouch");
            EnableFeature(group, "com.unity.openxr.feature.input.metaquestplus");
            if (group == BuildTargetGroup.Android) EnableFeature(group, "com.unity.openxr.feature.metaquest");
        }

        static void EnableFeature(BuildTargetGroup group, string id)
        {
            var feature = FeatureHelpers.GetFeatureWithIdForBuildTarget(group, id);
            if (feature == null)
            {
                Debug.LogError($"OpenXR feature {id} not found for {group}");
                return;
            }
            feature.enabled = true;
            EditorUtility.SetDirty(feature);
        }

        static void SetLayer(int index, string name)
        {
            var tags = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            tags.FindProperty("layers").GetArrayElementAtIndex(index).stringValue = name;
            tags.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
