// Host chrome scripts: click modifiers and per-viewer tile density. The tile density is the app-target viewer
// property «tile_density» (presentation/render-stack/effective-theme): its value rides the viewer-layer cookie,
// the KPI tiles read the root attribute; the choice itself is made in «My view».
(function () {
  'use strict';

  var APP_LAYER_COOKIE = 'dsvp.617070'; // ViewerPreferenceCookies.Name(ViewerAppTargets.Target)
  var LEGACY_TILE_COOKIE = 'dashspec_tile_density';

  function readCookie(name) {
    var m = document.cookie.match(new RegExp('(?:^|;\\s*)' + name + '=([^;]*)'));
    return m ? decodeURIComponent(m[1]) : '';
  }

  // The viewer-layer cookie is `v1|key=value|key=value` (percent-encoded) — ViewerPreferenceCookies.Encode.
  function appLayerValue(key) {
    var raw = readCookie(APP_LAYER_COOKIE);
    if (!raw) return '';
    var parts = raw.split('|');
    if (parts[0] !== 'v1') return '';
    for (var i = 1; i < parts.length; i++) {
      var eq = parts[i].indexOf('=');
      if (eq > 0 && parts[i].substring(0, eq) === key) {
        return decodeURIComponent(parts[i].substring(eq + 1));
      }
    }
    return '';
  }

  if (!window.dashSpecClickModifiers) {
    window.dashSpecClickModifiers = (function () {
      var lastCtrlOrMeta = false;
      var lastTimestamp = 0;

      function record(e) {
        if (!e) return;
        lastCtrlOrMeta = !!(e.ctrlKey || e.metaKey);
        lastTimestamp = Date.now();
      }

      document.addEventListener('pointerdown', record, true);
      document.addEventListener('mousedown', record, true);
      document.addEventListener('click', record, true);

      return {
        consumeCtrlOrMeta: function () {
          var active = lastCtrlOrMeta && (Date.now() - lastTimestamp < 1500);
          lastCtrlOrMeta = false;
          return active;
        },
      };
    })();
  }

  // Per-viewer tile density (viewer layer): the kpi tiles read --tile-density-h, so the root attribute applies the
  // choice at load; empty = the report's authored height wins.
  function applyTileDensity() {
    var value = appLayerValue('tile_density') || readCookie(LEGACY_TILE_COOKIE);
    if (value) document.documentElement.setAttribute('data-tile-density', value);
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', applyTileDensity);
  } else {
    applyTileDensity();
  }
})();
