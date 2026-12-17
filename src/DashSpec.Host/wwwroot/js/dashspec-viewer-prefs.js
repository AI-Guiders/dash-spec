// Viewer layer (dash/presentation/viewer-local-overrides): one cookie per card, written from the
// circuit. The server reads the cookies from the request, so a reload renders the saved view at once.
(function () {
  'use strict';
  var YEAR = 60 * 60 * 24 * 365;

  window.dashspecViewerPrefs = {
    set: function (name, value) {
      if (value) {
        document.cookie = name + '=' + value + ';path=/;max-age=' + YEAR + ';SameSite=Lax';
      } else {
        document.cookie = name + '=;path=/;max-age=0;SameSite=Lax';
      }
    },
  };
})();
