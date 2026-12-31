                                                                                    
(() => {
  'use strict';
  const esc = value => String(value).replace(/[&<>"']/g, c => ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
  const demoProviders = [{id:'demo-a',name:'供应商 A',baseUrl:'',apiKey:'',status:'untested',models:[{id:'demo-large',name:'demo-large',enabled:true},{id:'demo-small',name:'demo-small',enabled:false}]}];
  const query = new URLSearchParams(location.search), isolated = query.get('preview') === '1';
  const defaults = {language:'zh-CN', startup:'empty', autoSave:false, saveDelay:2, recovery:true, encoding:'UTF-8', newline:'system', size:16, font:'system', sysfont:'', codeSize:13, indent:2, autoPair:true, codeWrap:false, lineNumbers:true, outlineNumbers:false, focus:false, typewriter:false, math:true, chemistry:true, mermaid:true, subscript:true, highlight:true, autoLink:true, softBreak:true, imageCopy:true, imageRelative:true, imageFolder:'assets', theme:'light', palette:'teal', typography:'Simple', compact:false, zoom:100, wordCountVisible:true, motion:'full', radius:'standard', toolbarPin:true, exportFormat:'html', exportFolder:'文档所在目录', exportOpen:true, pdfSize:'A4', pdfMargin:20, htmlStyle:true, gitAutoCommit:false, gitAutoCommitInterval:30, gitAutoCommitMessage:'auto: {date}', mcpEnabled:false, mcpPort:17891, mcpToken:'vx_preview_local_token_for_demo', mcpScope:'document', mcpFolder:'', mcpRootAuth:[], mcpConfirm:true, aiProvidersJson:JSON.stringify(demoProviders), aiActiveProvider:'demo-a', aiActiveModel:'demo-large', aiTemperature:0.7};
  Object.assign(defaults,{watermarkPreview:false,watermarkExport:false,watermarkText:'维刻 Vex',watermarkOpacity:12,watermarkFontSize:21,watermarkColor:'#24766B',watermarkWeight:400});
                                                        
  Object.assign(defaults,{uiDensity:window.VexTheme ? VexTheme.state.density : 'normal',mdSize:window.VexTheme ? VexTheme.state.mdsize : 'normal'});
  Object.assign(defaults,{linkOpenMode:'app',directoryAction:'explorer',externalEditor:'auto',restoreWorkspace:false,encoding:'utf-8',imagePaste:'file',mediaZoom:true,fileListSize:13,gitIdentityName:'',gitIdentityEmail:''});
  const values = {...defaults};
  for (const key of Object.keys(values)) {
    try {
      const saved = isolated ? null : localStorage.getItem('vex-prototype-pref:' + key);
      if (saved === null) continue;
      const parsed = JSON.parse(saved);
      if (typeof parsed !== typeof defaults[key]) continue;
      if (typeof parsed === 'number' && !Number.isFinite(parsed)) continue;
      values[key] = parsed;
    } catch {}
  }
  if (query.get('child') === '1') values.mcpEnabled = false;
  for (const key of ['theme','palette','typography']) if (query.has(key)) values[key] = query.get(key);
  if (query.has('lang')) values.language = ({en:'en-US',zh:'zh-CN'})[query.get('lang')] || query.get('lang');
  const motionFull = () => values.motion === 'full' && !matchMedia('(prefers-reduced-motion:reduce)').matches;
  let adapter = {}, host, releaseOverlay, section = 'general', tab = 'server', clientTab = 'http', closeTimer, testTimer, generation = 0, aiSelected = 'demo-a';
  let mcpState = 'stopped', mcpMessage = '服务已停止', audit = [], request = null, mcpDraft, mcpSaveTimer, serviceTimer, serviceRevision = 0, mcpError = '';
                                                        
  const categories = [['general','通用与文件','file'],['editor','编辑器','edit'],['images','图片','image'],['appearance','窗口与动效','palette'],['export','导出','export'],['git','Git','git-branch'],['mcp','MCP','terminal'],['ai','AI','sparkles']];
  const icon = name => `<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" aria-hidden="true"><use href="#i-${name}"/></svg>`;
  const control = (key, label, options, note = '', child = false) => {
    const value = values[key], prefix = `<label class="vex-pref-row${child ? ' vex-pref-child' : ''}"><span>${label}${note ? `<small>${note}</small>` : ''}</span>`;
    if (!options) return prefix + `<input type="checkbox" role="switch" data-vex-pref="${key}" ${value ? 'checked' : ''}></label>`;
    if (Array.isArray(options)) return prefix + `<select data-vex-pref="${key}">${options.map(item => {const [v,t] = Array.isArray(item) ? item : [item,item]; return `<option value="${esc(v)}" ${String(value) === String(v) ? 'selected' : ''}>${esc(t)}</option>`;}).join('')}</select></label>`;
    if (options.range) return prefix + `<span class="vex-range"><input type="range" data-vex-pref="${key}" data-unit="${options.unit || ''}" min="${options.min}" max="${options.max}" step="${options.step || 1}" value="${value}"><output>${value}${options.unit || ''}</output></span></label>`;
    return prefix + `<input data-vex-pref="${key}" type="${options.type || 'text'}" value="${esc(value)}" ${options.maxlength ? `maxlength="${options.maxlength}"` : ''} ${options.min ? `min="${options.min}" max="${options.max}"` : ''}></label>`;
  };
  const heading = text => `<h4 class="vex-settings-section">${text}</h4>`;
                                                           
  const segmented = (key, label, options, note = '', child = false, wide = false) => `<div class="vex-pref-row${child ? ' vex-pref-child' : ''}"><span>${label}${note ? `<small>${note}</small>` : ''}</span><div class="vex-pref-segmented vex-segmented${wide ? ' vex-segmented-wide' : ''}" role="group" aria-label="${esc(label)}" data-vex-segmented="${key}">${options.map(([v, t]) => `<button type="button" data-vex-segmented-value="${esc(v)}" aria-pressed="${String(values[key]) === String(v)}">${esc(t)}</button>`).join('')}</div></div>`;
                                           
  const folderControl = (key, label) => `<div class="vex-pref-row"><span>${label}</span><span class="vex-pref-folder"><input data-vex-pref="${key}" type="text" aria-label="${esc(label)}" value="${esc(values[key])}"><button type="button" class="vex-icon-button" data-vex-browse="${key}" title="选择目录" aria-label="选择目录">…</button></span></div>`;
  function content() {
    switch (section) {
                                                                   
      case 'general': return control('linkOpenMode','链接打开方式',[['app','应用内优先'],['explorer','资源管理器'],['editor','外部编辑器']]) + control('directoryAction','目录链接',[['tree','加入工作区'],['explorer','资源管理器'],['editor','外部编辑器']]) + `<div class="vex-pref-row"><span>外部编辑器</span><span class="vex-pref-folder"><select data-vex-pref="externalEditor">${[['auto','自动检测'],['vscode','VS Code'],['custom','自定义…']].map(([v,t]) => `<option value="${esc(v)}" ${String(values.externalEditor) === String(v) ? 'selected' : ''}>${esc(t)}</option>`).join('')}</select><button type="button" class="vex-button">浏览…</button></span></div>` + heading('保存与恢复') + control('autoSave','自动保存') + control('saveDelay','停止输入后保存',{range:true,min:1,max:60,unit:' 秒'},'',true) + heading('新文档默认值') + segmented('encoding','保存编码',[['utf-8','UTF-8'],['utf-8-bom','UTF-8 BOM'],['GB18030','GB18030']],'',true,true) + segmented('newline','换行符',[['system','跟随系统'],['lf','LF'],['crlf','CRLF']],'',true,true) + control('restoreWorkspace','启动时恢复上次工作区') + control('recovery','保留恢复草稿') + '<button type="button" class="vex-button vex-button-block">打开应用数据目录</button>';
      case 'editor': return segmented('font','编辑区字体',[['system','系统默认'],['serif','系统衬线'],['mono','等宽']],'',false,true)
        + control('sysfont','系统字体',[['','不使用'],['微软雅黑','微软雅黑'],['苹方','苹方'],['思源黑体','思源黑体'],['思源宋体','思源宋体'],['霞鹜文楷','霞鹜文楷'],['宋体','宋体'],['Cascadia Code','Cascadia Code'],['Consolas','Consolas'],['Arial','Arial']])
        + '<div class="vex-pref-row"><span>字体预览</span><span class="vex-font-preview" data-vex-font-preview>写下想法，看见脉络。Aa Bb 012</span></div>'
        + control('codeSize','代码字号',{range:true,min:11,max:24,unit:' px'}) + control('fileListSize','文件列表字号',{range:true,min:11,max:20,unit:' px'}) + heading('代码与源码') + control('lineNumbers','显示源码行号') + control('outlineNumbers','大纲显示章节序号') + control('codeWrap','代码自动换行') + control('syntaxHighlight','语法高亮') + control('wordCountVisible','显示词数') + control('watermarkPreview','开启水印') + control('indent','缩进',{range:true,min:2,max:8,unit:' 空格'},'',true) + control('autoPair','自动配对符号') + control('math','数学公式') + control('chemistry','化学表达式') + control('mermaid','Mermaid 图表') + control('subscript','上下标') + control('highlight','高亮标记') + control('autoLink','自动识别链接') + control('softBreak','单次换行显示为换行');
      case 'images': return folderControl('imageFolder','资源目录') + segmented('imagePaste','图片粘贴',[['file','保存为文件'],['base64','内嵌 Base64'],['skip','跳过图片']],'',false,true) + control('imageCopy','插入时复制图片') + control('imageRelative','使用相对路径') + control('mediaZoom','点击图片放大查看');
      case 'appearance': return segmented('motion','界面动效',[['full','完整'],['reduced','精简'],['off','关闭']],'精简只保留淡入淡出，关闭后所有过渡立即到位。') + segmented('radius','界面圆角',[['square','直角'],['compact','紧凑'],['standard','标准']],'只作用于控件圆角，胶囊与头像保持原形。') + control('watermarkText','水印文字',{maxlength:60}) + control('watermarkFontSize','水印字号',{range:true,min:12,max:36,unit:' px'}) + control('watermarkColor','前景色',{type:'color'}) + control('watermarkWeight','粗细',[[300,'细'],[400,'常规'],[700,'粗']]) + control('watermarkOpacity','不透明度',{range:true,min:0,max:50,unit:'%'}) + '<div class="vex-watermark-sample" aria-label="水印样式预览"><strong>写下想法，看见脉络。</strong><span>维刻 Vex</span></div>';
      case 'export': return heading('导出默认') + segmented('pdfSize','纸张',[['A4','A4'],['A5','A5'],['Letter','Letter']]) + control('pdfMargin','页边距',{range:true,min:10,max:30,unit:' mm'}) + segmented('exportFormat','默认格式',[['html','HTML'],['md','MD'],['pdf','PDF'],['png','PNG'],['docx','DOCX'],['pptx','PPTX']],'',false,true) + `<div class="vex-pref-row"><span>默认目录</span><span class="vex-pref-folder"><input data-vex-pref="exportFolder" type="text" aria-label="默认目录" value="${esc(values.exportFolder)}"><button type="button" class="vex-button">保存</button></span></div>` + control('exportOpen','导出后打开') + control('htmlStyle','保留当前文档排版');
                                            
      case 'git': return control('gitAutoCommit','定时自动提交') + control('gitAutoCommitInterval','自动提交间隔（分钟）',{range:true,min:5,max:120,step:5,unit:' 分钟'},'',true) + control('gitAutoCommitMessage','提交信息模板',{maxlength:40},'',true) + heading('同步') + '<p class="vex-pref-note">推送与拉取：HTTPS 远程使用访问令牌，无需安装 Git；SSH 远程需系统 Git 环境。</p>' + heading('提交身份') + control('gitIdentityName','用户名 (user.name)',{maxlength:60}) + control('gitIdentityEmail','邮箱 (user.email)',{maxlength:60}) + '<p class="vex-pref-note">仓库未配置提交身份时，提交将自动套用这里填写的信息。</p>';
      case 'mcp': return mcpContent();
      case 'ai': return aiContent();
      default: return '';
    }
  }
  function palettes() {
    return `<div class="vex-pref-row"><span>界面配色</span><div class="vex-palette-swatches" role="group" aria-label="界面配色">${VexPalettes.map(p => `<button class="vex-swatch" data-vex-palette="${p.key}" aria-label="${p.label}" title="${p.label}" aria-pressed="${values.palette === p.key}" style="--swatch:${p.light}"></button>`).join('')}</div></div>`;
  }
  function draftRow(key, label, type = 'text') {
    const value = mcpDraft[key];
    return `<label class="vex-pref-row"><span>${label}</span><input data-mcp-field="${key}" type="${type}" value="${esc(value)}" ${type === 'number' ? 'min="1024" max="65535"' : ''}></label>`;
  }
  function mcpTabsHtml() {
    return `<div class="vex-mcp-tabs vex-segmented" role="tablist" aria-label="MCP">${[['server','服务'],['clients','客户端'],['audit','审计']].map(([key,label]) => `<button role="tab" data-mcp-tab="${key}" aria-selected="${tab === key}">${label}</button>`).join('')}</div>`;
  }
                                                                        
                                                                 
  const jsonPattern = /("(?:\\.|[^\\"])*")(\s*:)?/g;
  function jsonHighlight(body) {
    let html = '', cursor = 0, match;
    jsonPattern.lastIndex = 0;
    while ((match = jsonPattern.exec(body))) {
      html += esc(body.slice(cursor, match.index));
      const [, text, colon] = match;
      html += `<span class="${colon === undefined ? 'jx-string' : 'jx-key'}">${esc(text)}</span>${esc(colon ?? '')}`;
      cursor = match.index + match[0].length;
    }
    return html + esc(body.slice(cursor));
  }
  function mcpClientPane() {
    const endpoint = `http://127.0.0.1:${values.mcpPort}/mcp/`;
                                                                            
    if (clientTab === 'http') return '<div class="vex-code-frame" data-language="json"><pre class="vex-code json" id="vex-client-config">' + jsonHighlight(JSON.stringify({mcpServers:{vex:{url:endpoint,headers:{Authorization:'Bearer ' + values.mcpToken}}}},null,2)) + '</pre></div><p class="vex-pref-note">此配置使用已保存的服务地址和令牌，适用于支持 HTTP 和请求头的 MCP 客户端。更改服务设置后请先保存。</p><div class="vex-mcp-actions"><button class="vex-button" data-mcp-action="copy">复制配置</button><button class="vex-button primary" data-mcp-action="test">测试连接</button></div><p id="vex-test-result" role="status"></p>';
    return '<div class="vex-code-frame" data-language="json"><pre class="vex-code json" id="vex-client-config">' + jsonHighlight(JSON.stringify({mcpServers:{vex:{command:'vex',args:['mcp','bridge','--endpoint',endpoint],env:{VEX_MCP_TOKEN:values.mcpToken}}}},null,2)) + '</pre></div><div class="vex-mcp-actions"><button class="vex-button" data-mcp-action="copy">复制配置</button><button class="vex-button" data-mcp-action="read">读取当前文档</button><button class="vex-button" data-mcp-action="write">请求修改文档</button></div><div id="vex-mcp-request"></div>';
  }
  function mcpBody() {
    const status = `<div class="vex-mcp-status" data-state="${mcpState}" role="status"><i></i><span>${esc(mcpMessage)}</span><small style="margin-left:auto;color:var(--muted)">原型演示</small></div>`;
    if (tab === 'server') return '<p class="vex-pref-note">允许 AI 客户端通过本机 MCP 接口读取和操作当前文档。</p>' + `<label class="vex-pref-row"><span>启用 MCP 服务<small>仅监听 127.0.0.1</small></span><input type="checkbox" role="switch" data-mcp-field="mcpEnabled" ${mcpDraft.mcpEnabled ? 'checked' : ''}></label>` + status + draftRow('mcpPort','服务端口','number') + '<p class="vex-pref-note">修改后重新启用 MCP 生效</p>' + `<div class="vex-pref-row"><span>访问令牌</span><span class="vex-token-field"><input data-mcp-field="mcpToken" aria-label="访问令牌" type="password" value="${esc(mcpDraft.mcpToken)}"><span class="vex-token-actions"><button class="vex-icon-button" data-mcp-action="reveal" title="显示或隐藏令牌" aria-label="显示或隐藏令牌" aria-pressed="false">${icon('eye')}</button><button class="vex-icon-button" data-mcp-action="token" title="重新生成令牌" aria-label="重新生成令牌">${icon('refresh')}</button></span></span></div>` + `<div class="vex-pref-row"><span>授权范围</span><span class="vex-scope-actions">${[['document','当前文档'],['folder','工作区文件夹'],['custom','指定目录']].map(([v,t])=>`<button type="button" class="vex-button${mcpDraft.mcpScope === v ? ' primary' : ''}" data-mcp-scope="${v}">${t}</button>`).join('')}</span></div>` + (mcpDraft.mcpScope === 'folder' ? mcpRootAuthRows() : '') + (mcpDraft.mcpScope === 'custom' ? draftRow('mcpFolder','授权目录') : '') + `<label class="vex-pref-row"><span>修改前确认</span><input type="checkbox" role="switch" data-mcp-field="mcpConfirm" ${mcpDraft.mcpConfirm ? 'checked' : ''}></label><p id="vex-mcp-error" class="vex-field-error" role="alert" ${mcpError ? '' : 'hidden'}>${esc(mcpError)}</p>`;
    if (tab === 'clients') {
      const subtabs = `<div class="vex-mcp-tabs vex-mcp-subtabs vex-segmented" role="tablist" aria-label="客户端接入方式">${[['http','HTTP 客户端配置'],['stdio','stdio 桥接']].map(([key,label]) => `<button role="tab" data-mcp-sub="${key}" aria-selected="${clientTab === key}">${label}</button>`).join('')}</div>`;
      return status + subtabs + '<div class="vex-mcp-subbody">' + mcpClientPane() + '</div>';
    }
    return status + '<div class="vex-pref-row"><span>MCP 审计</span><button type="button" class="vex-button" data-mcp-action="refresh">刷新</button></div>' + `<table class="vex-audit"><thead><tr><th>时间</th><th>操作</th><th>结果</th></tr></thead><tbody>${audit.length ? audit.map(a => `<tr><td>${a.time}</td><td>${esc(a.action)}</td><td>${esc(a.result)}</td></tr>`).join('') : '<tr><td colspan="3">暂无调用记录</td></tr>'}</tbody></table>`;
  }
  function mcpContent() {
    if (adapter.mobile) return '<p>当前设备不提供常驻 MCP 服务。</p>';
    if (query.get('child') === '1') return '<p>文档窗口不运行 MCP 服务。</p>';
    return mcpTabsHtml() + '<div class="vex-mcp-body">' + mcpBody() + '</div>';
  }
  function aiProviders() {
    try {
      const list = JSON.parse(values.aiProvidersJson || '[]');
      return Array.isArray(list) ? list : [];
    } catch { return []; }
  }
  function aiSaveProviders(list) {
    set('aiProvidersJson', JSON.stringify(list));
  }
  function aiSelectedProvider() {
    const list = aiProviders();
    return list.find(item => item.id === aiSelected) || list[0] || null;
  }
  function aiDot(status) {
    const cls = status === 'ok' ? 'ok' : status === 'failed' ? 'fail' : 'warn';
    const label = status === 'ok' ? '已连接' : status === 'failed' ? '连接失败' : '未测试';
    return `<span class="vex-ai-dot ${cls}" title="${esc(label)}" aria-label="${esc(label)}"></span>`;
  }
  function aiContent() {
    const providers = aiProviders();
    const current = aiSelectedProvider();
    let html = '<div class="vex-ai-form">';
    html += '<div class="vex-ai-head"><p class="vex-pref-note">兼容 OpenAI 协议；本地模型填 Ollama / LM Studio 地址。</p><button class="vex-button primary" data-ai-add-provider>添加供应商</button></div>';
    const presets = Array.isArray(window.VexAiPresets) ? window.VexAiPresets : [];
    if (presets.length) {
      const presetLabel = index => { const raw = '预设 ' + index; return window.VexL ? VexL.label(raw) : raw; };
      html += '<div class="vex-ai-preset-row"><span class="vex-ai-field-label">' + esc(window.VexL ? VexL.label('快速添加预设') : '快速添加预设') + '</span><div class="vex-ai-preset-chips">' + presets.map((p, i) => `<button type="button" class="vex-button vex-ai-preset-chip" data-ai-preset="${esc(p.id)}">${esc(presetLabel(i + 1))}</button>`).join('') + '</div></div>';
    }
    if (!providers.length) {
      html += '<p class="vex-pref-note">还没有供应商，先添加一个。</p>';
    } else {
      html += '<div class="vex-ai-prov-list" role="listbox" aria-label="供应商">' + providers.map(p => {
        const enabled = p.models.filter(m => m.enabled).length;
        const sel = current && p.id === current.id;
        return `<div class="vex-ai-prov-row${sel ? ' sel' : ''}" data-ai-provider="${esc(p.id)}" role="option" aria-selected="${!!sel}" tabindex="0">${aiDot(p.status)}<span class="vex-ai-prov-name">${esc(p.name)}</span><small>${enabled} 个模型可用</small><span class="vex-ai-prov-del" data-ai-provider-del="${esc(p.id)}" role="button" tabindex="0" aria-label="删除供应商" title="删除供应商">${icon('x')}</span></div>`;
      }).join('') + '</div>';
    }
    if (current) {
      html += '<div class="vex-ai-detail">';
      html += `<div class="vex-ai-detail-head"><strong>${esc(current.name)}</strong></div>`;
      html += '<label class="vex-pref-row"><span>名称</span><input data-ai-provider-field="name" type="text" value="' + esc(current.name) + '" aria-label="名称"></label>';
      html += '<label class="vex-pref-row"><span>地址</span><input data-ai-provider-field="baseUrl" type="text" value="' + esc(current.baseUrl) + '" placeholder="https://your-provider/v1" aria-label="地址"></label>';
      html += '<label class="vex-pref-row"><span>密钥</span><span class="vex-token-field"><input data-ai-provider-field="apiKey" aria-label="密钥" type="password" value="' + esc(current.apiKey) + '" placeholder="sk-…"><span class="vex-token-actions"><button class="vex-icon-button" data-ai-action="reveal" title="显示或隐藏密钥" aria-label="显示或隐藏密钥" aria-pressed="false">' + icon('eye') + '</button></span></span></label>';
      html += '<div class="vex-ai-models-head"><span>模型</span></div>';
      if (!current.models.length) html += '<p class="vex-pref-note">尚未配置模型。</p>';
      else html += '<div class="vex-ai-models">' + current.models.map(m => `<div class="vex-ai-model-row"><span>${esc(m.name)}</span><span class="vex-ai-model-actions"><button class="vex-icon-button" data-ai-model-del="${esc(m.id)}" title="删除模型" aria-label="删除模型">${icon('x')}</button><input type="checkbox" role="switch" data-ai-model-toggle="${esc(m.id)}" ${m.enabled ? 'checked' : ''} aria-label="${esc(m.name)}"></span></div>`).join('') + '</div>';
      html += '<div class="vex-ai-add-row"><input data-ai-new-model type="text" placeholder="model-name" aria-label="新模型名称"><button class="vex-button" data-ai-confirm-model>添加模型</button></div>';
      html += '<div class="vex-mcp-actions"><button class="vex-button primary" data-ai-action="test">测试连接</button><button class="vex-button" data-ai-action="open-panel">打开 AI 面板</button></div>';
      html += '<p id="vex-ai-test-result" role="status"></p>';
      html += '</div>';
    }
    html += '</div>';
    return html;
  }
                                             
  function mcpRootAuthRows() {
    const roots = (window.VexWorkspaceRoots && window.VexWorkspaceRoots.list()) || [{ key: '演示文档', name: '演示文档' }, { key: '写作项目', name: '写作项目' }];
    const current = (window.VexWorkspaceRoots && window.VexWorkspaceRoots.current()) || '';
    const authorized = Array.isArray(mcpDraft.mcpRootAuth) ? mcpDraft.mcpRootAuth : [];
    const checked = key => authorized.includes(key) || (!authorized.length && key === current);
    const rows = roots.map(root => `<label class="vex-pref-row vex-mcp-root"><span>${esc(root.name)}${root.key === current ? '<small>当前文档所在文件夹</small>' : ''}</span><input type="checkbox" data-mcp-root="${esc(root.key)}" ${checked(root.key) ? 'checked' : ''}></label>`).join('');
    return `<div class="vex-pref-roots" role="group" aria-label="授权的工作区文件夹">${rows}</div>`;
  }
                                                        
  function mountCodeFrames(root) {
    root?.querySelectorAll('.vex-code-frame:not(:has(.md-code-header))').forEach(function (frame) {
      frame.prepend(VexCodeFence.header(frame.dataset.language || ''));
    });
  }
  function render(animate = false) {
    if (!host) return;
    host.querySelectorAll('[data-vex-section]').forEach(b => b.setAttribute('aria-selected',String(b.dataset.vexSection === section)));
    const pane = host.querySelector('.vex-settings-content');
    pane.dataset.section = section;
    pane.setAttribute('aria-label',categories.find(c => c[0] === section)[1]);
    pane.removeAttribute('aria-labelledby');
    pane.innerHTML = content();
    mountCodeFrames(pane);
    if (section === 'editor') syncFontPreview();
    pane.scrollTop = 0;
    if (animate && motionFull()) pane.animate?.([{opacity:.4,translate:'0 5px'},{opacity:1,translate:'0 0'}],{duration:180,easing:'cubic-bezier(.2,.8,.2,1)'});
  }
  function set(key, value, persist = true) {
    values[key] = value;
    if (persist && !isolated) try { localStorage.setItem('vex-prototype-pref:' + key,JSON.stringify(value)); } catch {}
    document.documentElement.dataset.motion = values.motion === 'full' && matchMedia('(prefers-reduced-motion:reduce)').matches ? 'reduced' : String(values.motion);
    document.documentElement.dataset.radius = String(values.radius);
    document.documentElement.dataset.codeWrap = String(values.codeWrap);
    if (key.startsWith('watermark')) VexWatermark.apply(values);
    adapter.apply?.(key,value,values);
    window.dispatchEvent(new CustomEvent('vex-preference-changed',{detail:{key,value}}));
  }
  function syncFontPreview() {
    const preview = host?.querySelector('[data-vex-font-preview]');
    if (!preview) return;
    const sysfont = values.sysfont;
    const preset = values.font;
    preview.style.fontFamily = sysfont ? '"' + sysfont + '"' : preset === 'serif' ? 'Georgia, "Noto Serif SC", serif' : preset === 'mono' ? 'Consolas, monospace' : 'inherit';
  }
  function close() {
    if (!host || host.hidden) return;
    host.classList.add('is-closing');
    clearTimeout(closeTimer); generation++; clearTimeout(testTimer); request = null;
    saveMcp();
    closeTimer = setTimeout(() => { host.hidden = true; host.classList.remove('is-closing'); releaseOverlay?.(); releaseOverlay = null; },motionFull() ? 140 : 0);
  }
  function open(category = 'general') {
    adapter.beforeOpen?.();
    Object.assign(values,adapter.currentAppearance?.() || {});
    if (!host) {
      host = document.createElement('div'); host.className = 'vex-settings-host'; host.hidden = true;
      host.innerHTML = `<section class="vex-settings" role="dialog" aria-modal="true" aria-labelledby="vex-settings-title"><header class="vex-settings-title"><button class="vex-icon-button" data-vex-back aria-label="返回设置分类" hidden>${icon('arrow-left')}</button><h2 id="vex-settings-title">偏好设置</h2><button class="vex-icon-button" data-vex-close aria-label="关闭偏好设置">${icon('x')}</button></header><div class="vex-settings-layout"><nav class="vex-settings-nav" role="tablist" aria-label="设置分类">${categories.map(([key,label,name]) => `<button role="tab" data-vex-section="${key}" aria-selected="false">${icon(name)}<span>${label}</span></button>`).join('')}</nav><div class="vex-settings-content" role="tabpanel" aria-labelledby="vex-section-title"></div></div></section>`;
      VexOverlay.mount(host);
      host.addEventListener('click',event => {
        if (event.target === host || event.target.closest('[data-vex-close]')) { close(); return; }
        const nav = event.target.closest('[data-vex-section]');
        if (nav) { section = nav.dataset.vexSection; render(true); detail(true); if (smallScreen()) host.querySelector('[data-vex-back]').focus(); return; }
        if (event.target.closest('[data-vex-back]')) { detail(false); host.querySelector('.vex-settings-nav [aria-selected=true]').focus(); return; }
        const segButton = event.target.closest('[data-vex-segmented-value]');
        if (segButton) { const group = segButton.closest('[data-vex-segmented]'), key = group.dataset.vexSegmented, value = segButton.dataset.vexSegmentedValue; if (values[key] !== value) { set(key, value); group.querySelectorAll('[data-vex-segmented-value]').forEach(b => b.setAttribute('aria-pressed', String(b === segButton))); } return; }
        const swatch = event.target.closest('[data-vex-palette]'); if (swatch) { set('palette',swatch.dataset.vexPalette); render(); return; }
        const browse = event.target.closest('[data-vex-browse]'); if (browse) { pickFolder(browse.dataset.vexBrowse); return; }
        const sub = event.target.closest('[data-mcp-sub]');
        if (sub) {
                                                
          clientTab = sub.dataset.mcpSub;
          host.querySelectorAll('.vex-mcp-subtabs [data-mcp-sub]').forEach(b => b.setAttribute('aria-selected', String(b.dataset.mcpSub === clientTab)));
          const body = host.querySelector('.vex-mcp-subbody');
          if (body) { body.innerHTML = mcpClientPane(); mountCodeFrames(body); }
          return;
        }
        const t = event.target.closest('[data-mcp-tab]');
        if (t) {
                                                
          tab = t.dataset.mcpTab;
          host.querySelectorAll('.vex-mcp-tabs [data-mcp-tab]').forEach(b => b.setAttribute('aria-selected', String(b.dataset.mcpTab === tab)));
          const body = host.querySelector('.vex-mcp-body');
          if (body) { body.innerHTML = mcpBody(); mountCodeFrames(body); }
          return;
        }
        const scope = event.target.closest('[data-mcp-scope]');
        if (scope) { mcpDraft.mcpScope = scope.dataset.mcpScope; saveMcp(); const body = host.querySelector('.vex-mcp-body'); if (body) { body.innerHTML = mcpBody(); mountCodeFrames(body); } return; }
        const action = event.target.closest('[data-mcp-action]'); if (action) mcpAction(action.dataset.mcpAction);
        const provDel = event.target.closest('[data-ai-provider-del]');
        if (provDel) {
          event.stopPropagation();
          const delId = provDel.dataset.aiProviderDel;
          let list = aiProviders();
          list = list.filter(p => p.id !== delId);
          if (aiSelected === delId) aiSelected = list[0]?.id || '';
          aiSaveProviders(list); render(); adapter.toast?.('供应商已删除'); return;
        }
        const provRow = event.target.closest('[data-ai-provider]');
        if (provRow) { aiSelected = provRow.dataset.aiProvider; render(); return; }
        const presetChip = event.target.closest('[data-ai-preset]');
        if (presetChip) {
          const index = (window.VexAiPresets || []).findIndex(p => p.id === presetChip.dataset.aiPreset);
          const preset = index >= 0 ? window.VexAiPresets[index] : null;
          if (preset) {
            const raw = '预设 ' + (index + 1);
            const name = window.VexL ? VexL.label(raw) : raw;
            const list = aiProviders();
            const id = 'prov-' + Date.now().toString(36) + Math.floor(Math.random() * 1000);
            list.push({ id, name, baseUrl: preset.baseUrl, apiKey: '', status: 'untested', models: (preset.models || []).map(m => ({ id: 'model-' + Date.now().toString(36) + Math.floor(Math.random() * 1000) + list.length, name: m, enabled: true })) });
            aiSelected = id; aiSaveProviders(list); render();
          }
          return;
        }
        if (event.target.closest('[data-ai-add-provider]')) {
          const list = aiProviders();
          const id = 'prov-' + Date.now().toString(36) + Math.floor(Math.random() * 1000);
          list.push({ id, name: '供应商 ' + (list.length + 1), baseUrl: '', apiKey: '', status: 'untested', models: [] });
          aiSelected = id; aiSaveProviders(list); render(); return;
        }
        const modelDel = event.target.closest('[data-ai-model-del]');
        if (modelDel) {
          const list = aiProviders();
          const current = list.find(item => item.id === aiSelected) || list[0];
          if (current) { current.models = current.models.filter(m => m.id !== modelDel.dataset.aiModelDel); aiSaveProviders(list); render(); }
          return;
        }
        if (event.target.closest('[data-ai-confirm-model]')) {
          const input = host.querySelector('[data-ai-new-model]');
          const name = input ? input.value.trim() : '';
          const list = aiProviders();
          const current = list.find(item => item.id === aiSelected) || list[0];
          if (current && name) {
            current.models.push({ id: 'model-' + Date.now().toString(36) + Math.floor(Math.random() * 1000), name, enabled: true });
            aiSaveProviders(list); render();
          } else adapter.toast?.('先输入模型名称');
          return;
        }
        const aiAction = event.target.closest('[data-ai-action]');
        if (aiAction) {
          const kind = aiAction.dataset.aiAction;
          if (kind === 'reveal') { const field = host.querySelector('[data-ai-provider-field=apiKey]'); field.type = field.type === 'password' ? 'text' : 'password'; aiAction.setAttribute('aria-pressed', String(field.type === 'text')); }
          else if (kind === 'open-panel') { close(); if (window.VexAiPanel) VexAiPanel.show(); }
          else if (kind === 'test') aiTestConnection(aiSelectedProvider());
        }
      });
      host.addEventListener('input',event => {
        const el = event.target;
        if (el.dataset.vexPref && el.type === 'range') { const key = el.dataset.vexPref; set(key,Number(el.value)); el.nextElementSibling.value = el.value + el.dataset.unit; }
        if (el.dataset.vexPref && ['text','number'].includes(el.type)) {
          const key = el.dataset.vexPref;
          set(key,typeof defaults[key] === 'number' ? Number(el.value) : el.value);
        }
        if (el.dataset.aiProviderField) {
          const list = aiProviders();
          const current = list.find(item => item.id === aiSelected) || list[0];
          if (current) { current[el.dataset.aiProviderField] = el.value; aiSaveProviders(list); }
        }
        if (el.dataset.mcpField && !['checkbox','select-one'].includes(el.type)) {
          mcpDraft[el.dataset.mcpField] = el.value;
          clearTimeout(mcpSaveTimer);
          mcpSaveTimer = setTimeout(saveMcp,400);
        }
      });
      host.addEventListener('change',event => {
        const el = event.target;
        if (el.dataset.vexPref) { const key = el.dataset.vexPref; set(key,el.type === 'checkbox' ? el.checked : typeof defaults[key] === 'number' ? Number(el.value) : el.value); }
        if (el.dataset.vexPref === 'sysfont' || el.dataset.vexPref === 'font') syncFontPreview();
        if (el.dataset.mcpField) { mcpDraft[el.dataset.mcpField] = el.type === 'checkbox' ? el.checked : el.value; saveMcp(); if (el.dataset.mcpField === 'mcpScope') render(); }
        if (el.dataset.aiModelToggle) {
          const list = aiProviders();
          const current = list.find(item => item.id === aiSelected) || list[0];
          const model = current ? current.models.find(m => m.id === el.dataset.aiModelToggle) : null;
          if (model) { model.enabled = el.checked; aiSaveProviders(list); }
        }
                                                  
        if (el.dataset.mcpRoot) {
          const key = el.dataset.mcpRoot;
          const authorized = Array.isArray(mcpDraft.mcpRootAuth) ? mcpDraft.mcpRootAuth.slice() : [];
          const index = authorized.indexOf(key);
          if (el.checked && index < 0) authorized.push(key);
          if (!el.checked && index >= 0) authorized.splice(index,1);
          mcpDraft.mcpRootAuth = authorized;
          saveMcp();
        }
      });
    }
    section = categories.some(c => c[0] === category) ? category : 'general';
    mcpDraft = {...values}; clearTimeout(closeTimer); host.classList.remove('is-closing'); host.hidden = false;
    if (window.VexL) VexL.sync(host);
    host.dataset.small = String(smallScreen());
    if (!releaseOverlay) releaseOverlay = VexOverlay.lock(host);
    detail(!smallScreen() || category !== 'general');
    render();
    if (window.VexL) VexL.sync(host);
    var opener = Array.from(host.querySelectorAll('button:not([disabled]), input, select')).find(function (el) { return !el.closest('[inert]') && !el.matches('[data-vex-close], [data-vex-back]'); });
    (opener || host.querySelector('[data-vex-close]')).focus();
  }
  function smallScreen() { return VexOverlay.width() <= 650 || adapter.phone; }
  function detail(show) {
    const small = smallScreen();
    host.querySelector('.vex-settings').dataset.detail = String(show);
    host.querySelector('#vex-settings-title').textContent = small && show ? categories.find(c => c[0] === section)[1] : '偏好设置';
    host.querySelector('[data-vex-back]').hidden = !small || !show;
    host.querySelector('.vex-settings-nav').inert = small && show;
    host.querySelector('.vex-settings-content').inert = small && !show;
  }
  window.addEventListener('resize',() => {
    if (!host || host.hidden) return;
    host.dataset.small = String(smallScreen());
    detail(host.querySelector('.vex-settings').dataset.detail === 'true');
  });
  function record(action, result) { audit.unshift({time:new Date().toLocaleTimeString('zh-CN',{hour12:false}),action,result}); }
  function refreshMcpStatus() {
    const status = host?.querySelector('.vex-mcp-status');
    if (status) { status.dataset.state = mcpState; status.querySelector('span').textContent = mcpMessage; }
    const toggle = host?.querySelector('[data-mcp-field=mcpEnabled]');
    if (toggle) toggle.checked = mcpDraft.mcpEnabled;
    const error = host?.querySelector('#vex-mcp-error');
    if (error) { error.hidden = !mcpError; error.textContent = mcpError; }
  }
  function saveMcp() {
    clearTimeout(mcpSaveTimer);
    if (!mcpDraft || adapter.mobile || query.get('child') === '1') return;
    const port = Number(mcpDraft.mcpPort);
    mcpError = !Number.isInteger(port) || port < 1024 || port > 65535 ? '端口须为 1024–65535 之间的整数'
      : mcpDraft.mcpToken.trim().length < 24 ? '访问令牌至少需要 24 个字符'
      : mcpDraft.mcpScope === 'custom' && !/^(?:[a-z]:[\\/]|\/)/i.test(mcpDraft.mcpFolder.trim()) ? '请输入授权目录的绝对路径' : '';
                                                                          
    if (!mcpDraft.mcpEnabled) {
      serviceRevision++; clearTimeout(serviceTimer);
      if (mcpState !== 'stopped') record('停止服务','完成');
      mcpState = 'stopped'; mcpMessage = '服务已停止'; set('mcpEnabled',false);
    }
    if (mcpError) {
      mcpDraft.mcpEnabled = values.mcpEnabled;
      refreshMcpStatus(); return;
    }
    const restart = port !== values.mcpPort || mcpDraft.mcpToken.trim() !== values.mcpToken;
    for (const key of Object.keys(defaults).filter(k => k.startsWith('mcp'))) {
      const value = key === 'mcpPort' ? port : key === 'mcpToken' || key === 'mcpFolder' ? mcpDraft[key].trim() : mcpDraft[key];
      set(key,value);
    }
    if (values.mcpEnabled && (restart || !['running','starting'].includes(mcpState))) {
      const revision = ++serviceRevision;
      clearTimeout(serviceTimer);
      mcpState = 'starting'; mcpMessage = '正在启动…';
      serviceTimer = setTimeout(() => {
        if (revision !== serviceRevision) return;
        const busy = query.get('mcpScenario') === 'port-busy';
        mcpState = busy ? 'error' : 'running';
        mcpMessage = busy ? '启动失败：端口已被占用，请更换端口' : `运行中 · http://127.0.0.1:${values.mcpPort}/mcp/`;
        if (busy) { mcpDraft.mcpEnabled = false; set('mcpEnabled',false); }
        record('启动服务',busy ? '端口占用' : '成功'); refreshMcpStatus();
      },400);
    }
    refreshMcpStatus();
  }
                                                      
  async function pickFolder(key) {
    if (!window.showDirectoryPicker) { adapter.toast?.('当前浏览器不支持目录选择，请直接输入路径'); return; }
    let handle;
    try { handle = await window.showDirectoryPicker(); }
    catch (error) { if (error?.name !== 'AbortError') adapter.toast?.('未能读取所选目录'); return; }
    set(key, handle.name);
    const field = host.querySelector(`[data-vex-pref="${key}"]`); if (field) field.value = values[key];
    adapter.toast?.(`已选择目录「${handle.name}」，桌面版会写入完整路径`);
  }
  async function copy(text) { try { await navigator.clipboard.writeText(text); adapter.toast?.('已复制到剪贴板'); } catch { adapter.toast?.('复制不可用，请选择配置文本复制'); } }
  function mcpAction(action) {
    if (adapter.mobile || query.get('child') === '1') return;
    if (action === 'reveal') { const input = host.querySelector('[data-mcp-field=mcpToken]'); input.type = input.type === 'password' ? 'text' : 'password'; host.querySelector('[data-mcp-action=reveal]').setAttribute('aria-pressed',String(input.type === 'text')); return; }
    if (action === 'token') { mcpDraft.mcpToken = 'vx_' + crypto.randomUUID().replaceAll('-',''); saveMcp(); render(); return; }
    if (action === 'copy') { const pre = host.querySelector('#vex-client-config'); copy(pre ? pre.textContent : ''); return; }
    if (action === 'refresh') { record('刷新审计','完成'); render(); return; }
    if (action === 'test') {
      const output = host.querySelector('#vex-test-result'); output.textContent = '正在测试连接…';
      generation++; clearTimeout(testTimer); const revision = generation;
      testTimer = setTimeout(() => { if (revision !== generation || !output.isConnected) return; const scenario = query.get('mcpScenario'); const result = mcpState !== 'running' ? '连接失败：服务未启动' : scenario === 'unauthorized' ? '连接失败：令牌验证失败' : scenario === 'timeout' ? '连接超时，请重试' : '连接成功 · 已完成初始化'; output.textContent = result; record('测试连接',result); },500); return;
    }
    if (action === 'read' || action === 'write') {
      const area = host.querySelector('#vex-mcp-request');
      if (mcpState !== 'running') { if (area) area.innerHTML = '<p class="vex-field-error">请先启动服务</p>'; return; }
      if (action === 'read') { area.innerHTML = '<pre class="vex-code">' + esc((adapter.getText?.() || '# 当前文档').slice(0,700)) + '</pre>'; record('读取当前文档','成功'); return; }
      request = {text:adapter.getText?.() || ''};
      area.innerHTML = '<div class="vex-mcp-request"><strong>客户端请求修改当前文档</strong><p>在文档末尾追加一个段落。</p><div class="vex-mcp-actions"><button class="vex-button" data-mcp-action="reject">拒绝</button><button class="vex-button primary" data-mcp-action="approve">允许本次修改</button></div></div>';
      if (!values.mcpConfirm) mcpAction('approve'); return;
    }
    if (action === 'approve' || action === 'reject') {
      const area = host.querySelector('#vex-mcp-request');
      let result = '已拒绝';
      if (action === 'approve' && request) { const current = adapter.getText?.() || ''; if (current !== request.text) result = '文档已变更，请重新请求'; else {adapter.replaceText?.(current + '\n\n通过 MCP 追加的演示段落。\n'); result = '修改已完成，可撤销';} }
      area.textContent = result; record('修改当前文档',result); request = null;
    }
  }
  window.addEventListener('storage',event => { if (!event.key?.startsWith('vex-prototype-pref:')) return; const key = event.key.slice('vex-prototype-pref:'.length); if (!(key in defaults) || (query.get('child') === '1' && key.startsWith('mcp'))) return; try {set(key,event.newValue === null ? defaults[key] : JSON.parse(event.newValue),false);} catch {} });
  document.addEventListener('keydown',event => {
    if ((event.ctrlKey || event.metaKey) && event.key === ',' && !window.VexPresentation?.active) { event.preventDefault(); event.stopImmediatePropagation(); open(); return; }
    if (!host || host.hidden || event.isComposing) return;
    if (event.key === 'Escape') { event.preventDefault(); event.stopImmediatePropagation(); close(); }
    if (event.key === 'Tab') { const items = [...host.querySelectorAll('button,input,select')].filter(el => !el.disabled && !el.closest('[inert]') && el.getClientRects().length); const first = items[0], last = items.at(-1); if (event.shiftKey && document.activeElement === first) {event.preventDefault();last?.focus();} else if (!event.shiftKey && document.activeElement === last) {event.preventDefault();first?.focus();} }
    if (event.ctrlKey || event.metaKey) event.stopImmediatePropagation();
  },true);
  window.addEventListener('vex-language-changed', () => { if (host && !host.hidden) { render(true); if (window.VexL) VexL.sync(host); } });
  function aiTestConnection(provider) {
    const output = host.querySelector('#vex-ai-test-result');
    if (!output) return;
    if (!provider) { output.textContent = '先添加一个供应商'; return; }
    const ready = String(provider.baseUrl || '').trim() && String(provider.apiKey || '').trim() && provider.models.length > 0;
    if (!ready) { output.textContent = '请先填写地址与密钥，并添加模型'; return; }
    output.textContent = '正在测试连接…';
    generation++; clearTimeout(testTimer); const revision = generation;
    testTimer = setTimeout(() => {
      if (revision !== generation || !output.isConnected) return;
      const scenario = query.get('aiScenario');
      const ok = scenario !== 'unauthorized' && scenario !== 'timeout' && scenario !== 'network';
      const list = aiProviders();
      const target = list.find(item => item.id === provider.id);
      if (target) { target.status = ok ? 'ok' : 'failed'; aiSaveProviders(list); render(); }
      const result = scenario === 'unauthorized' ? '连接失败：密钥无效'
        : scenario === 'timeout' ? '连接超时，请重试'
        : scenario === 'network' ? '连接失败：无法访问服务'
        : `连接成功 · ${provider.models[0].name}`;
      const outputAfterRender = host.querySelector('#vex-ai-test-result');
      if (outputAfterRender) outputAfterRender.textContent = result;
    },500);
  }
  window.VexPreferences = {values,open,close,set,get adapter() { return adapter; },configure(value) { adapter = value; for (const [key,value] of Object.entries(values)) set(key,value,false); if (values.mcpEnabled) { mcpDraft = {...values}; saveMcp(); } }};
})();
