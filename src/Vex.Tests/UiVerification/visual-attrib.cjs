const fs = require('node:fs')
const path = require('node:path')
const {chromium} = require('playwright')

const [prototype, native, output] = process.argv.slice(2)
if (!prototype || !native) throw new Error('visual-attrib.cjs <prototypeDir> <nativeDir> [outputJson]')
const GAP = 8
const CLUSTER_LIMIT = 12

const selectorToClass = {
    '.app-window': null,
    '.file-row': 'file-row',
    '.menu-flyout': {14: 'file-flyout', 15: 'view-flyout'},
    '.submenu': {16: 'recent-list', 17: 'export-list', 18: 'encoding-list'},
    '.git-right': 'git-right',
    '.git-image-stage': 'git-image-cols',
    '.cp-input': 'palette-input',
    '#map-settings': 'map-settings-pop',
    '#chapter-title-input': 'chapter-title-input',
    '#node-inspector': 'node-inspector',
    '.vex-element-menu': 'block-context-menu',
    '.dg-picker': 'dg-picker',
    '#document-save-details': 'save-details'
}

const contentHeightSelectors = new Set(['#document-save-details'])

async function decode(page, file) {
    const url = 'data:image/png;base64,' + fs.readFileSync(file).toString('base64')
    return page.evaluate(async src => {
        const img = new Image()
        img.src = src
        await img.decode()
        const canvas = document.createElement('canvas')
        canvas.width = img.width
        canvas.height = img.height
        const ctx = canvas.getContext('2d')
        ctx.drawImage(img, 0, 0)
        return {data: ctx.getImageData(0, 0, img.width, img.height).data, width: img.width, height: img.height}
    }, url)
}

function analyze(a, b) {
    const {data: A, width: w, height: h} = a
    const B = b.data
    const total = w * h
    let matches = 0, near = 0, mismatch = 0, tolerance = 0, edges = 0, edgeMatched = 0
    const mask = new Uint8Array(total)
    const lum = new Float32Array(total)
    for (let i = 0; i < total; i++) {
        const p = i * 4
        lum[i] = 0.2126 * A[p] + 0.7152 * A[p + 1] + 0.0722 * A[p + 2]
    }
    const hist = new Uint32Array(256)
    for (let i = 0; i < total; i++) hist[Math.round(lum[i])]++
    const bg = hist.indexOf(Math.max(...hist))
    let textSum = 0, textCount = 0
    for (let y = 1; y < h; y++) for (let x = 1; x < w; x++) {
        const i = y * w + x, p = i * 4
        if (Math.abs(A[p + 1] - A[p - 3]) > 32 || Math.abs(A[p + 1] - A[p + 1 - 4 * w]) > 32) {
            edges++
            textSum += lum[i]
            textCount++
        }
    }
    const text = textCount ? textSum / textCount : bg
    const threshold = Math.abs((bg + text) / 2 - bg)
    const stack = []
    for (let i = 0; i < total; i++) {
        const p = i * 4
        const d = Math.max(Math.abs(A[p] - B[p]), Math.abs(A[p + 1] - B[p + 1]), Math.abs(A[p + 2] - B[p + 2]), Math.abs(A[p + 3] - B[p + 3]))
        const x = i % w, y = (i - x) / w
        if (x && Math.abs(A[p + 1] - A[p - 3]) > 32) {
            if (d <= 16) edgeMatched++
        } else if (y && Math.abs(A[p + 1] - A[p + 1 - 4 * w]) > 32) {
            if (d <= 16) edgeMatched++
        }
        if (d <= 16) {
            matches++
            continue
        }
        mismatch++
        const bl = 0.2126 * B[p] + 0.7152 * B[p + 1] + 0.0722 * B[p + 2]
        const classA = Math.abs(lum[i] - bg) > threshold
        const classB = Math.abs(bl - bg) > threshold
        if (classA === classB) {
            tolerance++
            continue
        }
        mask[i] = 1
        stack.push(i)
    }
    let near1px = matches
    for (let i = 0; i < total; i++) {
        if (mask[i]) continue
        const p = i * 4
        const d = Math.max(Math.abs(A[p] - B[p]), Math.abs(A[p + 1] - B[p + 1]), Math.abs(A[p + 2] - B[p + 2]), Math.abs(A[p + 3] - B[p + 3]))
        if (d <= 16) continue
        const x = i % w, y = (i - x) / w
        let found = false
        for (let dy = -1; dy <= 1 && !found; dy++) for (let dx = -1; dx <= 1 && !found; dx++) {
            const nx = x + dx, ny = y + dy
            if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue
            const q = (ny * w + nx) * 4
            if (Math.abs(A[p] - B[q]) <= 16 && Math.abs(A[p + 1] - B[q + 1]) <= 16 &&
                Math.abs(A[p + 2] - B[q + 2]) <= 16 && Math.abs(A[p + 3] - B[q + 3]) <= 16) found = true
        }
        if (found) near1px++
    }
    const seen = new Uint8Array(total)
    const raw = []
    for (const start of stack) {
        if (!mask[start] || seen[start]) continue
        const queue = [start]
        seen[start] = 1
        let pixels = 0, minX = w, minY = h, maxX = 0, maxY = 0
        while (queue.length) {
            const i = queue.pop()
            pixels++
            const x = i % w, y = (i - x) / w
            if (x < minX) minX = x
            if (x > maxX) maxX = x
            if (y < minY) minY = y
            if (y > maxY) maxY = y
            for (let dy = -1; dy <= 1; dy++) for (let dx = -1; dx <= 1; dx++) {
                const nx = x + dx, ny = y + dy
                if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue
                const j = ny * w + nx
                if (mask[j] && !seen[j]) {
                    seen[j] = 1
                    queue.push(j)
                }
            }
        }
        raw.push({pixels, minX, minY, maxX, maxY})
    }
    let clusters = raw.map(c => ({...c}))
    let changed = true
    while (changed) {
        changed = false
        outer: for (let i = 0; i < clusters.length; i++) for (let j = i + 1; j < clusters.length; j++) {
            const a = clusters[i], b = clusters[j]
            if (a.minX - GAP <= b.maxX + GAP && b.minX - GAP <= a.maxX + GAP &&
                a.minY - GAP <= b.maxY + GAP && b.minY - GAP <= a.maxY + GAP) {
                a.pixels += b.pixels
                a.minX = Math.min(a.minX, b.minX)
                a.minY = Math.min(a.minY, b.minY)
                a.maxX = Math.max(a.maxX, b.maxX)
                a.maxY = Math.max(a.maxY, b.maxY)
                clusters.splice(j, 1)
                changed = true
                break outer
            }
        }
    }
    clusters.sort((x, y) => y.pixels - x.pixels)
    const pct = n => +(100 * n / total).toFixed(2)
    return {
        total, width: w, height: h,
        full: pct(matches), near1px: pct(near1px), mismatch: pct(mismatch),
        fontTolerance: +(100 * matches / (total - tolerance)).toFixed(2),
        toleranceShare: pct(tolerance),
        geometryInk: {edges, matched: edgeMatched, score: edges ? +(100 * edgeMatched / edges).toFixed(2) : null},
        clusters: clusters.slice(0, CLUSTER_LIMIT).map(c => ({
            box: [c.minX, c.minY, c.maxX - c.minX + 1, c.maxY - c.minY + 1],
            pixels: c.pixels,
            shareOfMismatch: +(100 * c.pixels / Math.max(1, mismatch)).toFixed(1)
        })),
        clusterCount: clusters.length
    }
}

