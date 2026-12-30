// Browsers without ES modules never run main.js: they get the friendly page instead of an empty screen.
(function () {
  var show = function () {
    var screens = document.querySelectorAll('.screen');
    for (var i = 0; i < screens.length; i++) screens[i].hidden = screens[i].id !== 'unsupported';
  };
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', show); else show();
})();
