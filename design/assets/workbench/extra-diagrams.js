/* usecase-beta / zenuml / agentflow 渲染器：与原生 CodeWF.Avalonia.Markdown Mermaid/Extra 的 C# 实现同源的浏览器移植。 */
(() => {
  'use strict';
  if (!window.mermaid || !mermaid.registerExternalDiagrams) return;
  const colors = {
    nodeFill: 'var(--diagram-node)', nodeStroke: 'var(--diagram-border)',
    groupFill: 'var(--diagram-soft-0)', groupStroke: 'var(--diagram-border)', groupHdr: 'var(--diagram-node)',
    line: 'var(--diagram-line)', lineSoft: 'var(--diagram-line)',
    text: 'var(--diagram-text)', textSec: 'var(--diagram-text)', textMuted: 'var(--diagram-line)',
    accent: 'var(--accent)', accentFill: 'color-mix(in srgb, var(--accent) 22%, var(--diagram-paper))',
    accentText: 'var(--accent)', bg: 'var(--diagram-paper)',
  };
  const font = 'Inter, "Segoe UI", "Microsoft YaHei UI", "PingFang SC", sans-serif';
  let measureContext = null;
  function measure(text, size, weight) {
    if (!text) return 0;
    if (!measureContext) measureContext = document.createElement('canvas').getContext('2d');
    measureContext.font = (weight >= 600 ? '600 ' : '') + size + 'px ' + font;
    return measureContext.measureText(text).width;
  }
  function ellipsize(text, maxWidth, size, weight) {
    if (measure(text, size, weight) <= maxWidth) return text;
    for (let keep = text.length - 1; keep > 0; keep--) {
      const candidate = text.slice(0, keep) + '…';
      if (measure(candidate, size, weight) <= maxWidth) return candidate;
    }
    return '…';
  }
  function wrap(text, maxWidth, size, weight) {
    const lines = [];
    for (const raw of String(text).split('\n')) {
      if (measure(raw, size, weight) <= maxWidth) { lines.push(raw); continue; }
      let current = '', lastBreak = -1;
      for (const t of raw) {
        const candidate = current + t;
        if (measure(candidate, size, weight) <= maxWidth) {
          current = candidate;
          if (t === ' ') lastBreak = current.length;
          continue;
        }
        if (current.length === 0) { lines.push(t); continue; }
        if (lastBreak > 0) { lines.push(current.slice(0, lastBreak).trimEnd()); current = current.slice(lastBreak) + t; }
        else { lines.push(current.trimEnd()); current = t; }
        lastBreak = -1;
      }
      if (current.length > 0) lines.push(current.trimEnd());
    }
    return lines;
  }
  const f = value => Number(value.toFixed(2)).toString();
  const esc = text => text.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');
  const unquote = text => text.startsWith('"') && text.endsWith('"') && text.length >= 2 ? text.slice(1, -1) : text;
  function makeSvg() {
    const parts = [];
    const api = {
      parts,
      rect(x, y, w, h, fill, stroke, strokeWidth = 1, rx = 8, dash, opacity) {
        let a = `x="${f(x)}" y="${f(y)}" width="${f(w)}" height="${f(h)}" fill="${fill}" stroke="${stroke}" stroke-width="${f(strokeWidth)}"`;
        if (rx > 0) a += ` rx="${f(rx)}" ry="${f(rx)}"`;
        if (dash) a += ` stroke-dasharray="${dash}"`;
        if (opacity < 1) a += ` fill-opacity="${f(opacity)}"`;
        parts.push('<rect ' + a + '/>');
      },
      ellipse(cx, cy, rx, ry, fill, stroke, strokeWidth = 1) {
        parts.push(`<ellipse cx="${f(cx)}" cy="${f(cy)}" rx="${f(rx)}" ry="${f(ry)}" fill="${fill}" stroke="${stroke}" stroke-width="${f(strokeWidth)}"/>`);
      },
      polygon(points, fill, stroke, strokeWidth = 1) {
        parts.push(`<polygon points="${points}" fill="${fill}" stroke="${stroke}" stroke-width="${f(strokeWidth)}"/>`);
      },
      line(x1, y1, x2, y2, stroke, strokeWidth = 1, dash) {
        parts.push(`<line x1="${f(x1)}" y1="${f(y1)}" x2="${f(x2)}" y2="${f(y2)}" stroke="${stroke}" stroke-width="${f(strokeWidth)}" stroke-linecap="round"${dash ? ` stroke-dasharray="${dash}"` : ''}/>`);
      },
      text(x, y, content, fill, size = 14, weight = 400, anchor = 'middle') {
        parts.push(`<text x="${f(x)}" y="${f(y)}" font-family="${font}" font-size="${f(size)}"${weight >= 600 ? ' font-weight="600"' : ''} text-anchor="${anchor}" fill="${fill}" xml:space="preserve">${esc(content)}</text>`);
      },
      edgeLabel(cx, cy, content, fill, bg, size = 12, weight = 400) {
        if (bg) {
          const width = measure(content, size, weight) + 12, height = size + 8;
          api.rect(cx - width / 2, cy - height / 2, width, height, bg, 'none', 0, 6);
        }
        api.text(cx, cy + size * 0.35, content, fill, size, weight);
      },
      edge(x1, y1, x2, y2, stroke, strokeWidth = 1.5, dash, arrow = 'open') {
        api.line(x1, y1, x2, y2, stroke, strokeWidth, dash);
        const angle = Math.atan2(y2 - y1, x2 - x1);
        if (arrow === 'open') {
          const size = 9;
          api.polygon(`${f(x2 - size * Math.cos(angle - 0.44))},${f(y2 - size * Math.sin(angle - 0.44))} ${f(x2)},${f(y2)} ${f(x2 - size * Math.cos(angle + 0.44))},${f(y2 - size * Math.sin(angle + 0.44))}`, stroke, stroke, 1);
        } else if (arrow === 'cross') {
          const arm = 6;
          for (let i = 0; i < 4; i++) {
            const a = angle + Math.PI / 4 + i * Math.PI / 2;
            api.line(x2, y2, x2 + arm * Math.cos(a), y2 + arm * Math.sin(a), stroke, strokeWidth);
          }
        }
      },
    };
    return api;
  }
  function borderPoint(dx, dy, halfW, halfH) {
    if (dx === 0 && dy === 0) return { x: 0, y: 0 };
    const scale = Math.min(Math.abs(dx) < 1e-9 ? Number.MAX_VALUE : halfW / Math.abs(dx), Math.abs(dy) < 1e-9 ? Number.MAX_VALUE : halfH / Math.abs(dy));
    return { x: dx * scale, y: dy * scale };
  }
  function arrange(order, sizes, edges, horizontal, nodeGap, layerGap) {
    const orderIndex = new Map(order.map((id, i) => [id, i]));
    const rank = new Map(order.map(id => [id, 0]));
    for (let round = 0; round < order.length + 1; round++) {
      let changed = false;
      for (const [from, to] of edges) {
        if (!rank.has(from) || !rank.has(to)) continue;
        if (rank.get(to) < rank.get(from) + 1 && rank.get(from) + 1 < order.length) { rank.set(to, rank.get(from) + 1); changed = true; }
      }
      if (!changed) break;
    }
    const layerKeys = [...new Set([...rank.values()])].sort((a, b) => a - b);
    const layers = layerKeys.map(key => order.filter(id => rank.get(id) === key));
    for (let index = 1; index < layers.length; index++) {
      const previous = layers[index - 1];
      const key = id => {
        const parents = edges.filter(e => e.to === id && rank.get(e.from) === rank.get(id) - 1)
          .map(e => { const i = previous.indexOf(e.from); return i >= 0 ? i : previous.length; });
        return parents.length === 0 ? previous.length : parents.reduce((a, b) => a + b, 0) / parents.length;
      };
      layers[index].sort((a, b) => key(a) - key(b) || orderIndex.get(a) - orderIndex.get(b));
    }
    const positions = new Map();
    const layerExtents = layers.map(layer => layer.reduce((sum, id) => sum + ((horizontal ? sizes.get(id).w : sizes.get(id).h) + nodeGap), -nodeGap));
    const crossExtent = layerExtents.length === 0 ? 0 : Math.max(...layerExtents);
    let mainOffset = 0, maxMain = 0;
    for (let index = 0; index < layers.length; index++) {
      const layer = layers[index];
      let crossOffset = (crossExtent - layerExtents[index]) / 2;
      for (const id of layer) {
        const size = sizes.get(id);
        positions.set(id, horizontal ? { x: mainOffset, y: crossOffset } : { x: crossOffset, y: mainOffset });
        crossOffset += (horizontal ? size.h : size.w) + nodeGap;
      }
      const layerMain = layer.length === 0 ? 0 : Math.max(...layer.map(id => horizontal ? sizes.get(id).w : sizes.get(id).h));
      maxMain = Math.max(maxMain, layerMain);
      mainOffset += layerMain + layerGap;
    }
    const width = horizontal ? Math.max(mainOffset - layerGap, maxMain) : crossExtent;
    const height = horizontal ? crossExtent : Math.max(mainOffset - layerGap, maxMain);
    return { positions, width, height };
  }

  const ACTOR_W = 64, ACTOR_H = 74, CASE_W = 172;

  function usecaseParse(source) {
    const model = { horizontal: true, elements: [], boundaries: [], edges: [] };
    const byId = new Map();
    let currentBoundary = -1, literalSequence = 0;
    const addElement = (id, label, kind, stereotype) => {
      if (byId.has(id)) {
        const index = byId.get(id), existing = model.elements[index];
        if ((label !== existing.label && label !== id) || stereotype) {
          model.elements[index] = { ...existing, label: label === id ? existing.label : label, stereotype: stereotype ?? existing.stereotype };
        }
        return index;
      }
      model.elements.push({ id, label, kind, stereotype, boundary: currentBoundary });
      byId.set(id, model.elements.length - 1);
      if (currentBoundary >= 0) model.boundaries[currentBoundary].members.push(id);
      return model.elements.length - 1;
    };
    const addIfMissing = (from, to) => {
      if (!byId.has(from)) addElement(from, from, 'usecase', null);
      if (!byId.has(to)) addElement(to, to, 'usecase', null);
    };
    const edgePattern = /^\s*(?<from>[\w.\-]+|"[^"]+")\s*(?<rev1><)?\s*(?<left>--o|o--|--x|x--|\.\.>|\.\.>>|--\|>|--)\s*(?<lquote>"(?<label>[^"]*)")?\s*(?<arrow>>)?\s*(?<colon>:)?\s*(?<inc>include|extend)?\s*(?<to>[\w.\-]+|"[^"]+")?\s*$/;
    const lines = source.split('\n');
    for (const raw of lines.slice(1)) {
      const line = raw.replace(/\r$/, '').trim();
      if (line.length === 0 || line.startsWith('%%')) continue;
      if (/^direction\s+TB\b/i.test(line)) { model.horizontal = false; continue; }
      if (/^direction\s+LR\b/i.test(line)) { model.horizontal = true; continue; }
      if (line.startsWith('systemBoundary ')) {
        const head = line.slice('systemBoundary '.length).trim();
        const title = head.match(/^[\w.\-]+\s*\[\s*(?<t>[^\]]*)\s*\]$/);
        const id = title ? head.slice(0, title.index).trim() : head.split(' ')[0];
        const label = unquote(title ? title.groups.t : id);
        currentBoundary = model.boundaries.length;
        model.boundaries.push({ id, label, members: [] });
        continue;
      }
      if (line === 'end') { currentBoundary = -1; continue; }
      const actor = line.match(/^actor\s+(?<id>[\w.\-]+)\s*(?:\(\s*(?<label>[^)]*?)\s*\))?\s*(?:@\{[^}]*\})?\s*(?:<<(?<stereo>[^>]*)>>)?\s*$/);
      if (actor) {
        addElement(actor.groups.id,
          actor.groups.label && actor.groups.label.length > 0 ? unquote(actor.groups.label) : actor.groups.id,
          'actor', actor.groups.stereo ? '<<' + actor.groups.stereo + '>>' : null);
        continue;
      }
      const edge = line.match(edgePattern);
      if (edge && edge.groups.to) {
        const fromName = unquote(edge.groups.from), toName = unquote(edge.groups.to);
        const marker = edge.groups.left, reversed = !!edge.groups.rev1;
        if (marker === '..>' && edge.groups.inc) {
          addIfMissing(fromName, toName);
          model.edges.push({ from: fromName, to: toName, kind: edge.groups.inc.toLowerCase() === 'include' ? 'include' : 'extend', label: edge.groups.inc.toLowerCase() === 'include' ? '«include»' : '«extend»', reversed });
          continue;
        }
        const kind = { '--|>': 'generalization', '--o': 'aggregateEnd', 'o--': 'aggregateStart', '--x': 'crossEnd', 'x--': 'crossStart' }[marker] ?? 'association';
        addIfMissing(fromName, toName);
        model.edges.push({ from: fromName, to: toName, kind, label: edge.groups.label ?? null, reversed });
        continue;
      }
      const useCase = line.match(/^(?<id>[\w.\-]+)\s*(?:\(\s*"?(?<paren>[^)]*?)"?\s*\)|\[\s*"?(?<bracket>[^\]]*?)"?\s*\])?\s*(?:@\{[^}]*\})?\s*(?:<<[^>]*>>)?\s*$/);
      if (useCase && useCase.groups.id) {
        const id = useCase.groups.id;
        const label = useCase.groups.paren && useCase.groups.paren.length > 0 ? unquote(useCase.groups.paren)
          : useCase.groups.bracket && useCase.groups.bracket.length > 0 ? unquote(useCase.groups.bracket) : id;
        addElement(id, label, 'usecase', null);
        continue;
      }
      if (line.startsWith('"') && line.endsWith('"') && line.length >= 2) {
        literalSequence++;
        addElement('literal' + literalSequence, line.slice(1, -1), 'literal', null);
      }
    }
    if (model.elements.length === 0) throw new Error('usecase diagram needs actors or use cases.');
    return model;
  }

  function usecaseRenderBody(svg, source) {
    const model = usecaseParse(source);
    const sizes = new Map();
    for (const element of model.elements) {
      if (element.kind === 'actor') sizes.set(element.id, { w: ACTOR_W, h: ACTOR_H });
      else sizes.set(element.id, { w: CASE_W, h: wrap(element.label, CASE_W - 28, 13).length * 18 + 34 });
    }
    const order = model.elements.map(e => e.id);
    const layout = arrange(order, sizes,
      model.edges.filter(e => ['association', 'aggregateEnd', 'aggregateStart'].includes(e.kind)).map(e => [e.from, e.to]),
      model.horizontal, 40, 84);
    const centers = new Map();
    for (const element of model.elements) {
      const pos = layout.positions.get(element.id), size = sizes.get(element.id);
      centers.set(element.id, { x: pos.x + size.w / 2, y: pos.y + size.h / 2 });
    }
    for (const boundary of model.boundaries) {
      const members = boundary.members.filter(id => centers.has(id));
      if (members.length === 0) continue;
      const left = Math.min(...members.map(id => centers.get(id).x - sizes.get(id).w / 2)) - 18;
      const right = Math.max(...members.map(id => centers.get(id).x + sizes.get(id).w / 2)) + 18;
      const top = Math.min(...members.map(id => centers.get(id).y - sizes.get(id).h / 2)) - 34;
      const bottom = Math.max(...members.map(id => centers.get(id).y + sizes.get(id).h / 2)) + 16;
      svg.rect(left, top, right - left, bottom - top, colors.groupFill, colors.groupStroke, 1, 14);
      svg.text(left + 14, top + 20, ellipsize(boundary.label, right - left - 28, 13, 600), colors.textSec, 13, 600, 'start');
    }
    for (const element of model.elements) {
      const center = centers.get(element.id), size = sizes.get(element.id);
      const cx = center.x, cy = center.y;
      if (element.kind === 'actor') {
        svg.ellipse(cx, cy - 24, 8, 8, 'none', colors.text, 1.5);
        svg.line(cx, cy - 16, cx, cy, colors.text, 1.5);
        svg.line(cx - 11, cy - 10, cx + 11, cy - 10, colors.text, 1.5);
        svg.line(cx, cy, cx - 9, cy + 12, colors.text, 1.5);
        svg.line(cx, cy, cx + 9, cy + 12, colors.text, 1.5);
        svg.text(cx, cy + 26, ellipsize(element.label, size.w + 40, 13, 600), colors.text, 13, 600);
        if (element.stereotype) svg.text(cx, cy + 42, element.stereotype, colors.textMuted, 11);
      } else {
        svg.ellipse(cx, cy, size.w / 2, size.h / 2, element.kind === 'literal' ? colors.groupFill : colors.nodeFill, colors.nodeStroke, 1.25);
        const lines = wrap(element.label, size.w - 28, 13);
        const start = cy - (lines.length - 1) * 9 + 4.5;
        for (let i = 0; i < lines.length; i++) svg.text(cx, start + i * 18, lines[i], colors.text, 13);
        if (element.stereotype) svg.text(cx, cy + size.h / 2 + 14, element.stereotype, colors.textMuted, 11);
      }
    }
    for (const edge of model.edges) {
      if (!centers.has(edge.from) || !centers.has(edge.to)) continue;
      const from = centers.get(edge.from), to = centers.get(edge.to);
      const fs = sizes.get(edge.from), ts = sizes.get(edge.to);
      const s = borderPoint(to.x - from.x, to.y - from.y, fs.w / 2, fs.h / 2);
      const e = borderPoint(from.x - to.x, from.y - to.y, ts.w / 2, ts.h / 2);
      const x1 = from.x + s.x, y1 = from.y + s.y, x2 = to.x + e.x, y2 = to.y + e.y;
      if (edge.kind === 'include' || edge.kind === 'extend') {
        svg.edge(x1, y1, x2, y2, colors.line, 1.4, '5 4', 'open');
        svg.edgeLabel((x1 + x2) / 2, (y1 + y2) / 2 - 9, edge.label, colors.accentText, colors.bg);
      } else if (edge.kind === 'generalization') {
        svg.line(x1, y1, x2, y2, colors.line, 1.4);
        const angle = Math.atan2(y2 - y1, x2 - x1), size = 12;
        svg.polygon(`${f(x2 - size * Math.cos(angle - 0.5))},${f(y2 - size * Math.sin(angle - 0.5))} ${f(x2)},${f(y2)} ${f(x2 - size * Math.cos(angle + 0.5))},${f(y2 - size * Math.sin(angle + 0.5))}`, colors.bg, colors.line, 1.2);
        if (edge.label) svg.edgeLabel((x1 + x2) / 2, (y1 + y2) / 2 - 9, edge.label, colors.textSec, colors.bg);
      } else if (['aggregateEnd', 'aggregateStart', 'crossEnd', 'crossStart'].includes(edge.kind)) {
        svg.line(x1, y1, x2, y2, colors.line, 1.4);
        const circle = edge.kind === 'aggregateEnd' || edge.kind === 'aggregateStart';
        if (circle) svg.ellipse(x2, y2, 4.5, 4.5, colors.bg, colors.line, 1.2);
        else { svg.line(x2 - 5, y2 - 5, x2 + 5, y2 + 5, colors.line, 1.4); svg.line(x2 - 5, y2 + 5, x2 + 5, y2 - 5, colors.line, 1.4); }
      } else {
        svg.line(x1, y1, x2, y2, colors.line, 1.4);
        if (edge.label) svg.edgeLabel((x1 + x2) / 2, (y1 + y2) / 2 - 9, edge.label, colors.textSec, colors.bg);
      }
    }
    return { inner: svg.parts.join(''), width: layout.width + 48, height: layout.height + 48 };
  }

  function zenumlParse(source) {
    let title = null, pendingReturn = false;
    const participants = [], byId = new Map(), statements = [];
    const listStack = [statements], ownerStack = [null];
    const declare = (id, name, kind) => {
      if (byId.has(id)) {
        if (name !== null && name !== undefined) participants[byId.get(id)].name = name;
        return;
      }
      byId.set(id, participants.length);
      participants.push({ id, name: name ?? id, kind });
    };
    const annotate = t => t.includes('@Actor') ? 'actor' : t.includes('@Database') ? 'database' : t.includes('@Boundary') ? 'boundary' : 'normal';
    const callPattern = /^(?<id>[\w.\-]+)\.(?<method>\w+)\s*\((?<args>[^)]*)\)\s*(?<open>\{)?\s*$/;
    const newPattern = /^new\s+(?<id>[\w.\-]+)\s*(?:\((?<args>[^)]*)\))?\s*$/;
    const messagePattern = /^(?<from>[\w.\-]+)\s*->>?\s*(?<to>[\w.\-]+)\s*:\s*(?<text>.+)$/;
    const elsePattern = /^}\s*else\s*\{$|^else\s*\{$/;
    const lines = source.split('\n');
    for (let i = 1; i < lines.length; i++) {
      const raw = lines[i].replace(/\r$/, '').trim();
      if (raw.length === 0 || raw.startsWith('//')) continue;
      const line = raw.replace(/\*\*([^*]+)\*\*/g, '$1');
      const target = listStack[listStack.length - 1];
      if (title === null && /^title /i.test(line)) { title = line.slice(6).trim(); continue; }
      if (/^@return/i.test(line) || /^@reply/i.test(line)) { pendingReturn = true; continue; }
      const returnAnnotated = pendingReturn;
      pendingReturn = false;
      if (line === '}' || line === '};') {
        if (listStack.length > 1) { listStack.pop(); ownerStack.pop(); }
        continue;
      }
      if (elsePattern.test(line)) {
        const owner = ownerStack[ownerStack.length - 1];
        if (owner && owner.elseChildren) listStack[listStack.length - 1] = owner.elseChildren;
        continue;
      }
      const ifMatch = line.match(/^(?<kind>if|while|opt|par)\s*(?:\(\s*(?<cond>[^)]*)\s*\))?\s*\{\s*$/);
      if (ifMatch) {
        const children = [];
        const elseChildren = ifMatch.groups.kind === 'if' ? [] : null;
        const fragment = { type: 'fragment', kind: ifMatch.groups.kind, condition: ifMatch.groups.cond ?? '', children, elseChildren };
        target.push(fragment);
        listStack.push(children);
        ownerStack.push(fragment);
        continue;
      }
      const message = line.match(messagePattern);
      if (message) {
        const from = message.groups.from, to = message.groups.to;
        declare(from, null, 'normal');
        declare(to, null, 'normal');
        target.push({ type: 'message', from, to, text: message.groups.text.trim(), dashed: returnAnnotated });
        continue;
      }
      const create = line.match(newPattern);
      if (create) {
        const id = create.groups.id;
        declare(id, null, 'normal');
        target.push({ type: 'create', participant: id, text: `new ${id}(${create.groups.args.trim()})` });
        continue;
      }
      const call = line.match(callPattern);
      if (call) {
        const id = call.groups.id;
        declare(id, null, 'normal');
        const text = `${id}.${call.groups.method}(${call.groups.args.trim()})`;
        if (call.groups.open) {
          const children = [];
          target.push({ type: 'call', participant: id, text, children });
          listStack.push(children);
          ownerStack.push(null);
        } else target.push({ type: 'call', participant: id, text, children: [] });
        continue;
      }
      const decl = line.match(/^(?<anno>@\w+\s+)?(?<id>[\w.\-]+)(?:\s+as\s+(?<name>.+))?$/);
      if (decl && !line.includes('(') && !line.includes('->')) {
        declare(decl.groups.id, decl.groups.name && decl.groups.name.length > 0 ? decl.groups.name.trim() : null,
          annotate(decl.groups.anno ?? ''));
      }
    }
    if (participants.length === 0) throw new Error('zenuml needs participants or messages.');
    return { title, participants, statements };
  }

  function zenumlRenderBody(svg, source) {
    const { title, participants, statements } = zenumlParse(source);
    const headerH = 46, margin = 30, titleBand = title === null ? 0 : 36, rowStep = 42;
    const widths = participants.map(p => Math.max(112, measure(p.name, 13, 600) + 28));
    const centers = [];
    let offset = margin;
    for (const w of widths) { centers.push(offset + w / 2); offset += w + 26; }
    const columnByIndex = new Map(participants.map((p, i) => [p.id, i]));
    const X = id => columnByIndex.has(id) ? centers[columnByIndex.get(id)] : (centers[centers.length - 1] ?? margin);
    function fragmentSpan(st) {
      const ids = [];
      const collect = item => {
        if (item.type === 'message') { ids.push(item.from, item.to); }
        else if (item.type === 'call') { ids.push(item.participant); item.children.forEach(collect); }
        else if (item.type === 'create') ids.push(item.participant);
        else if (item.type === 'fragment') { item.children.forEach(collect); item.elseChildren?.forEach(collect); }
      };
      collect(st);
      return [...new Set(ids)];
    }
    function renderStatements(items, y, depth, caller) {
      const activationOffsets = new Map();
      const renderOne = (st, y, depth, caller) => {
        if (st.type === 'message') {
          const fromX = X(st.from), toX = X(st.to);
          const sd = activationOffsets.get(st.from) ?? 0, ed = activationOffsets.get(st.to) ?? 0;
          const sx = fromX + (fromX < toX ? 6 + sd * 12 : -6 - sd * 12);
          const ex = toX + (fromX < toX ? -6 - ed * 12 : 6 + ed * 12);
          svg.edge(sx, y, ex, y, st.dashed ? colors.line : colors.accent, 1.5, st.dashed ? '5 4' : null, 'open');
          svg.edgeLabel((sx + ex) / 2, y - 8, st.text, colors.textSec, colors.bg);
          return y + rowStep;
        }
        if (st.type === 'create') {
          const x = X(st.participant);
          const i = columnByIndex.has(st.participant) ? columnByIndex.get(st.participant) : participants.length - 1;
          const w = widths[i];
          svg.rect(x - w / 2, y, w, headerH - 12, colors.accentFill, colors.accent, 1.25, 8);
          svg.text(x, y + (headerH - 12) / 2 + 5, st.participant, colors.accentText, 13, 600);
          svg.text(x + w / 2 + 8, y + (headerH - 12) / 2 + 5, st.text, colors.textMuted, 11, 400, 'start');
          return y + headerH + 10;
        }
        if (st.type === 'call') {
          const x = X(st.participant);
          const barOffset = activationOffsets.get(st.participant) ?? 0;
          activationOffsets.set(st.participant, barOffset + 1);
          if (caller !== null && caller !== undefined && caller !== st.participant) {
            const fromX = X(caller);
            const sx = fromX + (fromX < x ? 6 : -6);
            const ex = x + (fromX < x ? -6 - barOffset * 12 : 6 + barOffset * 12);
            svg.edge(sx, y + 8, ex, y + 8, colors.accent, 1.5, null, 'none');
          }
          svg.text(x + 18 + barOffset * 12, y + 22, st.text, colors.text, 12, 600, 'start');
          const inner = renderStatements(st.children, y + 44, depth + 1, st.participant);
          svg.rect(x - 5 + barOffset * 12, y + 26, 10, Math.max(inner - y, 30), colors.accentFill, colors.accent, 1, 2);
          activationOffsets.set(st.participant, barOffset);
          return Math.max(inner, y + 60);
        }
        if (st.type === 'fragment') {
          const span = fragmentSpan(st);
          const left = span.length === 0 ? centers[0] : Math.min(...span.map(id => X(id))) - widths[columnByIndex.get(span[0]) ?? 0] / 2;
          const right = span.length === 0 ? centers[centers.length - 1] : Math.max(...span.map(id => X(id))) + widths[columnByIndex.get(span[span.length - 1]) ?? 0] / 2;
          const frameTop = y;
          const inner = renderStatements(st.children, y + 36, depth, caller);
          let elseBottom = inner;
          if (st.elseChildren && st.elseChildren.length > 0) {
            svg.line(left - 10, inner + 8, right + 10, inner + 8, colors.lineSoft, 1, '4 4');
            svg.text(left - 2, inner + 25, 'else', colors.textSec, 11, 600, 'start');
            elseBottom = renderStatements(st.elseChildren, inner + 32, depth, caller);
          }
          const frameHeight = Math.max(elseBottom, inner) - frameTop + 10;
          svg.rect(left - 12, frameTop, right - left + 24, frameHeight, 'none', colors.groupStroke, 1.25, 6);
          svg.rect(left - 12, frameTop, 56, 22, colors.groupHdr, colors.groupStroke, 1, 6);
          svg.text(left - 4, frameTop + 16, st.kind, colors.textSec, 11, 600, 'start');
          if (st.condition.length > 0) svg.text(left + 48, frameTop + 16, ellipsize(st.condition, right - left - 46, 11), colors.textMuted, 11, 400, 'start');
          return frameTop + frameHeight + 16;
        }
        return y;
      };
      let current = y;
      for (const item of items) current = renderOne(item, current, depth, caller);
      return current;
    }
    const usedHeight = renderStatements(statements, headerH + titleBand + 26, 0, null);
    if (title !== null) svg.text(offset / 2, 24, title, colors.text, 15, 600);
    for (let i = 0; i < participants.length; i++) {
      const w = widths[i], x = centers[i], kind = participants[i].kind;
      svg.rect(x - w / 2, titleBand + 12, w, headerH - 12, colors.nodeFill, colors.nodeStroke, 1.25, 8);
      svg.text(x, titleBand + 12 + (headerH - 12) / 2 + 5, participants[i].name, colors.text, 13, 600);
      if (kind !== 'normal') svg.text(x, titleBand + 12 + headerH - 3, kind, colors.textMuted, 10);
      svg.line(x, titleBand + headerH, x, titleBand + headerH + usedHeight + 18, colors.lineSoft, 1, '4 5');
    }
    return { inner: svg.parts.join(''), width: offset - 26 + margin, height: titleBand + headerH + usedHeight + 46 };
  }

  const AF_NODE_W = 178, AF_NODE_H = 46, AF_DIAMOND_H = 76, AF_PAD = 18, AF_HEADER = 34, AF_GAP = 26;

  function agentflowParse(source) {
    const horizontal = { value: true };
    let sawHeader = false, title = null;
    const rootContainers = [], roots = [], edges = [], stack = [];
    const currentContainer = () => stack.length > 0 ? stack[stack.length - 1] : null;
    const addNode = node => {
      const container = currentContainer();
      if (!container) roots.push(node);
      else { container.nodes.push(node); container.memberIds.push(node.id); }
    };
    const addContainer = container => {
      const parent = currentContainer();
      if (!parent) rootContainers.push(container);
      else { parent.children.push(container); parent.memberIds.push(container.id); }
    };
    const flowPattern = /^flow\s+(?<id>[\w.\-]+)\s*\[\s*"?(?<label>[^"]*?)"?\s*\]\s*(?<attrs>@\{[^}]*\})?$/;
    const header = /^\s*agentflow(?:-beta)?\s*(?<dir>TB|LR)?\s*$/i;
    const lines = source.split('\n').map(l => l.replace(/\r$/, '')).filter(l => l.trim().length > 0);
    for (const raw of lines) {
      const line = raw.trim();
      const head = line.match(header);
      if (head && !sawHeader) {
        sawHeader = true;
        if (head.groups.dir) horizontal.value = !head.groups.dir.toUpperCase().includes('LR');
        continue;
      }
      if (line.startsWith('title ')) { title = line.slice(6).trim(); continue; }
      if (line === 'global' || line === 'global {') {
        const container = { id: 'global' + (rootContainers.length + stack.length), label: 'Global', isGlobal: true, collapsed: false, children: [], nodes: [], memberIds: [] };
        addContainer(container);
        stack.push(container);
        continue;
      }
      const flow = line.match(flowPattern);
      if (flow) {
        const collapsed = flow.groups.attrs && flow.groups.attrs.includes('collapsed');
        const container = { id: flow.groups.id, label: flow.groups.label, isGlobal: false, collapsed, children: [], nodes: [], memberIds: [] };
        addContainer(container);
        stack.push(container);
        continue;
      }
      if (line === 'end' || line === '}') { if (stack.length > 0) stack.pop(); continue; }
      const node = line.match(/^(?<id>[\w.\-]+)\s*\[\s*"?(?<label>[^"]*?)"?\s*\]\s*(?<attrs>@\{[^}]*\})?\s*$/);
      if (node) {
        const attrs = node.groups.attrs ?? '';
        const shape = attrs.includes('shape:') ? (attrs.includes('input') ? 'input' : attrs.includes('tool') ? 'tool' : attrs.includes('decision') ? 'decision' : attrs.includes('action') ? 'action' : attrs.includes('refdoc') ? 'refdoc' : 'task') : 'task';
        let caption = null;
        const protocol = attrs.match(/protocol:\s*"(?<p>[^"]*)"/);
        const endpoint = attrs.match(/endpoint:\s*"(?<e>[^"]*)"/);
        if (protocol || endpoint) caption = [protocol ? protocol.groups.p : null, endpoint ? endpoint.groups.e : null].filter(s => s !== null).join('  ');
        addNode({ id: node.groups.id, label: node.groups.label, shape, caption });
        continue;
      }
      if (line.includes('--') || line.includes('-.->') || line.includes('==>')) {
        for (const inline of [...line.matchAll(/(?<id>[\w.\-]+)\[\s*"(?<label>[^"]*?)"?\s*\]/g)]) {
          const label = inline.groups.label;
          addNode({ id: inline.groups.id, label: label.length > 0 ? label : inline.groups.id, shape: 'task', caption: null });
        }
        const normalized = line.replace(/--\s*(?<label>[^|>\-\r\n]+?)\s*-->/, '-->|${label}|');
        const arrow = /\s*(?<arrow>--x|-\.->|==>|-->|--)\s*(?:\|\s*(?<label>[^|]*?)\s*\|\s*)?/g;
        const matches = [...normalized.matchAll(arrow)];
        if (matches.length === 0) continue;
        let position = 0, previous = null, lastArrow = '-->', pendingLabel = null;
        const extractId = segment => { const m = segment.match(/^(?<id>[\w.\-]+)/); return m ? m.groups.id : segment; };
        const styleOf = a => a.includes('-.-') ? 'dashed' : a === '--x' ? 'cross' : a === '==>' ? 'thick' : 'solid';
        for (const match of matches) {
          const segment = normalized.slice(position, match.index).trim();
          position = match.index + match[0].length;
          if (segment.length > 0) {
            const id = extractId(segment);
            if (previous !== null && previous !== id) edges.push({ from: previous, to: id, label: pendingLabel, style: styleOf(lastArrow) });
            previous = id;
          }
          lastArrow = match.groups.arrow;
          pendingLabel = match.groups.label ? match.groups.label.trim() : null;
        }
        const tail = extractId(normalized.slice(position).trim());
        if (previous !== null && tail.length > 0 && previous !== tail) edges.push({ from: previous, to: tail, label: pendingLabel, style: styleOf(lastArrow) });
      }
    }
    if (roots.length === 0 && rootContainers.length === 0) throw new Error('agentflow needs nodes or flows.');
    return { horizontal: horizontal.value, rootContainers, roots, edges, title };
  }

  function agentflowRenderBody(svg, source) {
    const model = agentflowParse(source);
    const nodeW = AF_NODE_W, containerGap = 44;
    const margin = 26 + (model.title === null ? 0 : 40);
    const sizes = new Map(), allNodes = [];
    const collect = (containers, rootList) => {
      rootList.forEach(n => allNodes.push(n));
      for (const container of containers) { container.nodes.forEach(n => allNodes.push(n)); collect(container.children, []); }
    };
    collect(model.rootContainers, model.roots);
    for (const node of allNodes) {
      const lines = wrap(node.label, nodeW - 30, 13);
      sizes.set(node.id, node.shape === 'decision'
        ? { w: nodeW + 16, h: Math.max(AF_DIAMOND_H, lines.length * 18 + 60) }
        : { w: nodeW, h: Math.max(AF_NODE_H, lines.length * 18 + 30) });
    }
    const containerSizes = new Map();
    const sizeContainer = container => {
      if (containerSizes.has(container.id)) return containerSizes.get(container.id).h;
      if (container.collapsed) { containerSizes.set(container.id, { w: nodeW, h: AF_HEADER }); return AF_HEADER; }
      let innerW = 0, innerH = 0;
      for (const memberId of container.memberIds) {
        const child = container.children.find(c => c.id === memberId);
        if (child) sizeContainer(child);
        const size = child ? containerSizes.get(child.id) : sizes.get(memberId);
        innerW = Math.max(innerW, size.w);
        innerH += size.h + AF_GAP;
      }
      innerH = Math.max(innerH - AF_GAP, AF_HEADER + 16);
      const size = { w: innerW + AF_PAD * 2, h: innerH + AF_HEADER + AF_PAD };
      containerSizes.set(container.id, size);
      return size.h;
    };
    for (const container of model.rootContainers) sizeContainer(container);
    const topOrder = [], topSizes = new Map();
    for (const container of model.rootContainers) { topOrder.push(container.id); topSizes.set(container.id, containerSizes.get(container.id)); }
    for (const node of model.roots) { topOrder.push(node.id); topSizes.set(node.id, sizes.get(node.id)); }
    const containerById = new Map(model.rootContainers.map(c => [c.id, c]));
    const nodeById = new Map(allNodes.map(n => [n.id, n]));
    const known = id => nodeById.has(id) || containerById.has(id);
    const findOwner = (containers, id) => {
      for (const container of containers) {
        if (container.memberIds.includes(id)) return container;
        const nested = findOwner(container.children, id);
        if (nested) return container;
      }
      return null;
    };
    const rootOf = id => findOwner(model.rootContainers, id)?.id ?? id;
    const layout = arrange(topOrder, topSizes,
      model.edges.filter(e => known(e.from) && known(e.to)).map(e => [rootOf(e.from), rootOf(e.to)])
        .filter(p => p[0] !== p[1]),
      model.horizontal, 40, 96);
    const nodeCenters = new Map(), containerTops = new Map();
    const place = (container, x, y) => {
      containerTops.set(container.id, { x, y });
      const size = containerSizes.get(container.id);
      if (!container.collapsed) {
        let cursorY = y + AF_HEADER + AF_PAD / 2;
        for (const memberId of container.memberIds) {
          const child = container.children.find(c => c.id === memberId);
          if (child) {
            const childSize = containerSizes.get(child.id);
            place(child, x + AF_PAD + (size.w - AF_PAD * 2 - childSize.w) / 2, cursorY);
            cursorY += childSize.h + AF_GAP;
          } else {
            const nodeSize = sizes.get(memberId);
            nodeCenters.set(memberId, { x: x + AF_PAD + (size.w - AF_PAD * 2 - nodeSize.w) / 2 + nodeSize.w / 2, y: cursorY + nodeSize.h / 2 });
            cursorY += nodeSize.h + AF_GAP;
          }
        }
      }
    };
    for (const container of model.rootContainers) {
      const pos = layout.positions.get(container.id);
      place(container, pos.x, pos.y);
    }
    for (const node of model.roots) {
      const pos = layout.positions.get(node.id), size = sizes.get(node.id);
      nodeCenters.set(node.id, { x: pos.x + size.w / 2, y: pos.y + size.h / 2 });
    }
    if (model.title !== null) svg.text((layout.width + margin * 2) / 2, 26, ellipsize(model.title, layout.width, 16, 600), colors.text, 16, 600);
    const containerCenters = new Map();
    for (const container of model.rootContainers) {
      const pos = containerTops.get(container.id), size = containerSizes.get(container.id);
      containerCenters.set(container.id, { x: pos.x + size.w / 2, y: pos.y + size.h / 2 });
    }
    const centerOf = id => nodeCenters.has(id) ? nodeCenters.get(id) : containerCenters.get(id);
    const sizeOf = id => sizes.has(id) ? sizes.get(id) : containerSizes.get(id);
    const drawContainers = containers => {
      for (const container of containers) {
        const pos = containerTops.get(container.id), size = containerSizes.get(container.id);
        svg.rect(pos.x, pos.y, size.w, size.h, colors.groupFill, colors.groupStroke, 1.25, 12);
        svg.rect(pos.x, pos.y, size.w, AF_HEADER, colors.groupHdr, 'none', 0, 12);
        svg.line(pos.x, pos.y + AF_HEADER, pos.x + size.w, pos.y + AF_HEADER, colors.groupStroke, 1);
        const titleText = container.isGlobal ? 'global · ' + container.label : container.label;
        svg.text(pos.x + 14, pos.y + 22, ellipsize(titleText, size.w - 28, 13, 600), colors.text, 13, 600, 'start');
        if (container.collapsed) svg.text(pos.x + size.w / 2, pos.y + AF_HEADER + 24, '▸ collapsed', colors.textMuted, 12);
        drawContainers(container.children);
      }
    };
    drawContainers(model.rootContainers);
    for (const edge of model.edges) {
      const from = centerOf(edge.from), to = centerOf(edge.to);
      const fs = sizeOf(edge.from), ts = sizeOf(edge.to);
      const s = borderPoint(to.x - from.x, to.y - from.y, fs.w / 2, fs.h / 2);
      const e = borderPoint(from.x - to.x, from.y - to.y, ts.w / 2, ts.h / 2);
      const dashed = edge.style === 'dashed';
      svg.edge(from.x + s.x, from.y + s.y, to.x + e.x, to.y + e.y, dashed ? colors.line : colors.line, dashed ? 1.3 : 1.5, dashed ? '5 4' : null, edge.style === 'cross' ? 'cross' : 'open');
      if (edge.label) svg.edgeLabel((from.x + to.x) / 2, (from.y + to.y) / 2 - 8, edge.label, colors.textSec, colors.bg);
    }
    for (const node of allNodes) {
      if (!nodeCenters.has(node.id)) continue;
      const center = nodeCenters.get(node.id), size = sizes.get(node.id);
      const w = size.w, h = size.h, cx = center.x, cy = center.y, x = cx - w / 2, y = cy - h / 2;
      const tag = { input: 'input', task: 'task', tool: 'tool', action: 'action', refdoc: 'refdoc', connector: 'connector' }[node.shape] ?? null;
      const lines = wrap(node.label, w - 30, 13);
      const textStart = cy - (lines.length - 1) * 9 + 4.5;
      if (node.shape === 'decision') {
        svg.polygon(`${f(cx)},${f(y)} ${f(x + w)},${f(cy)} ${f(cx)},${f(y + h)} ${f(x)},${f(cy)}`, colors.nodeFill, colors.nodeStroke, 1.25);
      } else if (node.shape === 'input') {
        svg.rect(x, y, w, h, colors.accentFill, colors.accent, 1.25, h / 2);
      } else if (node.shape === 'action') {
        svg.rect(x, y, w, h, colors.nodeFill, colors.accent, 1.5, 20);
      } else if (node.shape === 'refdoc') {
        const fold = 14;
        svg.polygon(`${f(x)},${f(y)} ${f(x + w - fold)},${f(y)} ${f(x + w)},${f(y + fold)} ${f(x + w)},${f(y + h)} ${f(x)},${f(y + h)}`, colors.nodeFill, colors.nodeStroke, 1.25);
      } else if (node.shape === 'connector') {
        svg.rect(x, y, w, h, colors.groupFill, colors.line, 1.25, 10);
      } else {
        svg.rect(x, y, w, h, colors.nodeFill, colors.nodeStroke, 1.25, 8);
      }
      const textY = tag === null || node.shape === 'decision' ? textStart : textStart - 4;
      for (let i = 0; i < lines.length; i++) svg.text(cx, textY + i * 18, lines[i], colors.text, 13);
      if (tag !== null && node.shape !== 'decision') svg.text(x + 10, y + h - 7, tag, colors.textMuted, 10, 400, 'start');
      if (node.caption !== null) svg.text(cx, y + h + 13, ellipsize(node.caption, w + 60, 11), colors.textMuted, 11);
    }
    return { inner: svg.parts.join(''), width: layout.width + margin * 2, height: layout.height + margin * 2 };
  }

  const cynefinPanels = [
    { domain: 'complex', title: 'Complex', practice: 'emergent practice' },
    { domain: 'complicated', title: 'Complicated', practice: 'good practice' },
    { domain: 'chaotic', title: 'Chaotic', practice: 'novel practice' },
    { domain: 'clear', title: 'Clear', practice: 'best practice' },
  ];
  const cynefinHues = [
    'var(--diagram-accent)',
    'color-mix(in srgb, var(--diagram-accent) 45%, var(--diagram-paper))',
    'color-mix(in srgb, var(--diagram-text) 45%, var(--diagram-paper))',
    'color-mix(in srgb, var(--diagram-accent) 22%, var(--diagram-paper))',
    'color-mix(in srgb, var(--diagram-text) 22%, var(--diagram-paper))',
  ];
  function cynefinParse(source) {
    let title = null;
    const items = new Map(), edges = [];
    let current = null;
    const tryDomain = text => {
      const trimmed = text.trim();
      const lower = trimmed.toLowerCase();
      if (['complex', 'complicated', 'chaotic', 'clear', 'confusion', 'disorder'].includes(lower)) return lower === 'disorder' ? 'confusion' : lower;
      return null;
    };
    const unquote = text => {
      const trimmed = text.trim().replace(/\r$/, '');
      return trimmed.startsWith('"') && trimmed.endsWith('"') && trimmed.length >= 2 ? trimmed.slice(1, -1) : trimmed;
    };
    const lines = source.split(/\r?\n/);
    for (const raw of lines.slice(1)) {
      const line = raw.trim();
      if (line.length === 0) continue;
      const edge = line.match(/^\s*(?<from>\w+)\s*-->\s*(?<to>\w+)\s*(?::\s*(?<label>".*?"|.*))?$/);
      if (edge) {
        const from = tryDomain(edge.groups.from), to = tryDomain(edge.groups.to);
        if (from && to) { edges.push({ from, to, label: unquote(edge.groups.label ?? '') || null }); current = null; continue; }
      }
      const stripped = unquote(line);
      if (title === null && /^title /i.test(line)) { title = stripped.slice(6).trim(); continue; }
      const domain = tryDomain(stripped);
      if (domain) { current = domain; if (!items.has(domain)) items.set(domain, []); continue; }
      if (current) { if (!items.has(current)) items.set(current, []); items.get(current).push(stripped); }
    }
    if (items.size === 0) throw new Error('cynefin diagram needs at least one domain.');
    return { title, items, edges };
  }
  function cynefinRenderBody(svg, source) {
    const model = cynefinParse(source);
    const margin = 28, panelW = 386, panelH = 204, gap = 24;
    const titleBand = model.title === null ? 18 : 52;
    const width = margin * 2 + panelW * 2 + gap;
    const height = titleBand + panelH * 2 + gap + 26;
    if (model.title !== null) svg.text(width / 2, 32, ellipsize(model.title, width - 60, 16, 600), colors.text, 16, 600);
    const order = ['complex', 'complicated', 'chaotic', 'clear'];
    order.forEach((domain, index) => {
      const x = margin + (index % 2) * (panelW + gap);
      const y = titleBand + Math.floor(index / 2) * (panelH + gap);
      const color = cynefinHues[index % cynefinHues.length];
      svg.rect(x, y, panelW, panelH, color, colors.nodeStroke, 1, 10, null, 0.08);
      svg.rect(x + 10, y + 10, panelW - 20, 4, color, 'none', 0, 2);
      svg.text(x + 12, y + 34, cynefinPanels.find(p => p.domain === domain).title, color, 15, 600, 'start');
      svg.text(x + 12, y + 52, cynefinPanels.find(p => p.domain === domain).practice, colors.textSec, 12, 400, 'start');
    });
    const centerX = width / 2, centerY = titleBand + panelH + gap / 2;
    svg.ellipse(centerX, centerY, 92, 44, colors.bg, colors.line, 1.25);
    const confusionItems = model.items.get('confusion') ?? [];
    svg.text(centerX, centerY - (confusionItems.length === 0 ? -4 : 4), 'Confusion', colors.text, 13, 600);
    for (let i = 0; i < Math.min(confusionItems.length, 2); i++)
      svg.text(centerX, centerY + 14 + i * 15, ellipsize(confusionItems[i], 150, 11), colors.textSec, 11);
    if (confusionItems.length > 2)
      svg.text(centerX, centerY + 14 + 2 * 15, '… +' + (confusionItems.length - 2), colors.textMuted, 11);
    const centers = new Map();
    order.forEach((domain, index) => {
      centers.set(domain, {
        x: margin + (index % 2) * (panelW + gap) + panelW / 2,
        y: titleBand + Math.floor(index / 2) * (panelH + gap) + panelH / 2,
      });
    });
    for (const edge of model.edges) {
      const start = centers.get(edge.from), end = centers.get(edge.to);
      if (!start || !end) continue;
      const midX = (start.x + end.x) / 2;
      const midY = (start.y + end.y) / 2 + (start.y === end.y ? -46 : 0);
      const t = 0.56;
      const lp = {
        x: (1 - t) * (1 - t) * start.x + 2 * (1 - t) * t * midX + t * t * end.x,
        y: (1 - t) * (1 - t) * start.y + 2 * (1 - t) * t * midY + t * t * end.y,
      };
      svg.line(start.x, start.y, end.x, end.y, colors.accent, 1.5);
      const angle = Math.atan2(end.y - lp.y, end.x - lp.x), size = 8;
      svg.polygon(`${f(end.x - size * Math.cos(angle - 0.44))},${f(end.y - size * Math.sin(angle - 0.44))} ${f(end.x)},${f(end.y)} ${f(end.x - size * Math.cos(angle + 0.44))},${f(end.y - size * Math.sin(angle + 0.44))}`, colors.accent, colors.accent, 1);
      if (edge.label) svg.edgeLabel(lp.x, lp.y - 12, edge.label, colors.textMuted, colors.bg);
    }
    order.forEach((domain, index) => {
      const x = margin + (index % 2) * (panelW + gap);
      const y = titleBand + Math.floor(index / 2) * (panelH + gap);
      const items = model.items.get(domain) ?? [];
      let itemY = y + 76;
      const lineHeight = 21;
      const maxItems = Math.floor((panelH - 96) / lineHeight);
      for (let i = 0; i < Math.min(items.length, maxItems); i++) {
        const wrapped = wrap(items[i], panelW - 48, 13);
        wrapped.forEach((l, lineIndex) => {
          if (lineIndex === 0) svg.text(x + 18, itemY, '•', colors.textMuted, 12, 400, 'start');
          svg.text(x + 32, itemY + lineIndex * lineHeight, l, colors.text, 13, 400, 'start');
        });
        itemY += lineHeight * wrapped.length;
      }
      if (items.length > maxItems)
        svg.text(x + 12, y + panelH - 10, '… +' + (items.length - maxItems), colors.textMuted, 12, 400, 'start');
    });
    return { width, height };
  }

  function eventmodelingParse(source) {
    const statements = [], dataBlocks = new Map();
    const statementPattern = /^(?<frame>tf|rf|timeframe|resetframe)\s+(?<num>\d+)\s+(?<type>\w+)\s+(?<name>[^\s{[]+)\s*(?<tail>.*)$/;
    const dataPattern = /^data\s+(?<name>[\w.\-]+)\s*\{\s*$/;
    const readsPattern = /->>\s*(?<num>\d+)/g;
    let collectingData = null, pendingFields = [];
    const lines = source.split(/\r?\n/);
    for (const raw of lines.slice(1)) {
      const trimmed = raw.replace(/\r$/, '').trim();
      if (trimmed.length === 0) continue;
      if (collectingData !== null) {
        if (trimmed.startsWith('}')) { dataBlocks.set(collectingData, pendingFields); collectingData = null; pendingFields = []; continue; }
        const field = trimmed.split(':', 2);
        if (field.length === 2) pendingFields.push({ key: field[0].trim(), value: field[1].trim().replace(/^'+|'+$/g, '') });
        continue;
      }
      const data = trimmed.match(dataPattern);
      if (data) { collectingData = data.groups.name; pendingFields = []; continue; }
      const statement = trimmed.match(statementPattern);
      if (!statement) continue;
      const lower = statement.groups.type.toLowerCase();
      const kindMap = { ui: 'ui', cmd: 'cmd', command: 'cmd', evt: 'evt', event: 'evt', pcr: 'pcr', processor: 'pcr', rmo: 'rmo', readmodel: 'rmo' };
      if (!(lower in kindMap)) continue;
      const kind = kindMap[lower];
      const tail = statement.groups.tail ?? '';
      let dataRef = null;
      const reference = tail.match(/\[\[(?<r>[\w.\-]+)\]\]/);
      if (reference) dataRef = reference.groups.r;
      const fields = [];
      const inline = tail.match(/\{(?<body>[^}]*)\}/);
      if (inline)
        for (const part of inline.groups.body.split(/[,;]/)) {
          const kv = part.split(':', 2);
          if (kv.length === 2 && kv[0].trim().length > 0) fields.push({ key: kv[0].trim(), value: kv[1].trim().replace(/^'+|'+$/g, '') });
        }
      let reads = null;
      if (kind === 'rmo' && readsPattern.test(tail))
        reads = [...tail.matchAll(readsPattern)].map(m => parseInt(m.groups.num));
      statements.push({ isReset: statement.groups.frame === 'rf' || statement.groups.frame === 'resetframe', number: parseInt(statement.groups.num), kind, name: statement.groups.name, dataRef, fields, reads });
    }
    if (statements.length === 0) throw new Error('eventmodeling needs at least one tf/rf statement.');
    return { statements, dataBlocks };
  }

  function eventmodelingRenderBody(svg, source) {
    const model = eventmodelingParse(source);
    const boxWidth = 196, boxHeader = 30, margin = 28, columnGap = 96;
    const slotTops = 84, slotStep = 128;
    const slotOrder = ['ui', 'cmd', 'evt', 'pcr', 'rmo'];
    const kindLabels = { ui: 'UI', cmd: 'CMD', evt: 'EVT', pcr: 'PCR', rmo: 'RMO' };
    const columns = [];
    for (const st of model.statements) {
      let column = columns.find(c => c[0].number === st.number);
      if (!column) { column = []; columns.push(column); }
      column.push(st);
    }
    columns.sort((a, b) => a[0].number - b[0].number);
    const dataFor = new Map();
    for (const st of model.statements) {
      if (st.dataRef && model.dataBlocks.has(st.dataRef)) dataFor.set(st, model.dataBlocks.get(st.dataRef));
      else if (st.fields.length > 0) dataFor.set(st, st.fields);
    }
    const columnX = [], resetFlags = [];
    let x = margin;
    for (const column of columns) {
      const isReset = column.some(s => s.isReset);
      if (isReset) x += 36;
      columnX.push(x);
      resetFlags.push(isReset);
      x += boxWidth + columnGap;
    }
    let width = x - columnGap + margin;
    let maxBottom = 40 + slotTops;
    for (let c = 0; c < columns.length; c++) {
      svg.text(columnX[c] + boxWidth / 2, 26, '#' + String(columns[c][0].number).padStart(2, '0'), colors.textSec, 12, 600);
      if (resetFlags[c]) {
        svg.rect(columnX[c] - 46, 14, 40, 20, colors.groupHdr, colors.groupStroke, 1, 10);
        svg.text(columnX[c] - 26, 28, 'reset', colors.textMuted, 11);
      }
    }
    const boxTop = new Map(), boxBottom = new Map();
    for (let c = 0; c < columns.length; c++) {
      for (const statement of [...columns[c]].sort((a, b) => slotOrder.indexOf(a.kind) - slotOrder.indexOf(b.kind))) {
        const slot = slotTops + slotOrder.indexOf(statement.kind) * slotStep;
        const color = cynefinHues[slotOrder.indexOf(statement.kind) % cynefinHues.length];
        svg.rect(columnX[c], slot, boxWidth, boxHeader, color, 'none', 0, 6, null, 0.16);
        svg.rect(columnX[c], slot, boxWidth, boxHeader, 'none', color, 1.25, 6);
        svg.text(columnX[c] + 10, slot + 20, kindLabels[statement.kind], color, 11, 600, 'start');
        svg.text(columnX[c] + boxWidth - 10, slot + 20, ellipsize(statement.name, boxWidth - 62, 12, 600), colors.text, 12, 600, 'end');
        let bottom = slot + boxHeader;
        const fields = dataFor.get(statement);
        if (fields) {
          const shown = fields.slice(0, 6);
          const cardHeight = shown.length * 17 + 12;
          svg.rect(columnX[c] + 8, bottom + 8, boxWidth - 16, cardHeight, colors.groupFill, colors.groupStroke, 1, 6);
          for (let i = 0; i < shown.length; i++)
            svg.text(columnX[c] + 16, bottom + 24 + i * 17, ellipsize(shown[i].key + ': ' + shown[i].value, boxWidth - 30, 11), colors.textSec, 11, 400, 'start');
          bottom += 8 + cardHeight;
        }
        boxTop.set(statement, slot);
        boxBottom.set(statement, bottom);
        maxBottom = Math.max(maxBottom, bottom);
      }
    }
    const midY = column => {
      const reference = [...column].sort((a, b) => slotOrder.indexOf(a.kind) - slotOrder.indexOf(b.kind))[0];
      return (boxTop.get(reference) + boxBottom.get(reference)) / 2;
    };
    for (let c = 0; c + 1 < columns.length; c++) {
      const fromY = midY(columns[c]), toY = midY(columns[c + 1]);
      const startX = columnX[c] + boxWidth, endX = columnX[c + 1];
      const midX = (startX + endX) / 2;
      svg.parts.push(`<path d="M ${f(startX)} ${f(fromY)} C ${f(midX)} ${f(fromY)} ${f(midX)} ${f(toY)} ${f(endX - 9)} ${f(toY)}" fill="none" stroke="${colors.line}" stroke-width="1.5"/>`);
      const angle = Math.atan2(0, 1), size = 8;
      svg.polygon(`${f(endX - size * Math.cos(angle - 0.44))},${f(toY - size * Math.sin(angle - 0.44))} ${f(endX)},${f(toY)} ${f(endX - size * Math.cos(angle + 0.44))},${f(toY - size * Math.sin(angle + 0.44))}`, colors.line, colors.line, 1);
    }
    for (const statement of model.statements.filter(s => s.reads)) {
      const columnIndex = columns.findIndex(c => c.includes(statement));
      const fromBoxX = columnX[columnIndex] + boxWidth / 2;
      const fromY = boxTop.get(statement) - 4;
      for (const number of statement.reads) {
        const targetColumn = columns.findIndex(c => c[0].number === number);
        if (targetColumn < 0) continue;
        const target = [...columns[targetColumn]].sort((a, b) => slotOrder.indexOf(a.kind) - slotOrder.indexOf(b.kind))[0];
        const toX = columnX[targetColumn] - 4;
        const toY = boxTop.get(target) + 14;
        svg.parts.push(`<path d="M ${f(fromBoxX)} ${f(fromY)} L ${f(fromBoxX)} ${f(fromY - 26)} L ${f(toX - 14)} ${f(toY - 26)} L ${f(toX - 14)} ${f(toY)}" fill="none" stroke="${colors.accent}" stroke-width="1.2" stroke-dasharray="4 4"/>`);
        const angle = Math.atan2(1, 0), size = 8;
        svg.polygon(`${f(toX - size * Math.cos(angle - 0.44))},${f(toY - size * Math.sin(angle - 0.44))} ${f(toX)},${f(toY)} ${f(toX - size * Math.cos(angle + 0.44))},${f(toY - size * Math.sin(angle + 0.44))}`, colors.accent, colors.accent, 1);
      }
    }
    return { width: Math.max(width, Math.max(maxBottom + 30, 140)), height: Math.max(maxBottom + 30, 140) };
  }

  const renderers = {
    usecase: { detector: source => /^\s*usecase-beta\b/.test(source), body: usecaseRenderBody },
    zenuml: { detector: source => /^\s*zenuml\b/.test(source), body: zenumlRenderBody },
    agentflow: { detector: source => /^\s*agentflow(?:-beta)?\b/i.test(source), body: agentflowRenderBody },
    cynefin: { detector: source => /^\s*cynefin-beta\b/i.test(source), body: cynefinRenderBody },
  };
  function drawFor(text, id) {
    const target = document.getElementById(id);
    if (!target) return;
    const renderer = Object.values(renderers).find(r => r.detector(text));
    if (!renderer) return;
    const svg = makeSvg();
    const body = renderer.body(svg, text);
    target.setAttribute('viewBox', `0 0 ${f(body.width)} ${f(body.height)}`);
    target.setAttribute('width', String(Math.round(body.width)));
    target.setAttribute('height', String(Math.round(body.height)));
    target.style.maxWidth = '100%';
    target.innerHTML = body.inner;
  }
  function register() {
    mermaid.registerExternalDiagrams(
      Object.entries(renderers).map(([id, r]) => ({
        id,
        detector: r.detector,
        loader: async () => ({
          id,
          diagram: {
            parser: { parse: () => ({}) },
            renderer: { draw: (text, elementId) => drawFor(text, elementId) },
            db: {},
          },
        }),
      })),
      { errorCallback: error => console.error('extra diagram registration failed', error) });
  }

  const AF_NODE_W2 = 178;
  function wardleyParse(source) {
    let title = null, width = 900, height = 500;
    let stageLabels = ['Genesis', 'Custom Built', 'Product (+Rent)', 'Commodity'];
    const components = [], links = [], evolutions = [], notes = [], seen = new Set();
    const addComponent = (name, v, e, isAnchor, annotation, labelOffset) => {
      if (seen.has(name)) return;
      seen.add(name);
      const clamp = x => Math.min(1, Math.max(0, x));
      components.push({ name, visibility: clamp(v), evolution: clamp(e), isAnchor, annotation, labelOffset });
    };
    const unquote = text => text.startsWith('"') && text.endsWith('"') && text.length >= 2 ? text.slice(1, -1) : text;
    const lines = source.split(/\r?\n/);
    for (const raw of lines.slice(1)) {
      const line = raw.trim().replace(/\r$/, '');
      if (line.length === 0 || line.startsWith('%%')) continue;
      if (title === null && /^title /i.test(line)) { title = line.slice(6).trim(); continue; }
      const size = line.match(/^size\s*\[\s*([\d.]+)\s*,\s*([\d.]+)\s*\]$/i);
      if (size) { width = parseFloat(size[1]); height = parseFloat(size[2]); continue; }
      const evolution = line.match(/^evolution\s+(.+)$/i);
      if (evolution) {
        const names = evolution[1].split('->').map(x => x.trim()).filter(x => x.length > 0)
          .map(x => x.split('@')[0].split('/')[0].trim());
        if (names.length === 4) stageLabels = names;
        continue;
      }
      const anchor = line.match(/^anchor\s+(?<name>.+?)\s*\[\s*(?<v>[\d.]+)\s*,\s*(?<e>[\d.]+)\s*\]/i);
      if (anchor) { addComponent(anchor.groups.name.trim(), parseFloat(anchor.groups.v), parseFloat(anchor.groups.e), true, null, null); continue; }
      const note = line.match(/^note\s+"(?<text>.*?)"\s*\[\s*(?<v>[\d.]+)\s*,\s*(?<e>[\d.]+)\s*\]/i);
      if (note) { notes.push({ text: note.groups.text, visibility: parseFloat(note.groups.v), evolution: parseFloat(note.groups.e) }); continue; }
      const evolve = line.match(/^evolve\s+(?<name>.+?)\s+(?<e>[\d.]+)\s*$/i);
      if (evolve) { evolutions.push({ name: evolve.groups.name.trim(), evolution: parseFloat(evolve.groups.e) }); continue; }
      const component = line.match(/^component\s+(?<name>.+?)\s*\[\s*(?<v>[\d.]+)\s*,\s*(?<e>[\d.]+)\s*\]\s*(?<tail>.*)$/i);
      if (component) {
        const tail = component.groups.tail;
        let labelOffset = null;
        const offset = tail.match(/label\s*\[\s*(?<x>-?[\d.]+)\s*,\s*(?<y>-?[\d.]+)\s*\]/);
        if (offset) labelOffset = { dx: parseInt(offset.groups.x), dy: parseInt(offset.groups.y) };
        let annotation = null;
        const paren = tail.match(/\(\s*(?<a>inertia|build|buy|outsource|market)\s*\)/i);
        if (paren) annotation = paren.groups.a.toLowerCase();
        addComponent(unquote(component.groups.name.trim()), parseFloat(component.groups.v), parseFloat(component.groups.e), false, annotation, labelOffset);
        continue;
      }
      const pattern = /\s*(?<arrow>\+<>|\+'[^']*'>|->|\+>)\s*/g;
      const matches = [...line.matchAll(pattern)];
      if (matches.length === 0) continue;
      let index = 0, pendingLabel = null;
      const nodes = [];
      for (const match of matches) {
        nodes.push({ name: line.slice(index, match.index).trim(), label: pendingLabel });
        pendingLabel = match.groups.arrow.includes("'") ? (match.groups.arrow.match(/'(?<l>[^']*)'/)?.groups.l ?? null) : null;
        index = match.index + match[0].length;
      }
      nodes.push({ name: line.slice(index).trim(), label: pendingLabel });
      for (let i = 0; i + 1 < nodes.length; i++) {
        if (nodes[i].name.length === 0 || nodes[i + 1].name.length === 0) continue;
        links.push({ from: unquote(nodes[i].name), to: unquote(nodes[i + 1].name), label: nodes[i].label, kind: matches[i].groups.arrow.trim() });
      }
    }
    if (components.length === 0) throw new Error('wardley map needs at least one component or anchor.');
    return { title, width, height, stageLabels, components, links, evolutions, notes };
  }

  function wardleyRenderBody(svg, source) {
    const model = wardleyParse(source);
    const marginL = 74, marginT = 58, marginB = 30, marginR = 30;
    const clamp = (x, lo, hi) => Math.min(hi, Math.max(lo, x));
    const width = clamp(model.width, 760, 1400), height = clamp(model.height, 460, 900);
    const plotW = width - marginL - marginR, plotH = height - marginT - marginB;
    const X = evolution => marginL + evolution * plotW;
    const Y = visibility => marginT + (1 - visibility) * plotH;
    if (model.title !== null) svg.text(width / 2, 22, ellipsize(model.title, width - 80, 15, 600), colors.text, 15, 600);
    svg.rect(marginL, marginT, plotW, plotH, colors.bg, colors.line, 1, 0);
    for (let i = 1; i < 4; i++) svg.line(X(i * 0.25), marginT, X(i * 0.25), marginT + plotH, colors.line, 1, '5 5');
    for (let i = 0; i < 4; i++) svg.text(X(i * 0.25 + 0.125), marginT - 12, model.stageLabels[i], colors.textSec, 12, 600);
    svg.text(20, marginT + 16, 'Visible', colors.textMuted, 11, 400, 'start');
    svg.text(20, marginT + plotH - 4, 'Invisible', colors.textMuted, 11, 400, 'start');
    const byName = new Map(model.components.map(c => [c.name, c]));
    for (const link of model.links) {
      const a = byName.get(link.from), b = byName.get(link.to);
      if (!a || !b) continue;
      const fx = X(a.evolution), fy = Y(a.visibility), tx = X(b.evolution), ty = Y(b.visibility);
      svg.edge(fx, fy, tx, ty, colors.line, 1.4, null, link.kind === '+<>' ? 'cross' : 'open');
      if (link.label) svg.edgeLabel((fx + tx) / 2, (fy + ty) / 2 - 8, link.label, colors.textSec, colors.bg);
    }
    for (const evolve of model.evolutions) {
      const c = byName.get(evolve.name);
      if (!c) continue;
      const fx = X(c.evolution), fy = Y(c.visibility), tx = X(evolve.evolution);
      if (Math.abs(tx - fx) < 4) continue;
      svg.line(fx, fy, tx, fy, colors.line, 1.2, '4 4');
      svg.ellipse(tx, fy, 5, 5, colors.bg, colors.line, 1.2);
    }
    for (const note of model.notes) {
      const lines = wrap(note.text, 210, 12);
      const boxWidth = 220, boxHeight = lines.length * 17 + 14;
      const x = Math.min(X(note.evolution), width - marginR - boxWidth);
      const y = Math.min(Math.max(Y(note.visibility), marginT + 6), height - marginB - boxHeight);
      svg.rect(x, y, boxWidth, boxHeight, colors.groupFill, colors.groupStroke, 1, 8);
      for (let i = 0; i < lines.length; i++) svg.text(x + 10, y + 20 + i * 17, lines[i], colors.textSec, 12, 400, 'start');
    }
    for (const c of model.components) {
      const x = X(c.evolution), y = Y(c.visibility);
      svg.ellipse(x, y, c.isAnchor ? 9 : 6, c.isAnchor ? 9 : 6, colors.text, colors.text, 1);
      const labelDx = c.labelOffset ? c.labelOffset.dx : 12;
      const labelDy = c.labelOffset ? c.labelOffset.dy : -14;
      svg.text(x + labelDx, y + labelDy, c.name, colors.text, 13, c.isAnchor ? 600 : 400, 'start');
      if (c.annotation !== null) svg.text(x, y + 20, c.annotation, colors.textMuted, 11);
    }
    return { width, height };
  }

  function renderWardley(source, id) {
    const svg = makeSvg();
    const body = wardleyRenderBody(svg, source);
    return '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 ' + f(body.width) + ' ' + f(body.height) + '" width="' + f(body.width) + '" height="' + f(body.height) + '">' + svg.parts.join('') + '</svg>';
  }

  function renderCynefin(source, id) {
    const svg = makeSvg();
    const body = cynefinRenderBody(svg, source);
    return '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 ' + f(body.width) + ' ' + f(body.height) + '" width="' + f(body.width) + '" height="' + f(body.height) + '">' + svg.parts.join('') + '</svg>';
  }

  function renderEventModeling(source, id) {
    const svg = makeSvg();
    const body = eventmodelingRenderBody(svg, source);
    return '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 ' + f(body.width) + ' ' + f(body.height) + '" width="' + f(body.width) + '" height="' + f(body.height) + '">' + svg.parts.join('') + '</svg>';
  }

  window.VexExtraDiagrams = { register, renderWardley, renderCynefin, renderEventModeling };
  register();
})();