function compareGeometry(scene) {
    const protoFile = path.join(prototype, scene + '.png.json')
    const nativeFile = path.join(native, scene + '.png.json')
    if (!fs.existsSync(protoFile) || !fs.existsSync(nativeFile)) return null
    const proto = JSON.parse(fs.readFileSync(protoFile, 'utf8').replace(/^\uFEFF/, '')).boxes
    const nat = JSON.parse(fs.readFileSync(nativeFile, 'utf8').replace(/^\uFEFF/, '')).boxes
    const id = Number(scene.slice(0, 2))
    const rows = [], unmapped = []
    for (const [selector, box] of Object.entries(proto)) {
        const mapped = selectorToClass[selector]
        const className = mapped === null ? null
            : (mapped && typeof mapped === 'object') ? mapped[id]
            : (mapped ?? selector.replace(/^[.#]/, ''))
        if (mapped === null || !className) continue
        const target = nat[className]
        if (!target) {
            unmapped.push(selector)
            continue
        }
        const deltas = {
            x: +(box.x - target.x).toFixed(2), y: +(box.y - target.y).toFixed(2),
            width: +(box.width - target.width).toFixed(2), height: +(box.height - target.height).toFixed(2)
        }
        const contentHeight = contentHeightSelectors.has(selector)
        const worst = Math.max(...Object.entries(deltas).filter(([key]) => !contentHeight || key !== 'height').map(([, value]) => Math.abs(value)))
        rows.push({selector, className, deltas, worst, pass: worst <= 0.5, contentHeight})
    }
    return {rows, unmapped}
}

async function main() {
    const scenes = fs.readdirSync(prototype).filter(n => n.endsWith('.png')).sort()
        .map(n => n.slice(0, -4)).filter(n => /^\d{2}-/.test(n))
    if (!scenes.length) throw new Error('No scene captures in ' + prototype)
    const browser = await chromium.launch({headless: true})
    const page = await browser.newPage()
    const report = {}
    try {
        for (const scene of scenes) {
            const nativeFile = path.join(native, scene + '.png')
            if (!fs.existsSync(nativeFile)) {
                report[scene] = {missing: true}
                continue
            }
            const a = await decode(page, path.join(prototype, scene + '.png'))
            const b = await decode(page, nativeFile)
            if (a.width !== b.width || a.height !== b.height) throw new Error(scene + ' size mismatch')
            report[scene] = analyze(a, b)
            const geometry = compareGeometry(scene)
            if (geometry) {
                report[scene].geometry = {
                    pass: geometry.rows.every(r => r.pass),
                    rows: geometry.rows, unmapped: geometry.unmapped
                }
            }
            console.log(scene, 'full', report[scene].full + '%', 'fontTol', report[scene].fontTolerance + '%',
                'clusters', report[scene].clusterCount, 'top', JSON.stringify(report[scene].clusters[0] ?? null))
        }
    } finally {
        await browser.close()
    }
    if (output) fs.writeFileSync(output, JSON.stringify(report, null, 2))
}

main().catch(error => {
    console.error(error)
    process.exitCode = 1
})
