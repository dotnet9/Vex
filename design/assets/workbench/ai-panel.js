(function () {
  'use strict';
  var esc = function (value) { return String(value).replace(/[&<>"']/g, function (c) { return { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]; }); };
  var t = function (text) { return window.VexL ? VexL.label(text) : text; };
  var pane = document.getElementById('ai-workspace');
  if (!pane) return;

  var query = new URLSearchParams(location.search);
  var prefs = function () { return window.VexPreferences || { values: {} }; };
  var adapter = null;
  function providers() {
    try {
      var list = JSON.parse((prefs().values || {}).aiProvidersJson || '[]');
      return Array.isArray(list) ? list : [];
    } catch (error) { return []; }
  }
  function activeSelection() {
    var values = prefs().values || {};
    var providerId = values.aiActiveProvider, modelId = values.aiActiveModel;
    if (!providerId || !modelId) return null;
    var provider = providers().find(function (item) { return item.id === providerId; });
    if (!provider) return null;
    var model = provider.models ? provider.models.find(function (item) { return item.id === modelId && item.enabled; }) : null;
    return model ? { provider: provider, model: model } : null;
  }
  var configured = function () {
    var active = activeSelection();
    if (!active) return false;
    return !!(String(active.provider.baseUrl || '').trim() && String(active.provider.apiKey || '').trim());
  };
  function docApi() {
    if (adapter && adapter.getText && adapter.replaceText) return adapter;
    var el = document.getElementById('markdown-input');
    if (!el) return null;
    return {
      getText: function () { return el.value; },
      replaceText: function (text) { el.value = text; el.dispatchEvent(new Event('input')); }
    };
  }

  var contextMode = 'document';
  var lastSelection = null;
  var messages = [];
  var streamTimer = 0, paintTimer = 0, placed = false;

  var OPS = {
    read: { label: '转到阅读视图', action: 'view-read' },
    edit: { label: '回到编辑', action: 'view-edit' },
    table: { label: '插入表格', action: 'insert-table' },
    exportHtml: { label: '导出 HTML', action: 'export-html' },
    git: { label: '打开 Git 面板', action: 'mode-git' },
    dark: { label: '切换深色主题', theme: 'dark' },
    light: { label: '切换浅色主题', theme: 'light' },
    focus: { label: '进入专注模式', action: 'toggle-focus' },
    present: { label: '开始演示', action: 'presentation' }
  };

  var DEMOS = {
    polish: '## 润色结果\n\n原文语义保持不变，做了三处调整：\n\n- **句式**：长句拆分为短句，节奏更接近技术博客\n- **用词**：将「进行」「完成」等弱动词替换为具体动词\n- **结构**：补充了一段导语，先给结论再展开\n\n> 润色只改表达，不改事实。若某处改动不合意，可在结果上继续追问。',
    translate: '## Translation\n\nThe renderer keeps the document as the single source of truth: streaming output, on-demand diagram materialization and height preservation all read from the same snapshot.\n\n1. Parse the incoming chunk\n2. Patch the block model in place\n3. Re-render only the affected blocks\n\nThe editor never writes back unless you accept the result.',
    continue: '（接续上文）\n\n下一个问题是**节流频率**。每 100 毫秒提交一次整篇重渲染在五万字文档上仍然偏重，更好的做法是让渲染层接受「增量补丁」：只对光标所在块做布局，其余块复用上一次的测量结果。这样打字机模式与流式输出可以共用同一条管线，成本从 O(全文) 降到 O(单块)。\n\n再往后的优化方向是测量缓存：块高度以「源码 + 配色 + 排版档位」为键，三者不变则直接命中。',
    summarize: '## 全文摘要\n\n这篇文档围绕三个主题展开：\n\n1. **排版令牌**：字号、行距与密度的分层设计，一次广播全局生效\n2. **渲染管线**：正文是唯一来源，阅读视图与导出共享同一份快照\n3. **性能预算**：连续输入帧率优先，派生工作全部延后到空闲期\n\n结论：当前结构足以支撑五万字长文的流畅编辑，下一步值得投入的是块级增量渲染。',
    chat: '收到。这里演示的是**内置演示响应**——真实实现里，这一步会把你的输入与所选上下文组装成请求，发给设置中配置的 OpenAI 兼容服务，并逐 token 流式返回。\n\n```mermaid\nflowchart LR\n  A[输入] --> B[组装上下文]\n  B --> C[流式请求]\n  C --> D[实时渲染]\n  D --> E[落稿或执行]\n```\n\n除了写文档，我也能直接操作软件：试试下面的操作按钮，或输入「切换深色主题」「打开 Git 面板」。'
  };

  var PROMPTS = { polish: '润色以下内容', translate: '翻译以下内容', continue: '续写本文', summarize: '摘要全文' };

  var INTENTS = [
    { re: /阅读|read/i, reply: '好的。转到阅读视图后按排版连续滚动，正文仍是唯一来源；点「回到编辑」即可返回。', ops: ['read', 'edit'] },
    { re: /表格|table/i, reply: '在光标处插入一个演示表格。插入属于正文修改，会进入统一历史，Ctrl+Z 可撤销。', ops: ['table'] },
    { re: /导出|export/i, reply: '直接调起导出流程，生成 HTML 副本；导出不改变保存基线。', ops: ['exportHtml'] },
    { re: /演示|present/i, reply: '进入演示模式，正文按放映节奏呈现；Esc 退出后恢复原布局。', ops: ['present'] },
    { re: /git|提交|推送/i, reply: '打开 Git 面板查看工作区变更、提交与推送。', ops: ['git'] },
    { re: /深色|暗色|dark|夜间/i, reply: '切换配色明暗；深浅只动铬层令牌，不重置正文与历史。', ops: ['dark', 'light'] },
    { re: /专注|focus/i, reply: '进入专注模式，弱化界面只留正文；F8 也可以随时切换。', ops: ['focus'] }
  ];

  function chip(key, label) {
    return '<button type="button" class="ai-chip" data-ai-context="' + key + '" aria-pressed="' + (contextMode === key) + '">' + esc(label) + '</button>';
  }

  function build() {
    var html = '';
    html += '<header class="ai-topbar">';
    html += '<span class="ai-title"><svg class="ico" aria-hidden="true"><use href="#i-sparkles"/></svg><span>' + esc(t('AI 助手')) + '</span></span>';
    html += '<span class="ai-demo-note">' + esc(t('原型演示：使用内置演示响应，不发起真实请求')) + '</span>';
    html += '<span class="ai-top-spacer"></span>';
    html += '<button type="button" class="icon-button" data-ai-close aria-label="' + esc(t('关闭')) + '"><svg class="ico" aria-hidden="true"><use href="#i-x"/></svg></button>';
    html += '</header>';
    html += '<div class="ai-context" role="group" aria-label="' + esc(t('上下文')) + '">';
    html += '<span class="ai-context-label">' + esc(t('上下文')) + '</span>';
    html += chip('selection', t('当前选区')) + chip('document', t('全文')) + chip('none', t('无上下文'));
    html += '</div>';
    html += '<div class="ai-quick" role="group" aria-label="' + esc(t('快捷动作')) + '">';
    html += '<button type="button" class="btn" data-ai-run="polish">' + esc(t('润色')) + '</button>';
    html += '<button type="button" class="btn" data-ai-run="translate">' + esc(t('翻译')) + '</button>';
    html += '<button type="button" class="btn" data-ai-run="continue">' + esc(t('续写')) + '</button>';
    html += '<button type="button" class="btn" data-ai-run="summarize">' + esc(t('摘要')) + '</button>';
    html += '<button type="button" class="btn ai-clear" data-ai-clear>' + esc(t('清空对话')) + '</button>';
    html += '</div>';
    html += '<div class="ai-msgs" id="ai-msgs" aria-live="polite"></div>';
    html += '<button type="button" class="ai-config-note" data-ai-open-settings hidden>' + esc(t('未配置 AI 服务 · 点击打开设置')) + '</button>';
    html += '<div class="ai-model-bar"><button type="button" class="ai-model-chip" data-ai-models aria-haspopup="listbox" aria-expanded="false"><svg class="ico" aria-hidden="true"><use href="#i-sparkles"/></svg><span class="ai-model-chip-label"></span><svg class="ico ai-model-caret" aria-hidden="true"><use href="#i-chevron-down"/></svg></button></div>';
    html += '<div class="ai-input-row">';
    html += '<textarea id="ai-input" class="ai-input" rows="2" placeholder="' + esc(t('向 AI 描述要做什么，或直接提问…')) + '" aria-label="' + esc(t('AI 助手')) + '"></textarea>';
    html += '<div class="ai-send-col">';
    html += '<button type="button" class="btn primary" id="ai-send">' + esc(t('发送')) + '</button>';
    html += '<button type="button" class="btn" id="ai-stop" hidden>' + esc(t('停止')) + '</button>';
    html += '</div></div>';
    pane.innerHTML = html;
    wireDrag();
  }

  function wireDrag() {
    var bar = pane.querySelector('.ai-topbar');
    if (!bar) return;
    var drag = null;
    bar.addEventListener('pointerdown', function (event) {
      if (event.button !== 0 || event.target.closest('[data-ai-close]')) return;
      var rect = pane.getBoundingClientRect();
      drag = { dx: event.clientX - rect.left, dy: event.clientY - rect.top };
      bar.setPointerCapture(event.pointerId);
      event.preventDefault();
    });
    bar.addEventListener('pointermove', function (event) {
      if (!drag) return;
      var width = pane.offsetWidth, height = pane.offsetHeight;
      var left = Math.min(Math.max(event.clientX - drag.dx, 8), window.innerWidth - width - 8);
      var top = Math.min(Math.max(event.clientY - drag.dy, 8), window.innerHeight - height - 8);
      pane.style.left = Math.round(left) + 'px';
      pane.style.top = Math.round(top) + 'px';
    });
    var release = function () { drag = null; };
    bar.addEventListener('pointerup', release);
    bar.addEventListener('lostpointercapture', release);
  }

  function placeDefault() {
    if (placed) return;
    placed = true;
    var width = pane.offsetWidth || 360;
    var height = pane.offsetHeight || 560;
    pane.style.left = Math.max(8, window.innerWidth - width - 28) + 'px';
    pane.style.top = Math.max(8, Math.min(96, window.innerHeight - height - 24)) + 'px';
  }

  function inline(text) {
    return esc(text)
      .replace(/`([^`]+)`/g, '<code>$1</code>')
      .replace(/\*\*([^*]+)\*\*/g, '<strong>$1</strong>');
  }
  function miniMarkdown(source) {
    var lines = String(source).split('\n');
    var html = '', inList = false, inCode = false, codeLang = '', codeBuf = [];
    var flushList = function () { if (inList) { html += '</ul>'; inList = false; } };
    var closeCode = function () {
      var text = codeBuf.join('\n');
      if (codeLang === 'mermaid') html += '<div class="ai-diagram" data-ai-mermaid="' + esc(text) + '"><pre><code>' + esc(text) + '</code></pre></div>';
      else html += '<pre><code>' + esc(text) + '</code></pre>';
      inCode = false; codeLang = ''; codeBuf = [];
    };
    for (var i = 0; i < lines.length; i++) {
      var line = lines[i];
      if (/^```/.test(line)) {
        if (inCode) closeCode();
        else { flushList(); inCode = true; codeLang = line.slice(3).trim(); }
        continue;
      }
      if (inCode) { codeBuf.push(line); continue; }
      var heading = /^(#{1,3})\s+(.*)$/.exec(line);
      if (heading) { flushList(); html += '<h3>' + inline(heading[2]) + '</h3>'; continue; }
      if (/^>\s?/.test(line)) { flushList(); html += '<p>' + inline(line.replace(/^>\s?/, '')) + '</p>'; continue; }
      var item = /^\s*(?:\d+\.|[-*])\s+(.*)$/.exec(line);
      if (item) {
        if (!inList) { html += '<ul>'; inList = true; }
        html += '<li>' + inline(item[1]) + '</li>';
        continue;
      }
      flushList();
      if (line.trim()) html += '<p>' + inline(line) + '</p>';
    }
    if (inCode) closeCode();
    flushList();
    return html;
  }

  function render() {
    var host = pane.querySelector('#ai-msgs');
    if (!host) return;
    var html = '';
    for (var i = 0; i < messages.length; i++) {
      var msg = messages[i];
      if (msg.role === 'user') {
        html += '<div class="ai-msg user"><span class="ai-who">' + esc(msg.who || '') + '</span><div class="ai-bubble"><div class="ai-msg-body">' + miniMarkdown(msg.text) + '</div></div></div>';
        continue;
      }
      html += '<div class="ai-msg assistant"><div class="ai-bubble"><div class="ai-msg-body">' + miniMarkdown(msg.text) + '</div></div>';
      if (!msg.done) html += '<span class="ai-status"><i class="dot"></i>' + esc(t('正在生成…')) + '</span>';
      else if (msg.stopped) html += '<span class="ai-status">' + esc(t('已停止生成')) + '</span>';
      if (msg.done && msg.result) {
        html += '<span class="ai-msg-actions">'
          + '<button type="button" class="btn" data-ai-copy="' + i + '">' + esc(t('复制结果')) + '</button>'
          + '<button type="button" class="btn" data-ai-replace="' + i + '">' + esc(t('替换选区')) + '</button>'
          + '<button type="button" class="btn" data-ai-insert="' + i + '">' + esc(t('插入光标处')) + '</button>'
          + '</span>';
      }
      if (msg.done && msg.configure) {
        html += '<span class="ai-msg-actions"><button type="button" class="btn primary" data-ai-open-settings>' + esc(t('打开设置')) + '</button></span>';
      }
      if (msg.done && msg.ops && msg.ops.length) {
        html += '<span class="ai-msg-actions">';
        for (var j = 0; j < msg.ops.length; j++) {
          var op = OPS[msg.ops[j]];
          if (op) html += '<button type="button" class="btn" data-ai-op="' + i + ':' + j + '">' + esc(t(op.label)) + '</button>';
        }
        html += '</span>';
      }
      html += '</div>';
    }
    host.innerHTML = html;
    host.scrollTop = host.scrollHeight;
    paintDiagrams(host);
    var banner = pane.querySelector('.ai-config-note');
    if (banner) banner.hidden = configured();
    var chipLabel = pane.querySelector('.ai-model-chip-label');
    if (chipLabel) {
      var active = activeSelection();
      chipLabel.textContent = active ? label(active.provider.name) + ' · ' + active.model.name : t('尚未配置模型');
    }
    if (window.VexL) VexL.sync(pane);
  }

  function label(text) {
    return window.VexL ? VexL.label(text) : text;
  }

  function closeModelMenu() {
    var menu = pane.querySelector('.ai-model-menu');
    if (menu) menu.remove();
    var chip = pane.querySelector('[data-ai-models]');
    if (chip) chip.setAttribute('aria-expanded', 'false');
  }

  function toggleModelMenu() {
    var existing = pane.querySelector('.ai-model-menu');
    if (existing) { closeModelMenu(); return; }
    var chip = pane.querySelector('[data-ai-models]');
    if (!chip) return;
    var menu = document.createElement('div');
    menu.className = 'ai-model-menu';
    menu.setAttribute('role', 'listbox');
    var list = providers().filter(function (provider) { return provider.models && provider.models.some(function (model) { return model.enabled; }); });
    var active = activeSelection();
    if (!list.length) {
      var empty = document.createElement('button');
      empty.type = 'button';
      empty.className = 'ai-model-menu-item';
      empty.textContent = t('尚未配置模型');
      empty.addEventListener('click', function () { closeModelMenu(); if (window.VexPreferences) VexPreferences.open('ai'); });
      menu.appendChild(empty);
    } else {
      list.forEach(function (provider) {
        var header = document.createElement('div');
        header.className = 'ai-model-menu-group';
        header.textContent = label(provider.name);
        menu.appendChild(header);
        provider.models.filter(function (model) { return model.enabled; }).forEach(function (model) {
          var item = document.createElement('button');
          item.type = 'button';
          item.className = 'ai-model-menu-item' + (active && active.provider.id === provider.id && active.model.id === model.id ? ' on' : '');
          item.setAttribute('role', 'option');
          item.setAttribute('aria-selected', String(!!(active && active.provider.id === provider.id && active.model.id === model.id)));
          item.innerHTML = '<span class="ai-model-menu-name"></span><span class="ai-model-menu-check">✓</span>';
          item.querySelector('.ai-model-menu-name').textContent = model.name;
          item.addEventListener('click', function () {
            if (window.VexPreferences) {
              VexPreferences.set('aiActiveProvider', provider.id);
              VexPreferences.set('aiActiveModel', model.id);
            }
            closeModelMenu();
            render();
          });
          menu.appendChild(item);
        });
      });
    }
    pane.appendChild(menu);
    chip.setAttribute('aria-expanded', 'true');
    var rect = chip.getBoundingClientRect();
    var paneRect = pane.getBoundingClientRect();
    var top = rect.top - paneRect.top - menu.offsetHeight - 6;
    if (top < 8) top = rect.bottom - paneRect.top + 6;
    menu.style.left = Math.max(8, rect.left - paneRect.left) + 'px';
    menu.style.top = Math.round(top) + 'px';
  }

  var diagramSerial = 0;
  function paintDiagrams(host) {
    if (!window.VexDiagramRendering) return;
    host.querySelectorAll('[data-ai-mermaid]:not([data-painted])').forEach(function (box) {
      box.setAttribute('data-painted', '1');
      var source = box.getAttribute('data-ai-mermaid');
      var serial = ++diagramSerial;
      VexDiagramRendering.render('ai-diagram-' + serial, source).then(function (svg) {
        if (box.isConnected) box.innerHTML = svg;
      }).catch(function () { });
    });
  }

  function schedulePaint() {
    if (paintTimer) return;
    paintTimer = setTimeout(function () { paintTimer = 0; render(); }, 80);
  }

  function contextLabel() {
    if (contextMode === 'selection') return t('当前选区');
    if (contextMode === 'document') return t('全文');
    return t('无上下文');
  }

  function setStreaming(on) {
    var stop = pane.querySelector('#ai-stop');
    var send = pane.querySelector('#ai-send');
    if (stop) stop.hidden = !on;
    if (send) send.disabled = on;
  }
  function startStream(demoKey, ops, fullText) {
    var reply = { role: 'assistant', text: '', done: false, result: true, full: fullText || DEMOS[demoKey] || DEMOS.chat, ops: ops || [] };
    messages.push(reply);
    setStreaming(true);
    render();
    var pos = 0;
    clearInterval(streamTimer);
    streamTimer = setInterval(function () {
      pos += 3 + Math.floor(Math.random() * 5);
      reply.text = reply.full.slice(0, pos);
      if (pos >= reply.full.length) finishStream(reply, false);
      else schedulePaint();
    }, 30);
  }
  function finishStream(reply, stopped) {
    clearInterval(streamTimer);
    streamTimer = 0;
    if (!stopped) reply.text = reply.full;
    reply.done = true;
    reply.stopped = !!stopped;
    setStreaming(false);
    render();
  }
  function stopStream() {
    var last = messages[messages.length - 1];
    if (last && last.role === 'assistant' && !last.done) finishStream(last, true);
  }

  function ensureConfigured() {
    if (configured()) return true;
    messages.push({ role: 'assistant', text: t('尚未配置 AI 服务，请先在偏好设置的 AI 页填写服务地址、密钥与模型。'), done: true, configure: true });
    render();
    return false;
  }

  function runAction(kind) {
    if (streamTimer) return;
    if (kind === 'summarize') contextMode = 'document';
    if (contextMode === 'selection' && (!lastSelection || !lastSelection.text)) {
      var grabbed = currentSelectionText();
      if (grabbed) lastSelection = { text: grabbed };
    }
    if (contextMode === 'selection' && (!lastSelection || !lastSelection.text)) { toast(t('没有可用选区，请先选中文字')); return; }
    if (!ensureConfigured()) return;
    messages.push({ role: 'user', text: t(PROMPTS[kind]) || PROMPTS[kind], who: contextLabel() });
    startStream(kind);
  }
  function sendInput() {
    if (streamTimer) return;
    var input = pane.querySelector('#ai-input');
    if (!input || !input.value.trim()) return;
    var text = input.value.trim();
    input.value = '';
    var intent = null;
    for (var i = 0; i < INTENTS.length; i++) if (INTENTS[i].re.test(text)) { intent = INTENTS[i]; break; }
    messages.push({ role: 'user', text: text, who: contextLabel() });
    if (!ensureConfigured()) { render(); return; }
    if (intent) startStream('chat', intent.ops, intent.reply);
    else startStream('chat', ['dark', 'git', 'read']);
  }
  function clearConversation() {
    if (streamTimer) stopStream();
    seed();
    render();
  }
  function seed() {
    messages = [{ role: 'assistant', text: t('你好，我是维刻 AI 助手。选中文字后可以一键润色、翻译、续写、摘要，也可以直接输入问题。'), done: true, ops: ['dark', 'git', 'read'] }];
  }
  function toast(text) {
    if (window.VexProto && VexProto.toast) VexProto.toast(text);
  }
  function currentSelectionText() {
    var selection = window.getSelection();
    if (selection && selection.rangeCount && !selection.isCollapsed) {
      var text = String(selection);
      if (text.trim()) return text;
    }
    var source = document.getElementById('markdown-input');
    if (source && source.selectionStart !== source.selectionEnd) return source.value.slice(source.selectionStart, source.selectionEnd);
    return '';
  }

  function applyResult(index, how) {
    var msg = messages[index];
    if (!msg || !msg.text) return;
    if (how === 'copy') {
      if (navigator.clipboard && navigator.clipboard.writeText) navigator.clipboard.writeText(msg.text).then(function () { toast(t('已复制结果到剪贴板')); }, function () { toast(t('已复制结果到剪贴板')); });
      else toast(t('已复制结果到剪贴板'));
      return;
    }
    var api = docApi();
    var doc = api ? api.getText() || '' : '';
    if (how === 'replace') {
      if (!lastSelection || !lastSelection.text || doc.indexOf(lastSelection.text) < 0) { toast(t('没有可用选区，请先选中文字')); return; }
      api.replaceText(doc.replace(lastSelection.text, function () { return msg.text; }));
      toast(t('已替换选区，可撤销'));
      return;
    }
    var at = lastSelection && lastSelection.text && doc.indexOf(lastSelection.text) >= 0
      ? doc.indexOf(lastSelection.text) + lastSelection.text.length
      : doc.length;
    api.replaceText(doc.slice(0, at) + '\n\n' + msg.text + doc.slice(at));
    toast(t('已插入到光标处'));
  }

  function runOp(op) {
    if (!op) return;
    var label = t(op.label);
    if (op.theme) {
      if (window.VexTheme) VexTheme.setMode(op.theme);
      toast(t('已执行「{0}」').replace('{0}', label));
      return;
    }
    if (op.action && window.VexProto && VexProto.handleAction) {
      VexProto.handleAction(op.action);
      toast(t('已执行「{0}」').replace('{0}', label));
    }
  }

  function syncRail() {
    var aiBtn = document.getElementById('mode-ai');
    if (aiBtn) {
      var on = !pane.hidden;
      aiBtn.classList.toggle('on', on);
      aiBtn.setAttribute('aria-pressed', String(on));
    }
  }
  function showAi() {
    pane.hidden = false;
    placeDefault();
    syncRail();
    renderContext();
    var input = pane.querySelector('#ai-input');
    if (input) input.focus({ preventScroll: true });
  }
  function hideAi() {
    if (pane.hidden) return;
    pane.hidden = true;
    syncRail();
  }
  function renderContext() {
    pane.querySelectorAll('[data-ai-context]').forEach(function (chipEl) {
      var key = chipEl.getAttribute('data-ai-context');
      var on = key === contextMode;
      chipEl.classList.toggle('on', on);
      chipEl.setAttribute('aria-pressed', String(on));
      if (key === 'selection' && lastSelection && lastSelection.text) chipEl.title = t('已选中 {0} 字').replace('{0}', lastSelection.text.length);
      else if (key === 'document') {
        var api = docApi();
        chipEl.title = api ? t('全文 {0} 字').replace('{0}', api.getText().length) : '';
      } else chipEl.title = '';
    });
  }

  function handleClick(event) {
    var modelChip = event.target.closest('[data-ai-models]');
    if (modelChip) { toggleModelMenu(); return; }
    var chipEl = event.target.closest('[data-ai-context]');
    if (chipEl) {
      contextMode = chipEl.getAttribute('data-ai-context');
      if (contextMode === 'selection' && (!lastSelection || !lastSelection.text)) {
        var text = currentSelectionText();
        if (text) lastSelection = { text: text };
      }
      renderContext();
      return;
    }
    var run = event.target.closest('[data-ai-run]');
    if (run) { runAction(run.getAttribute('data-ai-run')); return; }
    if (event.target.closest('[data-ai-clear]')) { clearConversation(); return; }
    if (event.target.closest('[data-ai-close]')) { hideAi(); return; }
    if (event.target.closest('[data-ai-open-settings]')) {
      if (window.VexPreferences) VexPreferences.open('ai');
      return;
    }
    var opBtn = event.target.closest('[data-ai-op]');
    if (opBtn) {
      var parts = opBtn.getAttribute('data-ai-op').split(':');
      var msg = messages[Number(parts[0])];
      if (msg && msg.ops) runOp(OPS[msg.ops[Number(parts[1])]]);
      return;
    }
    var copyBtn = event.target.closest('[data-ai-copy]');
    if (copyBtn) { applyResult(Number(copyBtn.getAttribute('data-ai-copy')), 'copy'); return; }
    var replaceBtn = event.target.closest('[data-ai-replace]');
    if (replaceBtn) { applyResult(Number(replaceBtn.getAttribute('data-ai-replace')), 'replace'); return; }
    var insertBtn = event.target.closest('[data-ai-insert]');
    if (insertBtn) { applyResult(Number(insertBtn.getAttribute('data-ai-insert')), 'insert'); return; }
    if (event.target.closest('#ai-send')) { sendInput(); return; }
    if (event.target.closest('#ai-stop')) { stopStream(); return; }
  }

  build();
  seed();
  render();
  pane.addEventListener('click', handleClick);
  pane.addEventListener('keydown', function (event) {
    if (event.target && event.target.id === 'ai-input' && event.key === 'Enter' && !event.shiftKey && !event.isComposing) {
      event.preventDefault();
      sendInput();
    }
  });
  document.addEventListener('keydown', function (event) {
    if (event.key !== 'Escape' || event.isComposing || event.defaultPrevented) return;
    if (pane.hidden) return;
    if (pane.querySelector('.ai-model-menu')) { closeModelMenu(); return; }
    hideAi();
  });
  document.addEventListener('pointerdown', function (event) {
    var menu = pane.querySelector('.ai-model-menu');
    if (!menu) return;
    if (menu.contains(event.target)) return;
    if (event.target.closest && event.target.closest('[data-ai-models]')) return;
    closeModelMenu();
  }, true);
  window.addEventListener('vex-language-changed', function () {
    build();
    render();
  });
  window.addEventListener('vex-preference-changed', function (event) {
    if (!event.detail || String(event.detail.key).indexOf('ai') !== 0) return;
    var banner = pane.querySelector('.ai-config-note');
    if (banner) banner.hidden = configured();
  });
  if (window.VexPreferences && VexPreferences.values) {
    ['aiBaseUrl', 'aiApiKey', 'aiModel'].forEach(function (key) { if (!(key in VexPreferences.values)) VexPreferences.values[key] = ''; });
  }

  var previousHandle = window.VexProto && VexProto.handleAction;
  if (previousHandle) {
    VexProto.handleAction = function (action, item) {
      if (action === 'mode-ai' || action === 'open-ai') {
        if (pane.hidden) showAi();
        else hideAi();
        return true;
      }
      if (action === 'ai-polish' || action === 'ai-translate' || action === 'ai-continue' || action === 'ai-summarize') {
        showAi();
        runAction(action.slice(3));
        return true;
      }
      return previousHandle.call(this, action, item);
    };
  }

  if (query.get('scenario') === 'ai' || query.get('ai') === '1') showAi();

  window.VexAiPanel = {
    show: showAi,
    hide: hideAi,
    openWithSelection: function (text) {
      if (text && String(text).trim()) lastSelection = { text: String(text) };
      contextMode = lastSelection ? 'selection' : 'document';
      showAi();
    },
    setAdapter: function (value) { adapter = value; },
    get isOpen() { return !pane.hidden; }
  };
})();
