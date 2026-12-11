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
            // Forward+ can freeze WebGL 2 in Unity 6, so the web build renders with plain Forward. Switching platform
            // reloads every asset, so the renderers are remembered by path and loaded fresh to switch them back.
            var changed = AssetDatabase.FindAssets("t:UniversalRendererData")
                .Select(g => AssetDatabase.GUIDToAssetPath(g))
                .Select(path => (path, r: AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path)))
                .Where(x => x.r != null && x.r.renderingMode != RenderingMode.Forward)
                .Select(x => (x.path, mode: x.r.renderingMode)).ToList();
            bool ok = false;
            try
            {
                foreach (var (path, _) in changed) SetRenderingMode(path, RenderingMode.Forward);
                ok = Build(BuildTarget.WebGL, BuildTargetGroup.WebGL, "Web", "", "Web Build Support");
            }
            finally
            {
                foreach (var (path, mode) in changed) SetRenderingMode(path, mode);
                foreach (var (path, _) in changed)
                    Debug.Log($"[Ridgeline] Renderer restored: {path} = {AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path)?.renderingMode}");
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
            AssetDatabase.SaveAssets(); // write pending Player Settings (Version!) to disk before building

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
            // The release script names files after the version that was actually built.
            File.WriteAllText(Path.Combine(OutRoot, "version.txt"), PlayerSettings.bundleVersion);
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

        /// <summary>
        /// Every renderer feature on (saved), so its shaders and resources go into the build. The graphics setting
        /// switches them off at runtime; a feature saved as off gets stripped, and URP then fails to create the
        /// renderer in the player (black or static screen).
        /// </summary>
        static void EnableRendererFeatures()
        {
            foreach (var g in AssetDatabase.FindAssets("t:UniversalRendererData"))
            {
                var r = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(AssetDatabase.GUIDToAssetPath(g));
                if (r == null) continue;
                foreach (var f in r.rendererFeatures)
                {
                    if (f == null || f.isActive) continue;
                    f.SetActive(true);
                    EditorUtility.SetDirty(f);
                    EditorUtility.SetDirty(r);
                    Debug.Log($"[Ridgeline] Turned renderer feature '{f.name}' back on in {r.name} for the build.");
                }
            }
            AssetDatabase.SaveAssets();
        }

        static void SetRenderingMode(string path, RenderingMode mode)
        {
            var r = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
            if (r == null) { Debug.LogWarning("[Ridgeline] Renderer not found: " + path); return; }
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

        const string MainPipelinePath = "Assets/Settings/PC_RPAsset.asset";

        /// <summary>
        /// The project's default render pipeline must be the full PC pipeline. Unity decides which URP shaders a build
        /// keeps partly from the default: with None it drops URP's post-processing (black 3D view on the web), with a
        /// bare pipeline it drops ambient occlusion and the PC renderer can't start (static on Windows). Quality
        /// levels still pick their own pipeline at runtime (Mobile for the web, PC for desktop).
        /// </summary>
        static void UseMainPipelineAsDefault()
        {
            var main = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.RenderPipelineAsset>(MainPipelinePath);
            if (main == null) { Debug.LogWarning("[Ridgeline] " + MainPipelinePath + " not found; default render pipeline left as is."); return; }
            if (UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline == main) return;
            UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline = main;
            Debug.Log("[Ridgeline] Default render pipeline set to " + main.name + " for the build.");
        }

        static void ConfigurePlayer()
        {
            UseMainPipelineAsDefault();
            EnableRendererFeatures();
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
            // Unity 6 defaults to DirectX 12 on Windows, which shows garbage/static on some drivers: use DirectX 11
            // first (DX12 only as a fallback). Linux: Vulkan with OpenGL as a fallback.
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64,
                new[] { UnityEngine.Rendering.GraphicsDeviceType.Direct3D11, UnityEngine.Rendering.GraphicsDeviceType.Direct3D12 });
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneLinux64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneLinux64,
                new[] { UnityEngine.Rendering.GraphicsDeviceType.Vulkan, UnityEngine.Rendering.GraphicsDeviceType.OpenGLCore });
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
