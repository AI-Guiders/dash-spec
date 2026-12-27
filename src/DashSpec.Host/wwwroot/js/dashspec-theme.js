// Per-user theme (viewer layer, presentation/render-stack/effective-theme): the choice rides a cookie, the
// page reloads, and the stack's head reads that word (App.razor passes the raw cookie value). A word the
// stack's dictionary does not know falls back to the stack default.
(function () {
  'use strict';

  var COOKIE = 'dashspec_color_scheme';
  var YEAR = 60 * 60 * 24 * 365;

  function read() {
    var m = document.cookie.match(new RegExp('(?:^|;\\s*)' + COOKIE + '=([^;]*)'));
    return m ? decodeURIComponent(m[1]) : '';
  }

  window.dashspecTheme = {
    set: function (value) {
      if (value) {
        document.cookie = COOKIE + '=' + encodeURIComponent(value) + ';path=/;max-age=' + YEAR + ';SameSite=Lax';
      } else {
        document.cookie = COOKIE + '=;path=/;max-age=0;SameSite=Lax';
      }
      window.location.reload();
    },
    // Reflect the stored choice in the picker (the static pass can't read cookies).
    init: function () {
      var value = read();
      document.querySelectorAll('[data-theme-picker]').forEach(function (sel) {
        sel.value = value || '';
      });
    },
  };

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
        document.cookie = 'dashspec_tile_density=' + encodeURIComponent(value) + ';path=/;max-age=' + YEAR + ';SameSite=Lax';
        document.documentElement.setAttribute('data-tile-density', value);
      } else {
        document.cookie = COOKIE + '=;path=/;max-age=0;SameSite=Lax';
        document.documentElement.removeAttribute('data-tile-density');
      }
      var sel = document.querySelector('[data-tile-density-picker]');
      if (sel) sel.value = value || '';
    },
    init: function () {
      var value = read();
      if (value) document.documentElement.setAttribute('data-tile-density', value);
      document.querySelectorAll('[data-tile-density-picker]').forEach(function (sel) {
        sel.value = value || '';
      });
    },
  };

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', function () {
      window.dashspecTheme.init();
      window.dashspecTileDensity.init();
    });
  } else {
    window.dashspecTheme.init();
    window.dashspecTileDensity.init();
  }
})();
