const fs = require('node:fs')
const path = require('node:path')
const {chromium} = require('playwright')

const [prototype, native, output] = process.argv.slice(2)
const width = Number(process.env.VEX_PARITY_WIDTH || 1440)
const height = Number(process.env.VEX_PARITY_HEIGHT || 900)
const scale = Number(process.env.VEX_PARITY_SCALE || 1)
const theme = process.env.VEX_PARITY_THEME || 'light'
const selected = process.env.VEX_PARITY_SCENES?.split(',').filter(Boolean)
if (!output) throw new Error('compare-workbench.cjs <prototype> <native> <output>')
const views = [
    ['01-instant', '即时编辑'],
    ['02-source', '源码'],
    ['03-read', '阅读'],
    ['04-map', '导图'],
    ['05-source-render', '源码与预览'],
    ['06-three', '三视图'],
    ['07-appearance-menu', '外观菜单'],
    ['08-preferences', '偏好设置'],
    ['09-typography-gallery', '排版面板'],
    ['10-presentation', '演示'],
    ['11-templates', '模板中心'],
    ['12-find', '查找'],
    ['13-replace', '替换'],
    ['14-file-menu', '文件菜单'],
    ['15-view-menu', '视图菜单'],
    ['16-submenu-recent', '最近打开子菜单'],
    ['17-submenu-export', '导出子菜单'],
    ['18-submenu-encoding', '编码子菜单'],
    ['19-dlg-rename', '重命名对话框'],
    ['20-dlg-delete', '删除对话框'],
    ['21-dlg-about', '关于对话框'],
    ['22-dlg-error', '导出错误弹窗'],
    ['23-dlg-error-detail', '错误详情展开'],
    ['24-notice-save-error', '保存失败通知'],
    ['25-dialog-compare', '版本比较对话框'],
    ['26-notice-external', '外部修改通知'],
    ['27-notice-drafts', '草稿通知'],
    ['28-dialog-recover', '草稿恢复对话框'],
    ['29-git-hero', 'Git 初始化页'],
    ['30-git-changes', 'Git 变更页'],
    ['31-git-diff', 'Git 文本差异'],
    ['32-git-diff-image', 'Git 图片差异'],
    ['33-git-history', 'Git 历史'],
    ['34-git-branch-pop', 'Git 分支弹层'],
    ['35-palette-filtered', '命令面板过滤'],
    ['36-mermaid-picker', 'Mermaid 选择器'],
    ['37-map-settings', '导图设置弹层'],
    ['38-node-inspector', '节点检查器'],
    ['39-save-details', '保存详情面板'],
    ['40-welcome-empty', '欢迎空态'],
    ['41-element-context-menu', '块右键菜单']
]
const image = (dir, name) => 'data:image/png;base64,' + fs.readFileSync(path.join(dir, name + '.png')).toString('base64')

const controls = {
    '12-find': [856, 80, 568, 130],
    '13-replace': [856, 80, 568, 175],
    '16-submenu-recent': [80, 34, 620, 475],
    '17-submenu-export': [80, 34, 620, 595],
    '18-submenu-encoding': [80, 34, 620, 595],
    '23-dlg-error-detail': [420, 280, 600, 340],
    '24-notice-save-error': [0, 34, 1440, 62],
    '25-dialog-compare': [410, 228, 620, 444],
    '26-notice-external': [0, 34, 1440, 62],
    '27-notice-drafts': [0, 34, 1440, 62],
    '28-dialog-recover': [410, 355, 620, 190],
    '32-git-diff-image': [584, 127, 856, 514],
    '35-palette-filtered': [440, 96, 560, 175],
    '36-mermaid-picker': [764, 104, 676, 432],
    '37-map-settings': [998, 100, 442, 440],
    '38-node-inspector': [1128, 100, 312, 550],
    '39-save-details': [0, 34, 395, 466],
    '40-welcome-empty': [635, 300, 452, 310],
    '41-element-context-menu': [755, 244, 370, 401]
}

