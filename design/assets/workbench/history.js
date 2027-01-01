(function () {
  var list = document.getElementById('history-list');
  if (!list) return;
  var diffTime = document.getElementById('history-diff-time');
  var metaTime = document.getElementById('history-meta-time');
  var metaLines = document.getElementById('history-meta-lines');
  function select(item) {
    list.querySelectorAll('.history-item').forEach(function (node) {
      node.classList.toggle('selected', node === item);
      node.setAttribute('aria-selected', node === item ? 'true' : 'false');
    });
    var time = item.querySelector('.h-time').textContent;
    var lines = parseInt(item.querySelector('.h-lines').textContent, 10) || 0;
    if (diffTime) diffTime.textContent = time;
    if (metaTime) metaTime.textContent = time;
    if (metaLines) metaLines.textContent = String(lines);
  }
  list.addEventListener('click', function (event) {
    var item = event.target.closest('.history-item');
    if (item) select(item);
  });
  window.VexHistory = {
    reset: function () {
      var first = list.querySelector('.history-item');
      if (first) select(first);
    },
  };
})();
