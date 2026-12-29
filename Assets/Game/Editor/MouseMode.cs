using UnityEditor;
using UnityEditor.XR.Management;

namespace Guild.Editor
{
    /// <summary>
    /// Menu switch: play with the mouse or through OpenXR (headset, Meta XR Simulator).
    /// XR start-up is turned off only for the play session, so builds are not affected.
    /// </summary>
    [InitializeOnLoad]
    public static class MouseMode
    {
        const string Menu = "Guild/Play With Mouse (no headset)";
        const string Key = "Guild.MouseMode";

        static bool Enabled
        {
            get => EditorPrefs.GetBool(Key, true);
            set => EditorPrefs.SetBool(Key, value);
        }

        static MouseMode() => EditorApplication.playModeStateChanged += OnPlayModeChanged;

        [MenuItem(Menu)]
        static void Toggle() => Enabled = !Enabled;

        [MenuItem(Menu, true)]
        static bool Validate()
        {
            UnityEditor.Menu.SetChecked(Menu, Enabled);
            return !EditorApplication.isPlaying;
        }

        static void OnPlayModeChanged(PlayModeStateChange change)
        {
            var settings = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Standalone);
            if (settings == null) return;
            if (change == PlayModeStateChange.ExitingEditMode) settings.InitManagerOnStart = !Enabled;
            if (change == PlayModeStateChange.EnteredEditMode) settings.InitManagerOnStart = true;
        }
    }
}