async function compare([reference, candidate, read, control, w, h, dpi]) {
    async function load(url) {
        const img = new Image()
        img.src = url
        await img.decode()
        if (img.width !== w || img.height !== h) throw new Error('图像实际尺寸与目标 DPI 不一致')
        const canvas = document.createElement('canvas')
        canvas.width = img.width
        canvas.height = img.height
        const ctx = canvas.getContext('2d')
        ctx.drawImage(img, 0, 0)
        return ctx.getImageData(0, 0, img.width, img.height).data
    }
    const a = await load(reference)
    const b = await load(candidate)
    const diff = document.createElement('canvas')
    diff.width = w
    diff.height = h
    const ctx = diff.getContext('2d')
    const pixels = ctx.createImageData(w, h)
    const left = (read ? 56 : 283)*dpi
    const top = (read ? 70 : 106)*dpi
    let ink=0, inkMatched=0
    const regions = {full: [0, 0], title: [0, 0], navigation: [0, 0], toolbar: [0, 0], body: [0, 0], footer: [0, 0]}
    let exact = 0
    let near = 0
    let local = 0
    const similar = (i, j) => Math.abs(a[i] - b[j]) <= 16 && Math.abs(a[i+1] - b[j+1]) <= 16 &&
        Math.abs(a[i+2] - b[j+2]) <= 16 && Math.abs(a[i+3] - b[j+3]) <= 16
    for (let i = 0; i < a.length; i += 4) {
        const x = i / 4 % w
        const y = Math.floor(i / 4 / w)
        const part = y < 34*dpi ? 'title' : x < left ? 'navigation' : y < top ? 'toolbar' : y < h-38*dpi ? 'body' : 'footer'
        const d = Math.max(Math.abs(a[i] - b[i]), Math.abs(a[i+1] - b[i+1]), Math.abs(a[i+2] - b[i+2]), Math.abs(a[i+3] - b[i+3]))
        if (!d) exact++
        if ((x && Math.abs(a[i+1]-a[i-3])>32) || (y && Math.abs(a[i+1]-a[i+1-4*w])>32)) {
            ink++
            if (d<=16) inkMatched++
        }
        regions.full[1]++
        regions[part][1]++
        if (d <= 16) {
            regions.full[0]++
            regions[part][0]++
            near++
            if (control && x >= control[0] && x < control[0] + control[2] &&
                y >= control[1] && y < control[1] + control[3]) local++
        } else {
            search: for (let dy = -1; dy <= 1; dy++) {
                if (y + dy < 0 || y + dy >= h) continue
                for (let dx = -1; dx <= 1; dx++) {
                    if (x + dx < 0 || x + dx >= w) continue
                    if (similar(i, i + 4 * (dy * w + dx))) {
                        near++
                        break search
                    }
                }
            }
        }
        pixels.data[i] = d > 16 ? 208 : 247
        pixels.data[i+1] = d > 16 ? 41 : 248
        pixels.data[i+2] = d > 16 ? 77 : 251
        pixels.data[i+3] = 255
    }
    ctx.putImageData(pixels, 0, 0)
    const percent = (n, total) => +(100 * n / total).toFixed(2)
    const metrics = Object.fromEntries(Object.entries(regions).map(([k, pair]) => [k, percent(...pair)]))
    metrics.near1px = percent(near, regions.full[1])
    metrics.control = control ? percent(local, control[2] * control[3]) : null
    metrics.exact = percent(exact, regions.full[1])
    metrics.edges = ink ? percent(inkMatched,ink) : null
    return {metrics, diff: diff.toDataURL()}
}

