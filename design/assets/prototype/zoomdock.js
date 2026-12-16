                                                       
                                                                                           
                                                   
(function () {
  'use strict';
                                                                
  var THUMB_W = 15;
  var LINGER = 600;
  var timers = new WeakMap();
  function place(range, value) {
    var min = Number(range.min), max = Number(range.max);
    var ratio = max > min ? (Number(range.value) - min) / (max - min) : 0;
    value.style.left = Math.round(THUMB_W / 2 + ratio * Math.max(0, range.clientWidth - THUMB_W)) + 'px';
  }
                                               
  function reveal(value, ms) {
    var pending = timers.get(value);
    if (pending) clearTimeout(pending);
    value.classList.add('is-live');
    if (ms) timers.set(value, setTimeout(function () { value.classList.remove('is-live'); }, ms));
  }
  function dismiss(value, ms) {
    var pending = timers.get(value);
    if (pending) clearTimeout(pending);
    timers.set(value, setTimeout(function () { value.classList.remove('is-live'); }, ms));
  }
  function attach(dock) {
    var range = dock.querySelector('.zoom-range'), value = dock.querySelector('.zoom-value');
    if (!range || !value || range.dataset.dockReady === '1') return;
    range.dataset.dockReady = '1';
                                        
    range.addEventListener('pointerdown', function () { place(range, value); reveal(value); });
    ['pointerup', 'pointercancel'].forEach(function (name) { range.addEventListener(name, function () { dismiss(value, 120); }); });
    range.addEventListener('keydown', function () { place(range, value); reveal(value, LINGER); });
    range.addEventListener('blur', function () { dismiss(value, 0); });
  }
  window.VexZoomDock = {
    attach: attach,
    update: function (dock, text) {
      var range = dock.querySelector('.zoom-range'), value = dock.querySelector('.zoom-value');
      if (!range || !value) return;
      value.textContent = text;
      place(range, value);
    }
  };
})();
