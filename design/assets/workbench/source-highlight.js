                                                      
(() => {
  'use strict';
  const span = (kind, text) => text ? '<span class="sh-' + kind + '">' + VexEsc(text) + '</span>' : '';
  const wrap = (kind, html) => '<span class="sh-' + kind + '">' + html + '</span>';
  const TOKEN = /(<span[^>\n]*>|<\/span\s*>|\*\*[^*\n]+\*\*|__[^_\n]+__|~~[^~\n]+~~|==[^=\n]+==|`[^`\n]+`|\*[^*\n]+\*|_[^_\n]+_|!?\[[^\]\n]*\](?:\([^)\n]*\))?|\[\^[^\]\n]*\])/g;
  const PAIRS = [['strong', '**', '**'], ['strong', '__', '__'], ['strike', '~~', '~~'], ['mark', '==', '=='], ['code', '`', '`'], ['em', '*', '*'], ['em', '_', '_']];
  const LINK = /^(!?)\[([^\]\n]*)\](?:\(([^)\n]*)\))?$/;

  function link(token) {
    const parts = LINK.exec(token);
    if (!parts) return VexEsc(token);
    const html = span('marker', parts[1] + '[') + span('link', parts[2]) + span('marker', ']');
    return token.endsWith(')') ? html + span('marker', '(') + span('url', parts[3] || '') + span('marker', ')') : html;
  }

                                              
  function inline(text) {
    let html = '', cursor = 0, match;
    TOKEN.lastIndex = 0;
    while ((match = TOKEN.exec(text))) {
      html += VexEsc(text.slice(cursor, match.index));
      const token = match[0];
      if (/^<span[^>]*>$|^<\/span\s*>$/i.test(token)) html += span('marker', token);
      else if (/^!?\[/.test(token)) html += link(token);
      else {
        const pair = PAIRS.find(item => token.startsWith(item[1]) && token.endsWith(item[2]) && token.length > item[1].length + item[2].length);
        html += pair ? span('marker', pair[1]) + span(pair[0], token.slice(pair[1].length, token.length - pair[2].length)) + span('marker', pair[2]) : VexEsc(token);
      }
      cursor = match.index + token.length;
    }
    return html + VexEsc(text.slice(cursor));
  }

  function line(text, state) {
    if (state.fence) {
      if (new RegExp('^\\s{0,3}' + state.fence + '{3,}\\s*$').test(text)) { state.fence = null; return span('marker', text); }
      return span('code', text);
    }
    const fence = /^\s{0,3}(`{3,}|~{3,})(.*)$/.exec(text);
    if (fence) { state.fence = fence[1][0]; return span('marker', text.slice(0, fence[1].length)) + span('lang', fence[2]); }
    if (/^\s{0,3}\$\$/.test(text)) { state.math = !state.math; return span('marker', text); }
    if (state.math) return span('math', text);
    if (/^\s{0,3}([-*_])\s*(?:\1\s*){2,}$/.test(text)) return span('marker', text);
    const heading = /^(\s{0,3})(#{1,6})(.*)$/.exec(text);
    if (heading) return heading[1] + span('marker', heading[2]) + wrap('heading', inline(heading[3]));
    const quote = /^(\s*>+\s?)(.*)$/.exec(text);
    if (quote) return span('marker', quote[1]) + wrap('quote', inline(quote[2]));
    const list = /^(\s*)([-+*]|\d{1,9}[.)])(\s+)(\[[ xX]\]\s*)?(.*)$/.exec(text);
    if (list) return list[1] + span('marker', list[2]) + list[3] + (list[4] ? span('marker', list[4]) : '') + inline(list[5]);
    if (/^\s*\|/.test(text) && /^[\s|:-]+$/.test(text)) return span('marker', text);
    if (text.includes('|')) return text.split(/(\|)/g).map(part => part === '|' ? span('marker', part) : inline(part)).join('');
    return inline(text);
  }

  function render(source) {
    const state = { fence: null, math: false };
    return source.split('\n').map(text => line(text, state)).join('\n');
  }

  function attach(host, source) {
    if (!host || !source) return { update: function () {} };
                                                    
                                                  
    var currentBar = null;
    var caretBar = null, caretSerial = 0;
                                                  
                                                              
                                                           
    function charWidth(code) {
      if (code >= 0x2E80 || (code >= 0x1100 && code <= 0x115F) || (code >= 0xFF01 && code <= 0xFF60) || (code >= 0xFFE0 && code <= 0xFFE6)) return 1;
      return 0.6;
    }
    function caretOffsetX(text, offset) {
      var units = 0;
      for (var i = 0; i < offset && i < text.length; i++) units += charWidth(text.charCodeAt(i));
      return units * parseFloat(getComputedStyle(source).fontSize) + (/	/.test(text.slice(0, offset)) ? 0 : 0);
    }
    function syncCaretBar() {
      var scroller = host.parentElement;
      if (source.readOnly || document.activeElement !== source || !source.getClientRects().length) {
        if (caretBar) caretBar.hidden = true;
        return;
      }
      if (!caretBar) {
        caretBar = document.createElement('div');
        caretBar.className = 'source-caret';
        caretBar.setAttribute('aria-hidden', 'true');
        scroller.insertBefore(caretBar, scroller.firstChild);
      }
      var style = getComputedStyle(source);
      var fontSize = parseFloat(style.fontSize);
      var lineHeight = parseFloat(style.lineHeight) || fontSize * 1.75;
      var upto = source.value.slice(0, source.selectionStart);
      var linesAll = upto.split('\n');
      var line = linesAll.length - 1;
      var lineText = linesAll[line] || '';
      var emUnits = 0;
      for (var i = 0; i < lineText.length; i++) emUnits += charWidth(lineText.charCodeAt(i));
      var caretX = parseFloat(style.paddingLeft) + emUnits * fontSize - source.scrollLeft;
                                                               
                                                               
      var caretY = parseFloat(style.paddingTop) + line * lineHeight + (lineHeight - fontSize * 1.29) / 2 - 4;
      caretBar.hidden = source.scrollLeft > caretX + fontSize * 40;
      caretBar.style.left = caretX + 'px';
      caretBar.style.top = caretY + 'px';
      caretBar.style.height = Math.round(fontSize * 1.29) + 'px';
    }
    function syncCurrent() {
      var scroller = host.parentElement;
      if (!source.value.length || !source.getClientRects().length) {
        if (currentBar) currentBar.hidden = true;
        if (caretBar) caretBar.hidden = true;
        return;
      }
      if (!currentBar) {
        currentBar = document.createElement('div');
        currentBar.className = 'source-currentline';
        currentBar.setAttribute('aria-hidden', 'true');
        scroller.insertBefore(currentBar, scroller.firstChild);
      }
      var line = source.value.slice(0, source.selectionStart).split('\n').length - 1;
      var style = getComputedStyle(source);
      var lineHeight = parseFloat(style.lineHeight) || parseFloat(style.fontSize) * 1.75;
                                                       
                                                 
                                              
      var bar = Math.round(lineHeight * 0.72);
      currentBar.hidden = false;
      currentBar.style.top = (parseFloat(style.paddingTop) + line * lineHeight + (lineHeight - bar) / 2) + 'px';
      currentBar.style.height = bar + 'px';
      currentBar.style.transform = 'translateX(' + (-source.scrollLeft) + 'px)';
      syncCaretBar();
      var numbers = scroller.querySelector('.line-numbers');
      if (numbers && numbers.children.length) {
        var previous = numbers.querySelector('.current');
        if (previous) previous.classList.remove('current');
        var marker = numbers.children[Math.min(line, numbers.children.length - 1)];
        if (marker) marker.classList.add('current');
      }
    }
    function update() {
      try {
        host.innerHTML = render(source.value);
        host.parentElement.classList.add('source-highlighted');
      } catch (_) {
                                 
        host.innerHTML = '';
        host.parentElement.classList.remove('source-highlighted');
      }
      syncCurrent();
    }
    source.addEventListener('input', update);
                                        
    source.addEventListener('scroll', function () { host.scrollLeft = source.scrollLeft; syncCurrent(); });
                                                                     
    ['keyup', 'click'].forEach(function (type) { source.addEventListener(type, syncCurrent); });
    document.addEventListener('selectionchange', function () { if (document.activeElement === source) syncCurrent(); });
    window.addEventListener('vex-content-changed', update);
    update();
    return { update: update };
  }

  window.VexSourceHighlight = { render: render, attach: attach };
})();
