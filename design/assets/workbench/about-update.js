                                                     
                                             
(function () {
  const $ = id => document.getElementById(id);
                                                                                                                      
                                                           
  const SCENARIOS = ['available','current','missing','check-failed','download-failed','checksum-failed','install-failed'];
  const queryScenario = new URLSearchParams(location.search).get('update');
  let state = 'idle', scenario = SCENARIOS.includes(queryScenario) ? queryScenario : 'available', retry = 'checking', timer, progressTimer, generation = 0;
  let lastRatio = null;                
  const failures = new Set();
  const newer = [];                                    
  const download = { total: 89.7, done: 0 };
  const DOWNLOAD_TICKS = 28;                        
  let tick = 0;

  const failureMessages = () => ({
    'check-failed': T('检查失败，请重试。', '檢查失敗，請重試。', 'Check failed — please retry.', '確認に失敗しました。再試行してください。'),
    'download-failed': T('下载失败，请重试。', '下載失敗，請重試。', 'Download failed — please retry.', 'ダウンロードに失敗しました。再試行してください。'),
    'checksum-failed': T('校验失败，请重新下载。', '校驗失敗，請重新下載。', 'Checksum mismatch — download again.', 'チェックサム不一致。再ダウンロードしてください。'),
    'install-failed': T('安装失败，请重试。', '安裝失敗，請重試。', 'Install failed — please retry.', 'インストールに失敗しました。再試行してください。')
  });
  const TAGS = { '新增':'tag-new', '优化':'tag-opt', '修复':'tag-fix', '删除':'tag-remove' };

  function VexEsc(text) { return text.replace(/[&<>"]/g, ch => ({ '&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;' }[ch])); }
                                                 
                                                             
  function T(zh, ht, en, ja) {
    if (!window.VexL || VexL.culture === 'zh-CN') return zh;
    return { 'zh-Hant': ht, 'en-US': en, 'ja-JP': ja }[VexL.culture] || en;
  }
  const TAG_WORDS = {
    '新增': ['新增', 'New', '新機能'], '优化': ['優化', 'Improved', '改善'],
    '修复': ['修復', 'Fixed', '修正'], '删除': ['刪除', 'Removed', '削除']
  };
  function TTag(tag) { const w = TAG_WORDS[tag]; return w ? T(tag, w[0], w[1], w[2]) : tag; }

  function releaseIndex() {
    const text = (window.VexDocuments && VexDocuments.changelog && VexDocuments.changelog.text) || '';
    const sections = [];
                                                  
    const pattern = /\n## V(\d+(?:\.\d+)+)（([^）\n]+)）\n([\s\S]*?)(?=\n## V\d+(?:\.\d+)+（|$)/g;
    let match;
    while ((match = pattern.exec('\n' + text))) sections.push({ version: match[1], date: match[2].trim(), body: match[3].trim() });
    return sections;
  }
  function compareVersion(a, b) {
    const left = a.split('.').map(Number), right = b.split('.').map(Number);
    for (let i = 0; i < 3; i++) if ((left[i] || 0) !== (right[i] || 0)) return (left[i] || 0) - (right[i] || 0);
    return 0;
  }
  function currentVersion() { return (window.VexProject ? VexProject.version : '').split('+')[0]; }
  function releaseDate(version) {
    const found = releaseIndex().find(item => item.version === version);
    return found ? found.date : '';
  }
                                                                  
                                                          
                                                 
  function typedEntries(body) {
    return body.split(/\r?\n/).map(line => line.trim()).filter(Boolean).map(line => {
      const m = /^- (?:[^\[]*)\[(新增|优化|修复|删除)\]-(.*)$/.exec(line);
      return m ? { tag: m[1], text: m[2] } : { tag: null, text: line.replace(/^- /, '') };
    });
  }

  function renderChanges() {
    const list = $('update-list');
    list.innerHTML = newer.map(item => {
      const header = newer.length > 1
        ? '<div class="update-version"><strong>V' + item.version + '</strong><span class="update-date">' + item.date + T(' 发布', ' 發布', ' released', ' リリース') + '</span></div>'
        : '';
      const entries = typedEntries(item.body).map(entry =>
        '<li>' + (entry.tag ? '<span class="update-tag ' + TAGS[entry.tag] + '">' + TTag(entry.tag) + '</span>' : '') + '<span>' + VexEsc(entry.text) + '</span></li>'
      ).join('');
      return header + '<ul class="update-entries">' + entries + '</ul>';
    }).join('');
  }

  function setHero(title, sub) {
    $('update-phase-title').textContent = title;
    $('update-phase-sub').textContent = sub;
    $('update-phase-sub').hidden = !sub;
  }
  function setActions(buttons) {
    const row = $('update-actions');
    row.replaceChildren();
    buttons.forEach(spec => {
      const button = document.createElement('button');
      button.className = 'btn sm' + (spec.primary ? ' primary' : '');
      button.textContent = spec.label;
      button.onclick = spec.onClick;
      row.appendChild(button);
    });
  }
  function setProgress(ratio) {
    lastRatio = ratio;
    $('update-progress').hidden = ratio == null;
    pillSync();
    if (ratio == null) return;
    const percent = Math.min(100, Math.round(ratio * 100));
    $('update-progress-bar').style.transform = 'scaleX(' + (percent / 100) + ')';
    $('update-progress-num').textContent = percent + '%';
  }
  function render() {
    const current = currentVersion();
    const latest = newer.length ? newer[0] : null;
    switch (state) {
      case 'checking':
        setHero(T('正在检查更新...', '正在檢查更新...', 'Checking for updates…', '更新を確認中…'), T('正在连接服务器，请稍候...', '正在連接伺服器，請稍候...', 'Connecting to the update server…', 'サーバーに接続中です…'));
        setActions([]);
        setProgress(null);
        break;
      case 'current':
        setHero(T('已是最新版本', '已是最新版本', 'You are up to date', '最新です'),
          T('当前版本 ' + current + '（' + releaseDate(current) + ' 发布）', '目前版本 ' + current + '（' + releaseDate(current) + ' 發布）', 'Current version ' + current + ' (released ' + releaseDate(current) + ')', '現在のバージョン ' + current + '（' + releaseDate(current) + ' にリリース）'));
        setActions([{ label: T('检查更新', '檢查更新', 'Check again', '更新を確認'), onClick: () => operation('checking') }]);
        setProgress(null);
        break;
      case 'available':
        setHero(T('Vex最新' + latest.version + '版本来了！', 'Vex最新' + latest.version + '版本來了！', 'Vex ' + latest.version + ' is here!', 'Vex ' + latest.version + ' が登場！'),
          T('您目前使用版本为' + current + '版本，新版本更新日志如下：', '您目前使用版本為' + current + '版本，新版本更新日誌如下：', 'You are on ' + current + '. Release notes since then:', '現在のバージョンは ' + current + '。最新の更新ログ：'));
        setActions([
          { label: T('稍后升级', '稍後升級', 'Later', '後で更新'), onClick: closeLayer },
          { label: T('立即升级', '立即升級', 'Upgrade now', '今すぐ更新'), primary: true, onClick: () => operation('downloading') },
        ]);
        setProgress(null);
        break;
      case 'downloading':
        setHero(T('正在下载更新 ' + latest.version, '正在下載更新 ' + latest.version, 'Downloading update ' + latest.version, '更新 ' + latest.version + ' をダウンロード中'), '');
        setActions([{ label: T('取消', '取消', 'Cancel', 'キャンセル'), onClick: cancelDownload }]);
        break;
      case 'downloaded':
        setHero(T('下载完成', '下載完成', 'Download complete', 'ダウンロード完了'), T('新版本 ' + latest.version + ' 已通过校验，可以安装。', '新版本 ' + latest.version + ' 已通過校驗，可以安裝。', 'Version ' + latest.version + ' verified and ready to install.', '新バージョン ' + latest.version + ' の検証が完了し、インストールできます。'));
        setActions([
          { label: T('稍后升级', '稍後升級', 'Later', '後で更新'), onClick: () => { closeLayer(); } },
          { label: T('立即安装', '立即安裝', 'Install now', '今すぐインストール'), primary: true, onClick: () => operation('installing') },
        ]);
        setProgress(null);
        break;
      case 'installing':
        setHero(T('正在启动安装程序…', '正在啟動安裝程式…', 'Launching the installer…', 'インストーラーを起動中…'), T('更新包已下载并校验完成。启动后 Vex 将退出，安装将在独立安装程序中继续。', '更新套件已下載並校驗完成。啟動後 Vex 將退出，安裝將在獨立安裝程式中繼續。', 'The update package is verified. Vex will exit and installation continues in its own installer.', '更新パッケージの検証済み。起動後 Vex は終了し、専用インストーラーで続行します。'));
        setActions([]);
        break;
      case 'installed':
        setHero(T('更新已安装', '更新已安裝', 'Update installed', '更新をインストール済み'), T('重启应用后生效。', '重啟應用後生效。', 'Takes effect after restarting the app.', 'アプリ再起動後に有効になります。'));
        setActions([{ label: T('完成', '完成', 'Done', '完了'), onClick: () => { closeLayer(); } }]);
        setProgress(null);
        break;
      case 'failed':
        setHero(failureMessages()[scenario] || T('检查失败，请重试。', '檢查失敗，請重試。', 'Check failed — please retry.', '確認に失敗しました。再試行してください。'), '');
        setActions([{ label: T('重试', '重試', 'Retry', '再試行'), primary: true, onClick: () => operation(retry) }]);
        setProgress(null);
        break;
      case 'canceled':
        setHero('已取消', '可随时重新检查更新。');
        setActions([{ label: '检查更新', onClick: () => operation('checking') }]);
        setProgress(null);
        break;
    }
                                        
    $('update-changes').hidden = newer.length === 0;
    pillSync();
  }

  function closeLayer() { $('layer-update').hidden = true; }

                              
  function showInstallerHandoff() {
    const query = new URLSearchParams(location.search);
    const installers = { windows:'Vex-Installer-Windows.html', macos:'Vex-Installer-macOS.html', linux:'Vex-Installer-Linux.html' };
    const target = new URL(installers[query.get('platform')] || installers.windows, location.href);
    ['theme','palette','lang'].forEach(key => { const value = query.get(key); if (value) target.searchParams.set(key, value); });
    location.assign(target.href);
  }
  function cancelDownload() {
    generation++; clearTimeout(timer); clearInterval(progressTimer);
    state = 'canceled';
    render();
  }

                                          
                                      
  function collectNewer() {
    const current = currentVersion();
    newer.length = 0;
    releaseIndex().forEach(item => { if (compareVersion(item.version, current) > 0) newer.push(item); });
    newer.sort((a, b) => compareVersion(b.version, a.version));
    if (!newer.length) {
      newer.push({
        version: '99.0.0',
        date: new Date().toISOString().slice(0, 10),
        body: '- 😄[新增]-示例更新：跨版本升级时，这里列出当前版本之后的所有版本与更新日志。\n- 🔨[优化]-日志使用与正文一致的类型化标签：新增、优化、修复。',
      });
    }
  }
  function check() {
    state = 'checking'; render();
    const id = ++generation;
    timer = setTimeout(() => {
      if (id !== generation) return;
      if (scenario === 'check-failed' && !failures.has(scenario)) { failures.add(scenario); state = 'failed'; render(); return; }
      if (scenario === 'current') {
        newer.length = 0;
        state = 'current'; render();
        return;
      }
      if (scenario === 'missing') { state = 'manual'; render(); window.open('https://github.com/dotnet9/Vex/releases/latest', '_blank', 'noopener,noreferrer'); return; }
      collectNewer();
      renderChanges();
      state = 'available'; render();
    }, 250);
  }

  function startDownload() {
    state = 'downloading';
    download.done = 0; tick = 0;
    render();
    setProgress(0);
    const id = ++generation;
    progressTimer = setInterval(() => {
      if (id !== generation) { clearInterval(progressTimer); return; }
      tick++;
      download.done = Math.min(download.total, download.total * tick / DOWNLOAD_TICKS);
      const ratio = download.done / download.total;
      const minutes = Math.max(1, Math.round((DOWNLOAD_TICKS - tick) * 0.12 * 10) / 10);
      $('update-phase-sub').textContent = T('已下载 ' + download.done.toFixed(1) + ' MB / ' + download.total.toFixed(1) + ' MB · 约 ' + minutes + ' 分钟', '已下載 ' + download.done.toFixed(1) + ' MB / ' + download.total.toFixed(1) + ' MB · 約 ' + minutes + ' 分鐘', 'Downloaded ' + download.done.toFixed(1) + ' / ' + download.total.toFixed(1) + ' MB · about ' + minutes + ' min', 'ダウンロード済み ' + download.done.toFixed(1) + ' / ' + download.total.toFixed(1) + ' MB · 約 ' + minutes + ' 分');
      $('update-phase-sub').hidden = false;
      setProgress(ratio);
      if (scenario === 'download-failed' && tick === 4 && !failures.has(scenario)) { clearInterval(progressTimer); failures.add(scenario); state = 'failed'; render(); setProgress(null); return; }
      if (scenario === 'checksum-failed' && tick === DOWNLOAD_TICKS && !failures.has(scenario)) { clearInterval(progressTimer); failures.add(scenario); state = 'failed'; render(); setProgress(null); return; }
      if (tick >= DOWNLOAD_TICKS) {
        clearInterval(progressTimer);
        state = 'downloaded'; render();
        if ($('layer-update').hidden && window.VexProto) VexProto.toast('新版本已就绪 · 点击标题栏「重启以更新」');
      }
    }, 120);
  }

  function operation(next) {
    retry = next;
    if (next === 'checking') { check(); return; }
    if (next === 'downloading') { startDownload(); return; }
    if (next === 'installing') {
      state = 'installing'; render();
      const id = ++generation;
      timer = setTimeout(() => {
        if (id !== generation) return;
        if (scenario === 'install-failed' && !failures.has(scenario)) {
          failures.add(scenario);
          state = 'failed';
          render();
          return;
        }
        showInstallerHandoff();
      }, 500);
    }
  }

                                             
  $('layer-update').querySelector('[data-close]').addEventListener('click', () => {
    if (state === 'downloading') { if (window.VexProto) VexProto.toast('下载继续进行 · 进度见标题栏「更新」按钮'); return; }
    generation++; clearTimeout(timer); clearInterval(progressTimer);
  });
  $('update-minimize').addEventListener('click', () => {
    $('layer-update').hidden = true;
    if (state === 'downloading' && window.VexProto) VexProto.toast('已最小化 · 下载继续，进度见标题栏「更新」按钮');
  });
  new MutationObserver(() => {
    if ($('layer-update').hidden) {
      if (state !== 'downloading') { generation++; clearTimeout(timer); clearInterval(progressTimer); }
    } else if (state === 'downloading' || state === 'downloaded' || state === 'installing') {
      render();                         
    } else {
      newer.length = 0; check();
    }
  }).observe($('layer-update'), {attributes:true,attributeFilter:['hidden']});
  window.addEventListener('vex-language-changed', render);
                                                           
  const pillWrap = $('upd-pill-wrap'), pill = $('upd-pill'), pop = $('upd-pop');
  const PILL_GROUP = { '新增':'g-new', '优化':'g-opt', '修复':'g-fix', '删除':'g-rm' };
  function pillSync() {
    if (!pillWrap) return;
    let show = true, txt = T('更新', '更新', 'Update', '更新'), ready = false;
    if (state === 'downloading') {
      const pct = lastRatio == null ? 0 : Math.min(99, Math.round(lastRatio * 100));
      txt = T('下载中 ' + pct + '%', '下載中 ' + pct + '%', 'Downloading ' + pct + '%', 'ダウンロード中 ' + pct + '%');
      pill.style.background = 'linear-gradient(90deg, color-mix(in srgb, var(--accent) 74%, var(--fg)) ' + pct + '%, var(--accent) ' + pct + '%)';
    } else {
      pill.style.background = '';
      if (state === 'downloaded' || state === 'installing') { txt = T('重启以更新', '重啟以更新', 'Restart to update', '再起動して更新'); ready = true; }
      else if (state === 'available' || state === 'failed' || state === 'canceled') { txt = T('更新', '更新', 'Update', '更新'); }
      else if (state === 'checking') { show = newer.length > 0; }
      else show = false;                                       
    }
    pillWrap.hidden = !show;
    if (!show) return;
    pill.textContent = txt;
    pill.classList.toggle('ready', ready);
    pill.title = state === 'downloading' ? T('正在下载更新，点击恢复窗口', '正在下載更新，點擊恢復視窗', 'Downloading — click to restore the window', 'ダウンロード中。クリックで復元')
      : (state === 'downloaded' || state === 'installing') ? T('新版本已就绪，点击恢复窗口', '新版本已就緒，點擊恢復視窗', 'Update ready — click to restore the window', '更新準備完了。クリックで復元')
      : T('发现新版本' + (newer.length ? ' V' + newer[0].version : '') + '，点击查看更新日志',
          '發現新版本' + (newer.length ? ' V' + newer[0].version : '') + '，點擊查看更新日誌',
          'New version' + (newer.length ? ' V' + newer[0].version : '') + ' available — click for release notes',
          '新バージョン' + (newer.length ? ' V' + newer[0].version : '') + '。更新ログを表示');
  }
  function renderPop() {
    const top = newer[0];
    if (!top) return;
    $('upd-pop-ver').textContent = T('V' + top.version + ' 更新日志', 'V' + top.version + ' 更新日誌', 'V' + top.version + ' release notes', 'V' + top.version + ' 更新ログ');
    $('upd-pop-date').textContent = top.date;
                                                       
    const quote = [], groups = {};
    newer.forEach(v => typedEntries(v.body).forEach(entry => {
      const m = /^\[(系统要求|注意)\](.*)$/.exec(entry.text);
      if (m) { quote.push('[' + m[1] + ']' + VexEsc(m[2])); return; }
      const key = entry.tag || '其他';
      (groups[key] = groups[key] || []).push(VexEsc(entry.text));
    }));
    let html = quote.length ? '<div class="upd-quote">' + quote.join('<br>') + '</div>' : '';
    Object.keys(groups).forEach(tag => {
      html += '<div class="upd-group ' + (PILL_GROUP[tag] || '') + '"><b>' + VexEsc(TTag(tag)) + '</b><ul>'
        + groups[tag].map(t => '<li>' + t + '</li>').join('') + '</ul></div>';
    });
    $('upd-pop-body').innerHTML = html;
  }
  pill.addEventListener('click', e => {
    e.stopPropagation();
    if (state === 'downloading' || state === 'downloaded' || state === 'installing') {
      pop.hidden = true; $('layer-update').hidden = false; return;                 
    }
    if (pop.hidden) renderPop();
    pop.hidden = !pop.hidden;
  });
  pop.addEventListener('click', e => e.stopPropagation());
  document.addEventListener('click', () => { pop.hidden = true; });
  $('upd-pop-go').addEventListener('click', () => {
    pop.hidden = true;
    $('layer-update').hidden = false;                            
    operation('downloading');                           
  });
  $('upd-pop-log').addEventListener('click', () => {
    pop.hidden = true;
    if (window.VexDocumentWindow) VexDocumentWindow.open({ builtin: 'changelog' });
    else if (window.VexProto) VexProto.toast('打开《更新日志》文档');
  });
                                              
  setTimeout(() => {
    if (scenario === 'current' || scenario === 'missing') return;
    collectNewer();
    if (!newer.length) return;
    renderChanges();
    state = 'available';
    render();
    if (window.VexProto) VexProto.toast('发现新版本 V' + newer[0].version + ' · 点击标题栏「更新」查看日志');
  }, 1400);
                              
  window.VexUpdate = { setScenario(value) {
    if (!SCENARIOS.includes(value)) return;
    generation++; clearTimeout(timer); clearInterval(progressTimer);
    scenario = value; state = 'idle'; failures.clear(); newer.length = 0; render();
  } };
})();
