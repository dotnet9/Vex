                                                        
(function () {
  const MAP = { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' };
  window.VexEsc = value => String(value).replace(/[&<>"']/g, char => MAP[char]);
})();
