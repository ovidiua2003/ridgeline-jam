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
            // Forward+ can freeze WebGL 2 in Unity 6, so the web build renders with plain Forward. The renderer
            // assets are switched through their saved data and always switched back (also after a failed build).
            var changed = AssetDatabase.FindAssets("t:UniversalRendererData")
                .Select(g => AssetDatabase.LoadAssetAtPath<UniversalRendererData>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(r => r != null && r.renderingMode != RenderingMode.Forward)
                .Select(r => (r, mode: r.renderingMode)).ToList();
            bool ok = false;
            try
            {
                foreach (var (r, _) in changed) SetRenderingMode(r, RenderingMode.Forward);
                ok = Build(BuildTarget.WebGL, BuildTargetGroup.WebGL, "Web", "", "Web Build Support");
            }
            finally
            {
                foreach (var (r, mode) in changed) SetRenderingMode(r, mode);
                if (changed.Count > 0) Debug.Log("[Ridgeline] Renderer restored to " + string.Join(", ", changed.Select(c => $"{c.r.name}: {c.r.renderingMode}")));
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
            if (!ModuleInstalled(group, target))
            {
                EditorUtility.DisplayDialog("Missing build support",
                    $"Unity can't build for {folder} yet: its build module isn't installed for this Unity version.\n\n" +
                    $"In Unity Hub: Installs > {Application.unityVersion} > gear icon > Add modules > \"{module}\". " +
                    "Then close Unity completely and open the project again.", "OK");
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

            BuildReport report;
            try
            {
                report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = string.IsNullOrEmpty(file) ? dir : Path.Combine(dir, file),
                    target = target,
                    targetGroup = group,
                    options = BuildOptions.None,
                });
            }
            catch (System.Exception e) when (e.Message.Contains("not supported"))
            {
                EditorUtility.DisplayDialog("Missing build support",
                    $"Unity can't find its {folder} build module ({e.Message}).\n\n" +
                    $"In Unity Hub: Installs > {Application.unityVersion} > gear icon > Add modules > \"{module}\". " +
                    "If it's already listed there, close Unity completely and open the project again.", "OK");
                return false;
            }
            var sum = report.summary;
            if (sum.result != BuildResult.Succeeded)
            {
                Debug.LogError($"[Ridgeline] {folder} build {sum.result}: {sum.totalErrors} errors. See the Console above.");
                return false;
            }
            Debug.Log($"[Ridgeline] {folder} build done: {dir} ({sum.totalSize / (1024f * 1024f):0} MB, {sum.totalTime.TotalMinutes:0.0} min)");
            return true;
        }

        /// <summary>The module's player files are really installed (IsBuildTargetSupported alone can say yes too early).</summary>
        static bool ModuleInstalled(BuildTargetGroup group, BuildTarget target)
        {
            if (!BuildPipeline.IsBuildTargetSupported(group, target)) return false;
            try
            {
                string dir = BuildPipeline.GetPlaybackEngineDirectory(target, BuildOptions.None);
                return !string.IsNullOrEmpty(dir) && Directory.Exists(dir);
            }
            catch (System.Exception) { return false; }
        }

        static void SetRenderingMode(UniversalRendererData r, RenderingMode mode)
        {
            var so = new SerializedObject(r);
            var p = so.FindProperty("m_RenderingMode");
            if (p != null)
            {
                p.intValue = (int)mode;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            else r.renderingMode = mode;
            EditorUtility.SetDirty(r);
            AssetDatabase.SaveAssetIfDirty(r);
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
