// Host chrome scripts: click modifiers and per-viewer tile density. The theme choice is a viewer-layer
// property drawn by the stack's form (presentation/render-stack/effective-theme) — no script here.
(function () {
  'use strict';

  var TILE_COOKIE = 'dashspec_tile_density';
  var YEAR = 60 * 60 * 24 * 365;

  function readCookie(name) {
    var m = document.cookie.match(new RegExp('(?:^|;\\s*)' + name + '=([^;]*)'));
    return m ? decodeURIComponent(m[1]) : '';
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

  // Per-viewer tile density (viewer layer): the picker writes a cookie and the root
  // attribute; the kpi tiles read --tile-density-h, so the choice applies instantly
  // (no reload) and survives reloads. Empty value = the report's authored height wins.
  window.dashspecTileDensity = {
    set: function (value) {
      if (value) {
        document.cookie = TILE_COOKIE + '=' + encodeURIComponent(value) + ';path=/;max-age=' + YEAR + ';SameSite=Lax';
        document.documentElement.setAttribute('data-tile-density', value);
      } else {
        document.cookie = TILE_COOKIE + '=;path=/;max-age=0;SameSite=Lax';
        document.documentElement.removeAttribute('data-tile-density');
      }
      var sel = document.querySelector('[data-tile-density-picker]');
      if (sel) sel.value = value || '';
    },
    init: function () {
      var value = readCookie(TILE_COOKIE);
      if (value) document.documentElement.setAttribute('data-tile-density', value);
      document.querySelectorAll('[data-tile-density-picker]').forEach(function (sel) {
        sel.value = value || '';
      });
    },
  };

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', function () {
      window.dashspecTileDensity.init();
    });
  } else {
    window.dashspecTileDensity.init();
  }
})();
