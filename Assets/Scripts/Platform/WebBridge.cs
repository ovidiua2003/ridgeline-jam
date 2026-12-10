using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace Ridgeline
{
    /// <summary>
    /// Things that work differently in the browser build: the system clipboard and saving files
    /// (persistentDataPath lives in IndexedDB there and is flushed explicitly after each save).
    /// Everywhere else these fall back to the normal Unity calls / do nothing.
    /// </summary>
    public static class WebBridge
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void RidgelineCopyText(string text);
        [DllImport("__Internal")] static extern void RidgelineSyncFiles();
#endif

        public static bool IsWeb =>
#if UNITY_WEBGL && !UNITY_EDITOR
            true;
#else
            false;
#endif

        public static void CopyText(string text)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            RidgelineCopyText(text);
#else
            GUIUtility.systemCopyBuffer = text;
#endif
        }

        /// <summary>Call after writing a file to persistentDataPath.</summary>
        public static void SyncFiles()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            RidgelineSyncFiles();
#endif
        }
    }
}
