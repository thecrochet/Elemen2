// The save files in a browser (SaveFile.cs). localStorage keeps them when a new build is uploaded,
// and it is written at once: closing the tab right after a level loses nothing.
mergeInto(LibraryManager.library, {

  // the text, or null (nothing there, or the browser refuses)
  SaveStorageGet: function (key) {
    try {
      var text = window.localStorage.getItem(UTF8ToString(key));
      if (text === null) return 0;
      var size = lengthBytesUTF8(text) + 1;
      var buffer = _malloc(size);
      stringToUTF8(text, buffer, size);
      return buffer;
    } catch (e) {
      return 0;
    }
  },

  // 1 = written, 0 = refused (private window, storage blocked or full)
  SaveStorageSet: function (key, value) {
    try {
      window.localStorage.setItem(UTF8ToString(key), UTF8ToString(value));
      return 1;
    } catch (e) {
      return 0;
    }
  },

  SaveStorageDelete: function (key) {
    try {
      window.localStorage.removeItem(UTF8ToString(key));
    } catch (e) { }
  }
});
