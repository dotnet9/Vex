const fs = require('node:fs')
const path = require('node:path')

const json = file => fs.existsSync(file) ? JSON.parse(fs.readFileSync(file,'utf8').replace(/^\uFEFF/,'')) : null
const moduleFor = id => id >= 29 && id <= 34 ? 'Git' : [4,37,38].includes(id) ? '导图' :
  [1,2,3,5,6,10,12,13,36,41].includes(id) ? '编辑与阅读' : id >= 19 && id <= 28 ? '对话框与通知' : '工作台'
const reasons = {
  12:'查找输入框、匹配计数和焦点样式',13:'替换行、操作按钮和选区位置',
  16:'最近记录、文件菜单命令与子菜单锚点',17:'导出类型与命令行数',18:'编码列表及锚点',23:'错误文本、路径与展开区域',
  24:'失败原因和通知文案',25:'差异内容与弹窗排版',26:'外部改动的状态文案',27:'草稿通知操作与间距',28:'预览列表与选择状态',
  32:'测试仓库文件、图片适配及透明底纹',35:'导出命令数量、分类和焦点',36:'缩略图渲染和分组',
  37:'设置锚点、输入框和复选框',38:'正文编辑器与操作区高度',39:'浏览器副本与桌面保存语义',40:'欢迎页布局与命令',41:'块操作、图标与锚点'
}
function contrast(){
  const text=fs.readFileSync(path.resolve(__dirname,'../../../src/Vex/Styles/palettes.css'),'utf8')
  function luminance(hex){
    return [0.2126,0.7152,0.0722].reduce((s,w,i)=>{
      const x=parseInt(hex.slice(1+i*2,3+i*2),16)/255
      return s+w*(x<=.04045?x/12.92:((x+.055)/1.055)**2.4)
    },0)
  }
  const checks=[]
  for(const [,theme,palette,rule] of text.matchAll(/:root\[data-theme="(light|dark)"\]\[data-palette="([^"]+)"\]\{([^}]+)\}/g)){
    const tokens=Object.fromEntries([...rule.matchAll(/--([\w-]+):(#[\da-fA-F]{6})(?=;|$)/g)].map(m=>[m[1],m[2]]))
    for(const [fg,bg,limit] of [['fg','paper',4.5],['muted','sidebar',4.5],['on-accent','accent',4.5],['accent-ink','surface',4.5],['field-border','field',3],['focus-ring','surface',3]]){
      if(!tokens[fg]||!tokens[bg])throw Error('Missing token '+palette+' '+fg+' '+bg)
      const a=luminance(tokens[fg]), b=luminance(tokens[bg]), ratio=(Math.max(a,b)+.05)/(Math.min(a,b)+.05)
      checks.push({theme,palette,fg,bg,limit,ratio:+ratio.toFixed(3),pass:ratio>=limit})
    }
  }
  if(!checks.length)throw Error('No palette data')
  return checks
}
module.exports = function report(groups,output){
  const rows=[],missing=[],checks=contrast()
  for(const {key,width,height,theme,scale,scenes} of groups){
    const dir=path.join(output,key)
    const files=json(path.join(dir,'comparison','metrics.json'))
    if(fs.existsSync(path.join(dir,'incomplete')) || !files || files.length!==(scenes.length||41)){missing.push(key);continue}
    const ids=fs.readdirSync(path.join(dir,'prototype')).filter(name=>name.endsWith('.png')).sort()
    if(ids.length!==files.length)throw Error('Unexpected prototype count in '+key)
    files.forEach((row,index)=>{
      const png=ids[index],id=Number(png?.slice(0,2))
      if(id!==Number(scenes[index]||index+1))throw Error('Unexpected scene '+png)
      for(const part of ['native','comparison'])if(!fs.existsSync(path.join(dir,part,png)))throw Error('Missing '+part+' '+png)
      const base=fs.existsSync(path.join(output,'baseline',key,png)) ? json(path.join(output,'baseline',key,'metrics.json'))?.find(item=>item.name===row.name) : null
      rows.push({...row,key,theme,scale:scale*100,size:width+'×'+height,png,module:moduleFor(id),
        reason:row.control!=null && row.control<95 ? reasons[id]||'检查控件边界及文字差异' : '',
        before:base?.full??null,prototype:json(path.join(dir,'prototype',png+'.json'))?.boxes,native:json(path.join(dir,'native',png+'.json'))?.boxes})
    })
  }
  const desktop=json(path.join(output,'desktop.json'))||[]
  fs.writeFileSync(path.join(output,'summary.json'),JSON.stringify({missing,rows,checks,desktop},null,2))
  const data=JSON.stringify({missing,rows,checks,desktop}).replaceAll('<','\\u003c')
  const html=`<!doctype html><html lang="zh-CN"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>Vex 视觉验收</title>
<style>body{margin:auto;padding:22px;max-width:1480px;font:14px/1.6 system-ui;color:#222639;background:#f6f7fb}h1{font-size:25px}button,select{padding:6px 10px;border:1px solid #ccd0df;background:white;border-radius:6px;margin:4px;cursor:pointer}strong{color:#4438bc}.list{max-height:290px;overflow:auto;background:white}table{width:100%;border-collapse:collapse;font-variant-numeric:tabular-nums}td,th{text-align:right;padding:5px 8px;border-bottom:1px solid #e1e3eb;white-space:nowrap}th{position:sticky;top:0;background:#e5e6f1}td:first-child{text-align:left}tr.on,tr:hover{background:#eeedfb;cursor:pointer}#stage{overflow:auto;max-height:84vh}img{display:block;width:100%}img.full{width:auto}pre{max-height:320px;overflow:auto;background:white;padding:16px}summary{cursor:pointer;margin:10px auto}p{margin:8px 0}</style>
<h1>Vex · 视觉与多环境验收</h1><div id="filters"></div><p id="summary"></p><div class="list"><table><thead><tr><th>场景</th><th>主题</th><th>缩放</th><th>尺寸</th><th>上轮</th><th>整图</th><th>1px</th><th>局部</th><th>高反差边缘</th></tr></thead><tbody></tbody></table></div>
<p id="heading"></p><div id="modes"></div><div id="stage"><img alt="画面对照"></div>
<details><summary>控件几何与样式</summary><pre id="geo"></pre></details>
<details><summary id="contrast"></summary><pre id="palette"></pre></details>
<details><summary>桌面验证记录</summary><pre id="evidence"></pre><div id="captures"></div></details>
<p>整图和局部按 RGBA 最大通道差 ≤16 计算。1px 只放宽物理位置。边缘指原型绿色通道与相邻像素差值超过 32 的像素，用于观察文字及图标边缘，不能当作文字识别。局部低分提示供排查，所有原始动态内容均保留。对比度按配色令牌计算。</p>
<script>const {missing,rows,checks,desktop}=${data}
const $=s=>document.querySelector(s),choices={}
let current,part='native'
for(const [field,name] of Object.entries({theme:'主题',scale:'缩放',size:'尺寸',module:'模块',name:'场景'})){
  const sel=document.createElement('select');sel.add(new Option('全部'+name,''))
  for(const v of new Set(rows.map(x=>x[field])))sel.add(new Option(v,v))
  sel.onchange=()=>{choices[field]=sel.value;render()};$('#filters').append(sel)
}
function show(r){
  current=r
  $('#heading').textContent=[r.name,r.key,r.reason?'待复核 · '+r.reason:''].join('　')
  $('img').src=part==='baseline'?'baseline/'+r.key+'/'+r.png:r.key+'/'+part+'/'+r.png
  $('#geo').textContent=JSON.stringify({regionPx:r.region,prototype:r.prototype,native:r.native},null,2)
  document.querySelectorAll('tbody tr').forEach(tr=>tr.classList.toggle('on',tr.row===r))
  $('#baseline').disabled=r.before==null
  $('#crop').disabled=!r.region
}
for(const [k,label] of Object.entries({prototype:'原型',native:'当前',comparison:'差异热力图',baseline:'修改前',zoom:'原始尺寸 / 适宽',crop:'局部放大'})){
  const b=document.createElement('button');b.id=k;b.textContent=label;b.onclick=async()=>{
    if(k==='zoom')$('img').classList.toggle('full')
    else if(k==='crop'){
      const img=$('img'), row=current
      img.classList.add('full')
      await img.decode()
      if(row!==current)return
      const [x,y,w,h]=row.region
      const stage=$('#stage')
      stage.scrollTo(x+(w-stage.clientWidth)/2,y+(h-stage.clientHeight)/2)
    }else{part=k;show(current)}
  };$('#modes').append(b)
}
function render(){
  const list=rows.filter(r=>Object.entries(choices).every(([k,v])=>!v||String(r[k])===v)).sort((a,b)=>a.full-b.full)
  const mean=k=>{const values=list.map(r=>r[k]).filter(x=>x!=null);return values.length?(values.reduce((s,x)=>s+x,0)/values.length).toFixed(2)+'%':'—'}
  $('#summary').textContent='当前 '+list.length+' 组　整图 '+mean('full')+'　1px '+mean('near1px')+'　局部 '+mean('control')+'　缺失分组 '+missing.length
  $('tbody').replaceChildren()
  for(const r of list){const tr=$('tbody').insertRow();tr.row=r;tr.onclick=()=>{part='native';show(r)};for(const v of [r.name,r.theme,r.scale+'%',r.size,r.before,r.full,r.near1px,r.control,r.edges])tr.insertCell().textContent=v??'—'}
  $('#stage').hidden=$('#modes').hidden=!list.length
  if(list.length){part='native';show(list[0])}else{$('#heading').textContent='当前筛选无场景';$('#geo').textContent=''}
}
$('#contrast').textContent='配色对比度 · '+checks.filter(x=>x.pass).length+' / '+checks.length+' 通过'
$('#palette').textContent=checks.sort((a,b)=>a.pass-b.pass).map(x=>[x.theme,x.palette,x.fg,x.bg,x.ratio,x.pass?'通过':'低于 '+x.limit].join('　')).join('\\n')
$('#evidence').textContent=desktop.length?JSON.stringify(desktop,null,2):'尚未提供实机记录'
for(const entry of desktop)for(const file of entry.images||[]){
  if(!/^[a-z0-9-]+[.]png$/i.test(file))continue
  const link=document.createElement('a')
  link.href='desktop/'+file
  link.textContent=file
  link.style.marginRight='14px'
  $('#captures').append(link)
}
render()</script></html>`
  fs.writeFileSync(path.join(output,'index.html'),html)
  console.log('VISUAL',rows.length,'missing',missing,'contrast',checks.filter(c=>c.pass).length,checks.length)
  if(missing.length || checks.some(c=>!c.pass))process.exitCode=1
}
