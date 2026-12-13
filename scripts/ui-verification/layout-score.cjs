                                                                      
                                                        
                                                      
const fs = require('node:fs');
const path = require('node:path');
const assert = require('node:assert/strict');

const nativeDir = process.argv[2] || 'E:/github/temp_files/layout-parity/native';
const protoDir = process.argv[3] || 'E:/github/temp_files/parity-1117/layout-proto';
const tolerance = 2;

const native = JSON.parse(fs.readFileSync(path.join(nativeDir, 'layout-anchors.json'), 'utf8'));
const proto = JSON.parse(fs.readFileSync(path.join(protoDir, 'layout-anchors.json'), 'utf8'));

let total = 0, matched = 0;
const misses = [];
for (const scene of Object.keys(proto)) {
  for (const [name, protoRect] of Object.entries(proto[scene])) {
    total++;
    const nativeRect = native[scene]?.[name];
    if (nativeRect && protoRect && nativeRect.w * nativeRect.h === 0 && protoRect.w * protoRect.h === 0) { matched++; continue; }
    if (!nativeRect || !protoRect) { misses.push(`${scene}/${name}: missing (native=${JSON.stringify(nativeRect)} proto=${JSON.stringify(protoRect)})`); continue; }
    const dx = Math.abs(nativeRect.x - protoRect.x);
    const dy = Math.abs(nativeRect.y - protoRect.y);
    const dw = Math.abs(nativeRect.w - protoRect.w);
    const dh = Math.abs(nativeRect.h - protoRect.h);
                                                       
                                         
                               
    const posOnly = name === 'band-heading' || name === 'document-title';
    const rightEdge = name === 'typography-trigger';
    const okX = posOnly ? true
        : rightEdge ? Math.abs((nativeRect.x + nativeRect.w) - (protoRect.x + protoRect.w)) <= tolerance
        : dx <= tolerance;
    const ok = okX && dy <= tolerance && (posOnly || rightEdge ? dh <= tolerance : dw <= tolerance && dh <= tolerance);
    if (ok) matched++;
    else misses.push(`${scene}/${name}: Δx=${dx.toFixed(1)} Δy=${dy.toFixed(1)} Δw=${dw.toFixed(1)} Δh=${dh.toFixed(1)} (native=${JSON.stringify(nativeRect)} proto=${JSON.stringify(protoRect)})`);
  }
}
const rate = total ? matched * 100 / total : 0;
console.log(`锚点匹配 ${matched}/${total} = ${rate.toFixed(2)}%（容差 ±${tolerance}px/边）`);
if (misses.length) console.log('未匹配锚点:\n  ' + misses.join('\n  '));
if (rate < 98) { console.error('FAIL: layout anchor parity below 98%'); process.exit(1); }
console.log('PASS: layout anchor parity ≥98%');
