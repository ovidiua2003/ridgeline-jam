using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Ridgeline.EditorTools
{
    /// <summary>
    /// One-click player builds into Builds/ (git-ignored): Web for GitHub Pages, Windows and Linux for release
    /// packages. Tools/release/*.ps1 turn these folders into the installer, archives and the Pages deploy.
    /// </summary>
    public static class RidgelineBuilds
    {
        const string OutRoot = "Builds";
        const string IconPath = "Assets/Art/Icon/RidgelineIcon.png";
        const string ExeName = "RidgelineJam";

        [MenuItem("Ridgeline/Build/Web (GitHub Pages)", priority = 200)]
        public static void BuildWeb() => Finish(Web());

        [MenuItem("Ridgeline/Build/Windows", priority = 201)]
        public static void BuildWindows() => Finish(Windows());

        [MenuItem("Ridgeline/Build/Linux", priority = 202)]
        public static void BuildLinux() => Finish(Linux());

        [MenuItem("Ridgeline/Build/All (Windows, Linux, Web)", priority = 220)]
        public static void BuildAll() => Finish(Windows() && Linux() && Web());

        static bool Windows() => Build(BuildTarget.StandaloneWindows64, BuildTargetGroup.Standalone, "Windows", ExeName + ".exe", "Windows Build Support (Mono)");
        static bool Linux() => Build(BuildTarget.StandaloneLinux64, BuildTargetGroup.Standalone, "Linux", ExeName + ".x86_64", "Linux Build Support (Mono)");

        static bool Web()
        {
            PlayerSettings.WebGL.template = "PROJECT:Ridgeline";
            // GitHub Pages can't send the Content-Encoding header, so the page unpacks the gzip files itself.
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.nameFilesAsHashes = false;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.maximumMemorySize = 2048;
            // Forward+ can freeze WebGL 2 in Unity 6, so the web build renders with plain Forward (restored after).
            var renderers = AssetDatabase.FindAssets("t:UniversalRendererData")
                .Select(g => AssetDatabase.LoadAssetAtPath<UniversalRendererData>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(r => r != null && r.renderingMode != RenderingMode.Forward)
                .Select(r => (r, mode: r.renderingMode)).ToList();
            bool ok;
            try
            {
                foreach (var (r, _) in renderers) { r.renderingMode = RenderingMode.Forward; EditorUtility.SetDirty(r); }
                ok = Build(BuildTarget.WebGL, BuildTargetGroup.WebGL, "Web", "", "Web Build Support");
            }
            finally
            {
                foreach (var (r, mode) in renderers) { r.renderingMode = mode; EditorUtility.SetDirty(r); }
                AssetDatabase.SaveAssets();
            }
            if (!ok) return false;

            string dir = Path.Combine(OutRoot, "Web");
            File.WriteAllText(Path.Combine(dir, ".nojekyll"), ""); // serve every file as-is on GitHub Pages
            var big = Directory.GetFiles(dir, "*", SearchOption.AllDirectories).Where(f => new FileInfo(f).Length > 95L * 1024 * 1024).ToArray();
            if (big.Length > 0)
                EditorUtility.DisplayDialog("Web build: file too big for GitHub",
                    "GitHub refuses files over 100 MB:\n" + string.Join("\n", big.Select(Path.GetFileName)) +
                    "\n\nTell Claude, so the web build can use smaller textures.", "OK");
            return true;
        }

        static bool Build(BuildTarget target, BuildTargetGroup group, string folder, string file, string module)
        {
            if (!BuildPipeline.IsBuildTargetSupported(group, target))
            {
                EditorUtility.DisplayDialog("Missing build support",
                    $"Unity can't build for {folder} yet.\n\nIn Unity Hub: Installs > (this Unity version) > gear icon > Add modules > \"{module}\". Then restart Unity.", "OK");
                return false;
            }
            ConfigurePlayer();

            string dir = Path.Combine(OutRoot, folder);
            FileUtil.DeleteFileOrDirectory(dir);
            Directory.CreateDirectory(dir);
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0)
            {
                EditorUtility.DisplayDialog("Nothing to build", "No scenes in the build list. Run Ridgeline > Build Game first.", "OK");
                return false;
            }

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = string.IsNullOrEmpty(file) ? dir : Path.Combine(dir, file),
                target = target,
                targetGroup = group,
                options = BuildOptions.None,
            });
            var sum = report.summary;
            if (sum.result != BuildResult.Succeeded)
            {
                Debug.LogError($"[Ridgeline] {folder} build {sum.result}: {sum.totalErrors} errors. See the Console above.");
                return false;
            }
            Debug.Log($"[Ridgeline] {folder} build done: {dir} ({sum.totalSize / (1024f * 1024f):0} MB, {sum.totalTime.TotalMinutes:0.0} min)");
            return true;
        }

        static void ConfigurePlayer()
        {
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
            if (icon != null)
            {
                if (AssetImporter.GetAtPath(IconPath) is TextureImporter ti && !ti.alphaIsTransparency)
                {
                    ti.alphaIsTransparency = true;
                    ti.SaveAndReimport();
                }
                PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
            }
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x); // Linux builds from Windows without extra toolchains
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = false;
            PlayerSettings.SplashScreen.backgroundColor = new Color(0.1f, 0.07f, 0.04f);
        }

        static void Finish(bool ok)
        {
            if (ok) EditorUtility.RevealInFinder(OutRoot + "/");
        }
    }
}
