// Browser helpers for the web build (see Assets/Scripts/Platform/WebBridge.cs).
mergeInto(LibraryManager.library, {
  // Copies text to the system clipboard (the click that triggered it counts as the user gesture).
  RidgelineCopyText: function (ptr) {
    var text = UTF8ToString(ptr);
    try {
      if (navigator.clipboard && navigator.clipboard.writeText) {
        navigator.clipboard.writeText(text).catch(function () { fallbackCopy(text); });
        return;
      }
    } catch (e) {}
    fallbackCopy(text);
    function fallbackCopy(t) {
      var ta = document.createElement("textarea");
      ta.value = t;
      ta.style.position = "fixed";
      ta.style.opacity = "0";
      document.body.appendChild(ta);
      ta.select();
      try { document.execCommand("copy"); } catch (e) {}
      document.body.removeChild(ta);
    }
  },

  // Flushes Application.persistentDataPath (ghosts, saved levels) to the browser's IndexedDB right away.
  RidgelineSyncFiles: function () {
    try { FS.syncfs(false, function (err) { if (err) console.warn("Ridgeline: save sync failed", err); }); } catch (e) {}
  }
});
