using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.XR.Management;
using UnityEngine;

namespace Guild.Editor
{
    /// <summary>Ready-made builds. Files go to the Builds folder, which is not stored in Git.</summary>
    public static class Builds
    {
        /// <summary>Windows copy with mouse control: a second player for co-op tests on one computer.</summary>
        [MenuItem("Guild/Build Windows Test (mouse)")]
        public static void WindowsMouse()
        {
            var xr = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Standalone);
            xr.InitManagerOnStart = false;
            try
            {
                Run(BuildTarget.StandaloneWindows64, "Builds/WindowsTest/PortalGuildVR.exe", BuildOptions.Development);
            }
            finally
            {
                xr.InitManagerOnStart = true;
            }
        }

        [MenuItem("Guild/Build Quest APK")]
        public static void Quest() => Run(BuildTarget.Android, "Builds/Quest/PortalGuildVR.apk", BuildOptions.Development);

        static void Run(BuildTarget target, string path, BuildOptions options)
        {
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                target = target,
                targetGroup = BuildPipeline.GetBuildTargetGroup(target),
                locationPathName = path,
                options = options,
            });
            Debug.Log($"BUILD {target}: {report.summary.result}, {report.summary.totalSize / 1048576} MB, errors: {report.summary.totalErrors}");
            if (Application.isBatchMode && report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}