async function main() {
    fs.mkdirSync(output, {recursive: true})
    const browser = await chromium.launch({headless:true, channel: process.env.VEX_BROWSER_CHANNEL})
    try {
        const page = await browser.newPage()
        const rows = []
        const images = []
        for (const [id, name] of views) {
            if(selected?.length && !selected.includes(id.slice(0,2))) continue
            const a = image(prototype, id)
            const b = image(native, id)
            let control = controls[id]
            if(width!==1440 || height!==900) {
                const selector = {16:'.submenu',32:'.git-image-stage',35:'.cp-input',37:'#map-settings',38:'#node-inspector',41:'.vex-element-menu'}[Number(id.slice(0,2))]
                const box = selector && JSON.parse(fs.readFileSync(path.join(prototype,id+'.png.json'))).boxes[selector]
                control = box ? [box.x,box.y,box.width,box.height] : null
            }
            if(control){
                const [x,y,cw,ch]=control.map(v=>Math.round(v*scale))
                const l=Math.max(0,x), t=Math.max(0,y)
                control=[l,t,Math.min(width*scale,x+cw)-l,Math.min(height*scale,y+ch)-t]
                if(control[2]<=0 || control[3]<=0) throw Error('控件超出原型窗口 '+id)
            }
            const {metrics, diff} = await page.evaluate(compare, [a, b, id === '03-read', control,width*scale,height*scale,scale])
            fs.writeFileSync(path.join(output,id+'.png'),Buffer.from(diff.split(',')[1],'base64'))
            rows.push({name, ...metrics, region:control||null})
            images.push([a, b, diff])
        }
        console.table(rows)
        fs.writeFileSync(path.join(output, 'metrics.json'), JSON.stringify(rows, null, 2))
        const table = rows.map(({name, ...scores}, index) =>
            '<tr><td><button onclick="show(' + index + ')">' + name + '</button></td>' +
            Object.keys(scores).filter(k => k !== 'region').map(k => '<td>' + (scores[k] == null ? '—' : scores[k].toFixed(2) + '%') + '</td>').join('') + '</tr>').join('')
        const html = `<!doctype html><html lang="zh-CN"><meta charset="utf-8"><title>Vex 工作台对照</title>
<style>body{margin:24px auto;padding:0 20px;max-width:1440px;color:#1b1d2e;font:14px/1.6 system-ui}table{border-collapse:collapse;width:100%;font-variant-numeric:tabular-nums}td,th{padding:4px 10px;text-align:right;border-bottom:1px solid #e2e2e4}td:first-child,th:first-child{text-align:left}button{font:inherit;color:inherit;background:none;border:0;cursor:pointer;padding:4px 10px;border-radius:5px}button:hover,tr.on{background:#eae9f8}button.on{background:#4338ca;color:white}nav{display:flex;gap:8px;align-items:center;margin:16px 0}img{width:100%;outline:1px solid #e2e2e4}p{color:#55576b}</style>
<h1>Vex 工作台对照</h1><p>${width} × ${height} · ${scale*100}% · ${theme==='dark'?'深色':'浅色'} · 成都，慢慢走</p>
<p>逐像素比较原型与 AwAUI 无头渲染。每个通道差值均不超过 16（取值范围 0–255）计为匹配，最后一列要求完全相同。全图包含所有空白、文字、滚动条和更新提示。红色标出超过容差的像素。分区按原型坐标统计，截图不衡量交互或动效。</p>
<p>1px 容差允许在原型像素对应的 3×3 邻域内匹配。控件区按原型固定矩形统计，不放宽位置，未指定的场景显示横线。</p>
<table><thead><tr><th>布局</th><th>全图</th><th>标题栏</th><th>导航区</th><th>工具栏</th><th>正文区</th><th>底部</th><th>1px 容差</th><th>控件区</th><th>全图零容差</th><th>高反差边缘</th></tr></thead><tbody>${table}</tbody></table>
<nav><strong id="name"></strong><button onclick="mode(0)">原型</button><button onclick="mode(1)">AwAUI</button><button onclick="mode(2)">差异</button></nav>
<img alt="工作台截图">
<script>
const images=${JSON.stringify(images)}
let selected=0, layer=1
function show(n) {
    selected=n
    document.querySelectorAll('tbody tr').forEach((row,i)=>row.classList.toggle('on',i===n))
    document.querySelector('#name').textContent=document.querySelector('tr.on button').textContent
    mode(layer)
}
function mode(n) {
    layer=n
    document.querySelectorAll('nav button').forEach((button,i)=>button.classList.toggle('on',i===n))
    document.querySelector('img').src=images[selected][layer]
}
show(0)
</script></html>`
        fs.writeFileSync(path.join(output, 'index.html'), html)
        await page.setContent(html)
        await page.getByText('差异', {exact: true}).click()
        await page.locator('img').evaluate(img => img.decode())
        if (await page.locator('img').evaluate(img => img.naturalWidth) !== width*scale) throw new Error('对照图加载失败')
    } finally {
        await browser.close()
    }
}

main().catch(error => {console.error(error); process.exitCode = 1})
