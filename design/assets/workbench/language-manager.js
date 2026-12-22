(function(){
  'use strict';
  if(!window.VexProto)return;
  var BUILTIN=['zh-CN','zh-Hant','en-US','ja-JP'];
  var CHIPS={'zh-CN':'中','zh-Hant':'繁','en-US':'EN','ja-JP':'日'};
  var NAMES={'zh-CN':'简体中文','zh-Hant':'繁體中文','en-US':'English','ja-JP':'日本語'};
  var PROJECTS=['Vex','Vex.Core','Vex.Git'];
  var DATA={
    'Vex':{
      'VexL.Git.Badge.New':{'zh-CN':'新增','zh-Hant':'新增','en-US':'New','ja-JP':'新規'},
      'VexL.Git.Sync.Push':{'zh-CN':'推送','zh-Hant':'推送','en-US':'Push','ja-JP':'プッシュ'},
      'VexL.Slash.Callout':{'zh-CN':'提示框','zh-Hant':'提示框','en-US':'Callout','ja-JP':'コールアウト'},
      'VexL.Slash.InsertTable':{'zh-CN':'| 列一 | 列二 |','zh-Hant':'| 列一 | 列二 |','en-US':'| Column 1 | Column 2 |','ja-JP':'| 列 1 | 列 2 |'}
    },
    'Vex.Core':{
      'Workspace.OverlappingFolder':{'zh-CN':'新文件夹与现有工作区文件夹重叠，无法添加。','zh-Hant':'新資料夾與現有工作區資料夾重疊，無法新增。','en-US':'The new folder overlaps an existing workspace folder and cannot be added.','ja-JP':'新しいフォルダが既存のワークスペースフォルダと重複しているため、追加できません。'},
      'Workspace.Switched':{'zh-CN':'工作区已切换。','zh-Hant':'工作區已切換。','en-US':'The workspace has switched.','ja-JP':'ワークスペースが切り替わりました。'},
      'Export.BrandName':{'zh-CN':'维刻 Vex','zh-Hant':'維刻 Vex','en-US':'Vex','ja-JP':'維刻 Vex'},
      'Mermaid.Source.Flowchart':{'zh-CN':'flowchart LR\n  A[记录想法] --> B[梳理结构]…','zh-Hant':'flowchart LR\n  A[記錄想法] --> B[梳理結構]…','en-US':'flowchart LR\n  A[Capture ideas] --> B[Organize]…','ja-JP':'flowchart LR\n  A[アイデアを記録] --> B[構成を整理]…'}
    },
    'Vex.Git':{
      'Errors.CommitIdentityMissing':{'zh-CN':'尚未配置 Git 提交身份…','zh-Hant':'尚未設定 Git 提交身份…','en-US':'No Git commit identity configured…','ja-JP':'Git のコミット身份が未設定…'},
      'Errors.MergeConflictsFormat':{'zh-CN':'与 {0} 合并存在冲突…','zh-Hant':'與 {0} 合併存在衝突…','en-US':'Merging {0} has conflicts…','ja-JP':'{0} とのマージに競合…'}
    }
  };
  var cultures=BUILTIN.slice();
  var selectedProject='Vex';
  var selectedColumn=null;
  var dirty=false;
  var labels={
    'zh-CN':{add:'添加语言',remove:'删除语言',save:'保存全部',saved:'已保存 i18n/<工程>_<语言>.json 并广播 I18nManager 刷新（演示）',added:'已添加语言列（演示）',removed:'已删除语言 {0} 的全部 json（演示）',locked:'内置语言不可删除',pick:'点击第 2 列起的语言列头再删除',files:'语言文件',noCustom:'当前没有可删除的自定义语言'},
    'zh-Hant':{add:'新增語言',remove:'刪除語言',save:'儲存全部',saved:'已儲存 i18n/<專案>_<語言>.json 並廣播 I18nManager 重新整理（演示）',added:'已新增語言列（演示）',removed:'已刪除語言 {0} 的全部 json（演示）',locked:'內建語言不可刪除',pick:'點擊第 2 欄起的語言欄位標題再刪除',files:'語言檔案',noCustom:'目前沒有可刪除的自訂語言'},
    'en-US':{add:'Add language',remove:'Delete language',save:'Save all',saved:'Saved i18n/<project>_<language>.json and refreshed via I18nManager (demo)',added:'Language column added (demo)',removed:'Deleted all json files of {0} (demo)',locked:'Built-in languages cannot be deleted',pick:'Click a language column header (2nd onward) to delete',files:'Language files',noCustom:'No custom language to delete'},
    'ja-JP':{add:'言語を追加',remove:'言語を削除',save:'すべて保存',saved:'i18n/<プロジェクト>_<言語>.json を保存し I18nManager で更新（デモ）',added:'言語列を追加しました（デモ）',removed:'{0} の全 json を削除しました（デモ）',locked:'内蔵言語は削除できません',pick:'2 列目以降の言語見出しをクリックしてから削除',files:'言語ファイル',noCustom:'削除できるカスタム言語がありません'}
  };
  function T(key){var culture=(window.VexL&&VexL.culture)||'zh-CN';var table=labels[culture]||labels['zh-CN'];return table[key]||labels['zh-CN'][key];}
  function status(message){var node=document.getElementById('langmgr-status');if(node)node.textContent=message;}
  function renderFiles(){
    var host=document.getElementById('langmgr-files');if(!host)return;
    host.innerHTML='';
    PROJECTS.forEach(function(project){
      var row=document.createElement('div');
      row.className='langmgr-file'+(project===selectedProject?' selected':'');
      row.setAttribute('role','option');
      row.setAttribute('aria-selected',String(project===selectedProject));
      row.innerHTML='<span class="lm-file-ico"><svg class="ico" aria-hidden="true"><use href="#i-file"/></svg></span>'+
        '<span class="lm-file-name">'+project+'</span>'+
        '<span class="lm-file-count">'+Object.keys(DATA[project]).length+' 键</span>';
      row.onclick=function(){selectedProject=project;renderFiles();renderTable();};
      host.appendChild(row);
    });
  }
  function renderTable(){
    var head=document.getElementById('langmgr-head');var body=document.getElementById('langmgr-body');
    if(!head||!body)return;
    var headRow=document.createElement('tr');
    var keyTh=document.createElement('th');keyTh.textContent='Key';keyTh.className='locked';headRow.appendChild(keyTh);
    cultures.forEach(function(culture){
      var th=document.createElement('th');
      var builtin=BUILTIN.indexOf(culture)>=0;
      th.className=builtin?'locked':'removable'+(selectedColumn===culture?' selected':'');
      th.title=builtin?'内置语言不可删除':T('pick');
      var head=document.createElement('span');head.className='lm-head';
      var chip=document.createElement('span');chip.className='lm-col-chip';chip.textContent=CHIPS[culture]||culture.slice(0,2).toUpperCase();
      var name=document.createElement('span');name.textContent=NAMES[culture]||culture;
      head.appendChild(chip);head.appendChild(name);
      if(builtin){var lock=document.createElement('span');lock.className='lm-lock';lock.textContent='🔒';head.appendChild(lock);}
      th.appendChild(head);
      if(!builtin)th.onclick=function(){selectedColumn=selectedColumn===culture?null:culture;renderTable();};
      headRow.appendChild(th);
    });
    head.innerHTML='';head.appendChild(headRow);
    body.innerHTML='';
    var keys=Object.keys(DATA[selectedProject]);
    keys.forEach(function(key){
      var row=document.createElement('tr');
      var keyCell=document.createElement('td');keyCell.className='lm-key';keyCell.textContent=key;row.appendChild(keyCell);
      cultures.forEach(function(culture){
        var cell=document.createElement('td');
        cell.contentEditable='true';
        cell.textContent=(DATA[selectedProject][key]&&DATA[selectedProject][key][culture])||'（缺失）';
        cell.addEventListener('input',function(){
          dirty=true;
          DATA[selectedProject][key]=DATA[selectedProject][key]||{};
          DATA[selectedProject][key][culture]=cell.textContent;
          status('未保存的修改：'+key);
        });
        row.appendChild(cell);
      });
      body.appendChild(row);
    });
    var removeButton=document.getElementById('langmgr-remove');
    if(removeButton)removeButton.disabled=!cultures.some(function(culture){return BUILTIN.indexOf(culture)<0;});
  }
  function refreshAll(){renderFiles();renderTable();}
  var add=document.getElementById('langmgr-add');
  if(add)add.onclick=function(){
    var culture=window.prompt('新语言文化名（如 fr-FR / de-DE）：','fr-FR');
    if(!culture)return;
    culture=culture.trim();
    if(!/^[a-z]{2,8}(-[A-Za-z0-9]{2,8})?$/.test(culture)){status('文化名格式不合法：'+culture);return;}
    if(cultures.indexOf(culture)>=0){status('语言已存在：'+culture);return;}
    cultures.push(culture);
    status(T('added'));
    dirty=true;
    refreshAll();
  };
  var remove=document.getElementById('langmgr-remove');
  if(remove)remove.onclick=function(){
    if(!selectedColumn){status(T('pick'));return;}
    if(BUILTIN.indexOf(selectedColumn)>=0){status(T('locked'));return;}
    if(!window.confirm('删除语言 '+selectedColumn+'？将删除 i18n/ 下该语言全部工程的 json 文件。'))return;
    cultures=cultures.filter(function(culture){return culture!==selectedColumn;});
    status(T('removed').replace('{0}',selectedColumn));
    selectedColumn=null;
    dirty=true;
    refreshAll();
  };
  var save=document.getElementById('langmgr-save');
  if(save)save.onclick=function(){
    status(T('saved'));
    dirty=false;
  };
  document.addEventListener('vex-language-changed',function(){selectedColumn=null;refreshAll();});
  refreshAll();
})();
