// Gamepad vibration for the WEB build (used by GamepadRumble.cs).
// A browser or a pad without vibration simply does nothing.
mergeInto(LibraryManager.library, {
  ElementoRumble: function (heavy, light, milliseconds) {
    if (!navigator.getGamepads) return;

    // the pad used last
    var pads = navigator.getGamepads();
    var best = null;
    for (var i = 0; i < pads.length; i++) {
      var pad = pads[i];
      if (!pad || !pad.connected || !pad.vibrationActuator || !pad.vibrationActuator.playEffect) continue;
      if (!best || pad.timestamp > best.timestamp) best = pad;
    }
    if (!best) return;

    try {
      var result = best.vibrationActuator.playEffect("dual-rumble", {
        startDelay: 0,
        duration: milliseconds,
        strongMagnitude: heavy,
        weakMagnitude: light
      });
      if (result && result.catch) result.catch(function () {});
    } catch (e) {}
  }
});
