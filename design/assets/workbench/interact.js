                                                               
                      
                                      
             
                                                    
                                        
                                                                      
                                                      
                                                                  
(function () {
                                                                  
                                                               
  document.addEventListener('keydown', function (event) {
    if (event.key === 'Tab' && !event.defaultPrevented) document.documentElement.setAttribute('data-kbd', '');
  });
  document.addEventListener('pointerdown', function () { document.documentElement.removeAttribute('data-kbd'); }, true);

  var VexProto = {
    applyTheme: function (key) {
      window.VexTheme.setMode(key);
    }
  };
  window.VexProto = VexProto;

                                                
  var toastWrap = null;
  VexProto.toast = function (msg) {
    if (!toastWrap) {
      toastWrap = document.createElement('div');
      toastWrap.className = 'proto-toast-wrap';
      toastWrap.setAttribute('role', 'status');
      toastWrap.setAttribute('aria-live', 'polite');
      document.body.appendChild(toastWrap);
    }
    var t = document.createElement('div');
    t.className = 'proto-toast';
    var text = document.createElement('span');
    text.className = 'proto-toast-text';
    text.textContent = msg;
    var close = document.createElement('button');
    close.type = 'button';
    close.className = 'proto-toast-close';
    close.setAttribute('aria-label', '关闭提示');
    close.textContent = '×';
    var done = false;
    var dismiss = function () {
      if (done) return;
      done = true;
      t.classList.remove('show');
      setTimeout(function () { t.remove(); }, 250);
    };
    close.addEventListener('click', dismiss);
    t.appendChild(text);
    t.appendChild(close);
    toastWrap.appendChild(t);
    requestAnimationFrame(function () { t.classList.add('show'); });
    setTimeout(dismiss, 1900);
  };
                                                           
                             
  VexProto.toastKey = function (key) {
    var args = Array.prototype.slice.call(arguments, 1);
    var value = window.VexL && window.VexL.get ? window.VexL.get(key) : key;
    if (typeof value === 'string')
      value = value.replace(/\{(\d)\}/g, function (m, i) { return args[+i] !== undefined ? args[+i] : m; });
    VexProto.toast(typeof value === 'string' ? value : key);
  };

                                                                 
  var THEME_ITEMS = [
    { label:'跟随系统', action:'theme', arg:'system', check:true }, { label:'浅色', action:'theme', arg:'light', check:true }, { label:'深色', action:'theme', arg:'dark', check:true }, { sep:true }
  ].concat(VexPalettes.map(function(p){return {label:p.label,action:'palette',arg:p.key,check:true};}));

  var MENUS = [
    { key: 'file', label: '文件(F)', items: [
      { label: '新建', gesture: 'Ctrl+N', action: 'new' },
      { label: '从模板新建…', action: 'new-from-template' },
      { label: '新建窗口', gesture: 'Ctrl+Shift+N', action: 'new-window' },
      { sep: true },
      { label: '打开…', gesture: 'Ctrl+O', action: 'open' },
      { label: '打开文件夹…', action: 'open-folder' },
      { label: '添加文件夹到工作区…', action: 'add-folder-to-workspace' },
      { label: '演示文档', action: 'open-samples' },
      { label: '快速打开…', gesture: 'Ctrl+P', action: 'quick-open' },
      { label: '最近打开', sub: [
        { label: '排版与写作.md', action: 'open-sample', arg: 0 },
        { label: '图文与链接.md', action: 'open-sample', arg: 1 },
        { label: '数学与化学.md', action: 'open-sample', arg: 2 },
        { sep: true }, { label: '清空最近记录', toast: '最近记录已清空（演示）' }
      ]},
      { sep: true },
      { label: '保存', gesture: 'Ctrl+S', action: 'save' },
      { label: '另存为…', gesture: 'Ctrl+Shift+S', action: 'save-as' },
      { label: '另存为模板…', action: 'save-as-template' },
      { label: '重命名', act: 'dlg-rename' },
      { label: '本地历史…', act: 'dlg-history' },
      { sep: true },
      { label: '导出', sub: [
        { label: '导出 HTML', action: 'export-html' }, { label: '导出 MD', action: 'export-md' }, { label: '导出 PDF', action: 'export-pdf' },
        { label: '导出 PNG 长图', toast: 'PNG 长图导出（桌面版操作演示）' },
        { label: '导出 Word（.docx）', toast: 'Word 导出（桌面版操作演示）' },
        { label: '导出 PowerPoint（.pptx）', action: 'export-pptx' }, { sep: true },
        { label: '复制到微信公众号', action: 'copy-wechat' },
        { label: '复制到知乎', action: 'copy-zhihu' },
        { label: '复制到稀土掘金', action: 'copy-juejin' }
      ]},
      { label: '导入', sub: [
        { label: '从 HTML 导入…', toast: 'HTML 导入（桌面版操作演示）' },
        { label: '从 PDF 导入…', toast: 'PDF 导入（桌面版操作演示）' },
        { label: '从 Word 导入…', toast: 'Word 导入（桌面版操作演示）' }
      ]},
      { label: '打印预览', gesture: 'Ctrl+Shift+P', action: 'print' },
      { sep: true },
      { label: '打开文件位置', toast: '在系统文件管理器中定位（桌面版操作演示）' },
      { label: '选择编码重新打开', sub: ['UTF-8', 'UTF-8 BOM', 'GB18030', 'Big5'].map(function (label) {
        return { label: label, toast: '按 ' + label + ' 重新读取（桌面版操作演示）' };
      })},
      { sep: true }, { label: '从工作区移除…', danger: true, act: 'dlg-delete' },
      { label: '删除文档…', danger: true, toast: '删除文档（桌面版操作演示）' },
      { label: '关闭文档', gesture: 'Ctrl+W', action: 'close' }
    ]},
    { key: 'view', label: '视图(V)', items: [
      { label: '显示行号', check: true, action: 'toggle-lines' }, { label: '显示词数', check: true, action: 'toggle-word-count' },
      { label: '显示文档水印', check: true, action: 'toggle-watermark' }, { label: '界面动效', check: true, action: 'toggle-motion' },
      { sep: true },
      { label: '演示模式', gesture: 'F6', action: 'presentation' },
      { label: '专注模式', gesture: 'F8', check: true, action: 'toggle-focus' }, { label: '打字机模式', check: true, action: 'toggle-typewriter' },
      { sep: true },
      { label: '自动配对输入', check: true, action: 'toggle-pairs' },
      { sep: true },
      { label: '全屏', gesture: 'F11', check: true, action: 'toggle-fullscreen' },
      { label: '保持窗口在最前', check: true, action: 'toggle-topmost' }
    ]},
    { key: 'git', label: 'Git', items: [
      { label: '拉取', action: 'git-pull' },
      { label: '推送', action: 'git-push' },
      { label: '获取', action: 'git-fetch' },
      { sep: true },
      { label: '新建分支…', action: 'git-new-branch' },
      { label: '合并分支…', action: 'git-merge' },
      { sep: true },
      { label: '打 tag…', action: 'git-create-tag' },
      { label: '推送 tag', action: 'git-push-tag' },
      { sep: true },
      { label: '初始化本地仓库', action: 'git-init' },
      { label: '远程设置…', action: 'git-remote' }
    ]},
    { key: 'help', label: '帮助(H)', items: [
      { label: '命令面板', gesture: 'F1', action: 'command-palette' }, { sep: true },
      { label: '新手引导', action: 'guide' }, { label: '更新日志', act: 'dlg-doc', arg: '更新日志' },
      { label: '鸣谢', act: 'dlg-doc', arg: '鸣谢' }, { sep: true },
      { label: '官方网站', toast: '官方网站：codewf.com' }, { label: '反馈', toast: '反馈入口：github.com/dotnet9/Vex/issues' },
      { label: '检查更新', act: 'dlg-update' }, { label: '关于 Vex', act: 'dlg-about' }
    ]}
  ];
                                       
                                                                 
                                                  
                                      
  if (new URLSearchParams(location.search).get('platform') === 'macos') MENUS.unshift({key:'app',label:'Vex',items:[{label:'关于 Vex',act:'dlg-about'},{label:'偏好设置…',gesture:'⌘,',action:'preferences'},{sep:true},{label:'退出 Vex',gesture:'⌘Q',action:'exit-app'}]});
  VexProto.menuData = MENUS;
  var menuNav = document.querySelector('.tb-menu');
  menuNav.innerHTML = MENUS.map(function (menu) { return '<button class="tb-menuitem" type="button" aria-haspopup="true" aria-expanded="false">' + menu.label + '</button>'; }).join('');

                                
  var openMenuKey = null;
  var menuHost = null;
  var menuTrigger = null;
  var hoverSwitch = false;
  var switchMenu = null;
  var submenus = [];
  function hideSubmenu(sub) {
    clearTimeout(sub._openTimer); clearTimeout(sub._hideTimer);
    sub.hidden = true; sub._owner.setAttribute('aria-expanded','false');
    submenus.filter(function (item) { return item._owner.closest('.submenu') === sub; }).forEach(hideSubmenu);
  }
  function clearSubmenus() { submenus.forEach(function (sub) { clearTimeout(sub._openTimer); clearTimeout(sub._hideTimer); sub.remove(); }); submenus = []; }
  function closeOpenMenu(restoreFocus) {
    var trigger = menuTrigger;
    clearSubmenus();
    if (menuHost) menuHost.hidden = true;
    openMenuKey = null;
    menuTrigger = null;
    document.querySelectorAll('.tb-menuitem.open').forEach(function (m) { m.classList.remove('open'); });
    document.querySelectorAll('.tb-menuitem').forEach(function (m) { m.setAttribute('aria-expanded', 'false'); });
    if (restoreFocus === true && trigger?.isConnected) trigger.focus({preventScroll:true});
  }
  VexProto.closeMenu = closeOpenMenu;

  function fitMenu(menu, availableHeight) {
                                                                               
    menu.style.maxHeight = ''; menu.style.overflowY = '';
    menu.classList.remove('menu-compact');
    if (menu.offsetHeight > availableHeight) menu.classList.add('menu-compact');
    if (menu.offsetHeight > availableHeight) {
      menu.style.maxHeight = Math.max(64, availableHeight) + 'px';
      menu.style.overflowY = 'auto';
    }
  }

  function menuBounds() {
    var app = document.querySelector('.app-window').getBoundingClientRect();
    return {left:Math.max(8,app.left + 6),right:Math.min(innerWidth - 8,app.right - 6),top:Math.max(8,app.top + 6),bottom:Math.min(innerHeight - 8,app.bottom - 6)};
  }

  function focusItem(menu, last) {
    var items = menu.querySelectorAll('.menu-item:not([aria-disabled=true])');
    var target=last ? items[items.length - 1] : items[0];
    target?.focus({preventScroll:true});target?.scrollIntoView({block:'nearest'});
  }

  function buildItem(it, toastAll, depth) {
    depth = depth || 0;
    if (it.sep) { var s = document.createElement('div'); s.className = 'menu-sep'; s.setAttribute('role','separator'); return s; }
    if (it.check && it.action && VexProto.isActionChecked) it.on = VexProto.isActionChecked(it.action, it);
    if (it.action === 'theme') it.on = document.documentElement.dataset.themeMode === it.arg;
    if (it.action === 'palette') it.on = document.documentElement.dataset.palette === it.arg;
    var el = document.createElement('div');
    el.dataset.menuLabel = it.label;
    if (it.action || it.act) el.dataset.menuAction = it.action || it.act;
    el.tabIndex = -1;
    var disabled = typeof it.disabled === 'function' ? it.disabled() : !!it.disabled;
    if (disabled) { el.setAttribute('aria-disabled','true'); el.tabIndex = -1; }
    el.setAttribute('role', it.check ? 'menuitemcheckbox' : 'menuitem');
    if (it.check) el.setAttribute('aria-checked', String(!!it.on));
    el.addEventListener('keydown', function (event) {
      if (event.target !== el) return;
      if (event.key === 'Enter' || event.key === ' ') { event.preventDefault(); event.stopPropagation(); el.click(); }
      if (['ArrowDown','ArrowUp','Home','End'].includes(event.key)) {
        event.preventDefault(); event.stopPropagation();
        var menu = el.closest('[role=menu]'), siblings = Array.from(menu.querySelectorAll('.menu-item:not([aria-disabled=true])'));
        var index = event.key === 'Home' ? 0 : event.key === 'End' ? siblings.length - 1 : (siblings.indexOf(el) + (event.key === 'ArrowDown' ? 1 : siblings.length - 1)) % siblings.length;
        submenus.filter(function (sub) {return sub._owner.closest('[role=menu]') === menu;}).forEach(hideSubmenu);
        siblings[index]?.focus({preventScroll:true});siblings[index]?.scrollIntoView({block:'nearest'});
      }
      if (event.key === 'ArrowRight') { event.preventDefault(); event.stopPropagation(); if (el._sub) { el._placeSub(); focusItem(el._sub); } else if (!el.closest('.submenu')) switchMenu(1); }
      if (event.key === 'ArrowLeft' || event.key === 'Escape') {
        event.preventDefault(); event.stopPropagation();
        var parent = el.closest('.submenu');
        if (el._sub && !el._sub.hidden && event.key === 'Escape') { hideSubmenu(el._sub); return; }
        if (parent) { hideSubmenu(parent); parent._owner.focus({preventScroll:true}); }
        else if (event.key === 'ArrowLeft') switchMenu(-1);
        else closeOpenMenu(true);
      }
    });
    el.className = 'menu-item' + (it.danger ? ' danger' : '') + (it.on ? ' checked' : '') + (it.sub ? ' has-sub' : '');
    var indicator = document.createElement('span'); indicator.className = 'menu-state'; indicator.setAttribute('aria-hidden', 'true'); indicator.textContent = it.on ? '✓' : ''; el.appendChild(indicator);
    var label = document.createElement('span'); label.className = 'menu-label'; label.textContent = window.VexL ? VexL.label(it.label) : it.label; el.appendChild(label);
    if (it.gesture) {
      var g = document.createElement('span');
      g.className = 'mi-gesture';
      g.textContent = new URLSearchParams(location.search).get('platform') === 'macos' ? it.gesture.replace(/Ctrl\+/g,'⌘').replace(/Shift\+/g,'⇧').replace(/Alt\+/g,'⌥') : it.gesture;
      el.appendChild(g);
    } else if (it.sub) {
      var a = document.createElement('span');
      a.className = 'mi-arrow';
      a.setAttribute('aria-hidden','true');
      a.innerHTML = '<svg class="ico vex-expand-icon" aria-hidden="true"><use href="#i-chevron"/></svg>';
      el.appendChild(a);
    }
    if (it.sub) {
      var sub = document.createElement('div');
      sub.className = 'submenu flyout'; sub.setAttribute('role', 'menu'); sub.setAttribute('aria-label', window.VexL ? VexL.label(it.label) : it.label);
      sub._owner = el; sub._depth = depth; sub.dataset.parentLabel = it.label;
      sub.id = 'vex-submenu-' + submenus.length; submenus.push(sub);
      sub.hidden = true; document.body.appendChild(sub);
      el.setAttribute('aria-haspopup','menu'); el.setAttribute('aria-expanded','false'); el.setAttribute('aria-controls',sub.id);
      it.sub.forEach(function (s) { sub.appendChild(buildItem(s,toastAll,depth+1)); });
      function placeSub() {
        clearTimeout(sub._openTimer); clearTimeout(sub._hideTimer);
        submenus.filter(function (s) { return s._depth >= depth && s !== sub; }).forEach(hideSubmenu);
        var r = el.getBoundingClientRect();
        var bounds = menuBounds();
        sub.hidden = false;
        fitMenu(sub, bounds.bottom - bounds.top);
        var parent = el.closest('[role=menu]').getBoundingClientRect();
        var right = parent.right + 4, left = parent.left - sub.offsetWidth - 4;
        var flip = right + sub.offsetWidth > bounds.right;
        sub.dataset.side = flip ? 'left' : 'right';
        sub.style.left = Math.max(bounds.left, Math.min(flip ? left : right, bounds.right - sub.offsetWidth)) + 'px';
        sub.style.top = Math.max(bounds.top, Math.min(r.top - 6, bounds.bottom - sub.offsetHeight)) + 'px';
        el.setAttribute('aria-expanded','true');
      }
      function branchHovered(menu) { return menu.matches(':hover') || submenus.some(function (child) { return child._owner.closest('.submenu') === menu && !child.hidden && branchHovered(child); }); }
      function scheduleHide() { clearTimeout(sub._hideTimer); sub._hideTimer = setTimeout(function () { if (!window.VexGuide?.active && !branchHovered(sub) && !el.matches(':hover')) hideSubmenu(sub); },220); }
      el.addEventListener('mouseenter', function () { if(!window.VexGuide?.active||VexGuide.allows(el)) { clearTimeout(sub._openTimer); sub._openTimer = setTimeout(placeSub,120); } });
      el.addEventListener('mouseleave', function () { clearTimeout(sub._openTimer); scheduleHide(); });
      sub.addEventListener('mouseenter', function () { clearTimeout(sub._hideTimer); });
      sub.addEventListener('mouseleave',scheduleHide);
      el._placeSub = placeSub;
      el._sub = sub;
    }
    el.addEventListener('click', function (e) {
      e.stopPropagation();
      if (disabled) return;
      if (it.sub) {
        el._placeSub();
        return;
      }
      if (it.action === 'theme' || it.action === 'palette') {
        if (it.action === 'palette') window.VexTheme.setPalette(it.arg);
        else VexProto.applyTheme(it.arg);
        closeOpenMenu();
        VexProto.toastKey('ToastThemeSwitched', it.label);
        return;
      }
      if (it.toast) { closeOpenMenu(); VexProto.toast(it.toast); return; }
      if (it.action && typeof VexProto.handleAction === 'function') {
        closeOpenMenu();
        var handled = VexProto.handleAction(it.action, it);
        if (handled !== false) return;
      }
      closeOpenMenu();
      if (it.act && typeof VexProto.handleAction === 'function') {
        VexProto.handleAction(it.act, it);
        return;
      }
      var msg = it.toast || (toastAll ? toastAll.replace('%s', it.label) : null);
      if (msg) VexProto.toast(msg);
    });
    return el;
  }

  VexProto.attachMenuBar = function (nav) {
    var host = document.createElement('div');
    host.className = 'menu-flyout';
    host.hidden = true;
    nav.setAttribute('role','menubar');
    menuHost = host;
    var bar = nav.parentNode;
    bar.style.position = 'relative';
    bar.appendChild(host);
    var buttons = Array.from(nav.querySelectorAll('.tb-menuitem'));
    function activate(item) {
      buttons.forEach(function (button) {button.tabIndex = button === item ? 0 : -1;button.classList.toggle('open',button === item);});
    }
    switchMenu = function (direction) {
      var next = buttons[(buttons.indexOf(menuTrigger) + direction + buttons.length) % buttons.length];
      openFor(next); focusItem(host);
    };

    function openFor(item, fromHover) {
      var key = item.getAttribute('data-menu');
      var data = MENUS.filter(function (m) { return m.label === key || m.key === key; })[0];
      if (!data) return;
      clearSubmenus(); host.innerHTML = '';
      window.VexTypography?.close(); window.VexWorkspace?.closeAppearance();
      var languageMenu = document.getElementById('vex-language-menu'); if (languageMenu) languageMenu.open = false;
      var box = document.createElement('div');
      box.className = 'flyout';
      data.items.forEach(function (it) { box.appendChild(buildItem(it, data.toastAll)); });
      host.appendChild(box);
      nav.querySelectorAll('.tb-menuitem').forEach(function (button) { button.setAttribute('aria-expanded', 'false'); });
      item.setAttribute('aria-expanded', 'true');
      box.setAttribute('role', 'menu');
      box.id = 'vex-menu-' + data.key; box.setAttribute('aria-labelledby',item.id); item.setAttribute('aria-controls',box.id);
      host.hidden = false;
      host.style.left = item.getBoundingClientRect().left - bar.getBoundingClientRect().left + 'px';
      host.style.top = (nav.offsetTop + nav.offsetHeight + 2) + 'px';
      var app = menuBounds();
      fitMenu(box, app.bottom - host.getBoundingClientRect().top);
      var bounds = host.getBoundingClientRect();
      host.style.left = Math.max(app.left, Math.min(bounds.left, app.right - bounds.width)) - bar.getBoundingClientRect().left + 'px';
      openMenuKey = data.key;
      menuTrigger = item; hoverSwitch = !!fromHover; activate(item);
    }

    nav.querySelectorAll('.tb-menuitem').forEach(function (item, index) {
      var key = MENUS[index].key;
      item.id = 'vex-menu-trigger-' + key;
      item.tabIndex = index === 0 ? 0 : -1;
      item.setAttribute('role','menuitem'); item.setAttribute('aria-haspopup','menu');
      item.setAttribute('data-menu', MENUS[index].label);
      item.addEventListener('click', function (e) {
        e.stopPropagation();
        if (openMenuKey === key && !hoverSwitch) { closeOpenMenu(); return; }
        closeOpenMenu();
        item.classList.add('open');
        openFor(item);
      });
      item.addEventListener('keydown', function (event) {
        if (event.key === 'ArrowDown' || event.key === 'ArrowUp') { event.preventDefault(); event.stopPropagation(); openFor(item); focusItem(host,event.key === 'ArrowUp'); }
        if (event.key === 'ArrowLeft' || event.key === 'ArrowRight') { event.preventDefault(); event.stopPropagation(); var next = buttons[(index + (event.key === 'ArrowRight' ? 1 : buttons.length - 1)) % buttons.length]; if (openMenuKey) openFor(next); else buttons.forEach(function (button) {button.tabIndex = button === next ? 0 : -1;}); next.focus(); }
      });
      item.addEventListener('mouseenter', function () {
        if(window.VexGuide?.active&&!VexGuide.allows(item))return;
        if (openMenuKey && openMenuKey !== key) {
          document.querySelectorAll('.tb-menuitem.open').forEach(function (m) { m.classList.remove('open'); });
          item.classList.add('open');
          openFor(item, true);
        }
      });
    });

    document.addEventListener('pointerdown', function (event) { if (!event.target.closest('.tb-menu,.menu-flyout,.submenu,.tour-card')) closeOpenMenu(); });
    document.addEventListener('click', function (event) { if (!event.target.closest('.tb-menu,.menu-flyout,.submenu,.tour-card')) closeOpenMenu(); });
    document.addEventListener('keydown', function (event) {
      if (event.key === 'Escape' && openMenuKey) { event.preventDefault(); closeOpenMenu(true); }
      if (event.key === 'Tab' && openMenuKey) closeOpenMenu(true);
      if (!event.altKey || event.ctrlKey || event.metaKey || event.isComposing) return;
      var item = buttons.find(function (button) {return button.dataset.menu.match(/\((.)\)/)?.[1].toLowerCase() === event.key.toLowerCase();});
      if (item && (!window.VexGuide?.active || VexGuide.allows(item))) { event.preventDefault(); openFor(item); focusItem(host); }
    });
    window.addEventListener('resize',function () {closeOpenMenu();});
    window.addEventListener('blur',function () {closeOpenMenu();});
  };
})();
