import fs from "node:fs";
import path from "node:path";

const root = path.resolve(process.argv[2] ?? ".");
const artifactRoot = path.resolve(process.argv[3] ?? path.join(process.env.TEMP ?? ".", "vex-comment-cleanup"));
const excluded = new Set([".git", "bin", "obj", "artifacts", "node_modules", ".vs", ".idea"]);
const preserved = ["SPDX-License-Identifier", "Copyright", "Licensed under", "All rights reserved"];
const files = [];
function walk(directory) {
    for (const entry of fs.readdirSync(directory, { withFileTypes: true })) {
        if (entry.isDirectory()) {
            if (!excluded.has(entry.name.toLowerCase())) walk(path.join(directory, entry.name));
        } else if (entry.isFile() && path.extname(entry.name).toLowerCase() === ".iss") {
            files.push(path.join(directory, entry.name));
        }
    }
}
walk(root);
files.sort();
let changed = 0;
let removed = 0;
function keep(text) {
    const lower = text.toLowerCase();
    return preserved.some(value => lower.includes(value.toLowerCase()));
}
function lineCommentRanges(source, start, end, ranges) {
    let offset = start;
    for (const line of source.slice(start, end).match(/[^\r\n]*(?:\r\n|\n|\r|$)/g) ?? []) {
        const content = line.replace(/[\r\n]+$/, "");
        if (/^\s*;/.test(content) && !keep(content)) ranges.push([offset, offset + content.length]);
        offset += line.length;
    }
}
function codeCommentRanges(source, start, end, ranges) {
    let index = start;
    while (index < end) {
        const current = source[index];
        if (current === "'") {
            index++;
            while (index < end) {
                if (source[index] === "'") {
                    if (source[index + 1] === "'") { index += 2; continue; }
                    index++;
                    break;
                }
                index++;
            }
            continue;
        }
        if (source.startsWith("//", index)) {
            let finish = index + 2;
            while (finish < end && source[finish] !== "\r" && source[finish] !== "\n") finish++;
            const value = source.slice(index, finish);
            if (!keep(value)) ranges.push([index, finish]);
            index = finish;
            continue;
        }
        if (source.startsWith("(*", index)) {
            let depth = 1;
            let finish = index + 2;
            while (finish < end && depth > 0) {
                if (source.startsWith("(*", finish)) { depth++; finish += 2; }
                else if (source.startsWith("*)", finish)) { depth--; finish += 2; }
                else finish++;
            }
            if (depth !== 0) throw new Error("Unclosed Pascal block comment.");
            const value = source.slice(index, finish);
            if (!keep(value)) ranges.push([index, finish]);
            index = finish;
            continue;
        }
        if (current === "{") {
            let depth = 1;
            let finish = index + 1;
            while (finish < end && depth > 0) {
                if (source[finish] === "{") { depth++; finish++; }
                else if (source[finish] === "}") { depth--; finish++; }
                else finish++;
            }
            if (depth !== 0) {
                index++;
                continue;
            }
            const value = source.slice(index, finish);
            if (!value.startsWith("{#") && !value.startsWith("{$") && !keep(value)) {
                ranges.push([index, finish]);
            }
            index = finish;
            continue;
        }
        index++;
    }
}
function applyRanges(source, ranges) {
    const chars = source.split("");
    for (const [start, end] of ranges.sort((a, b) => b[0] - a[0])) {
        for (let index = start; index < end; index++) {
            if (chars[index] !== "\r" && chars[index] !== "\n") chars[index] = " ";
        }
    }
    return chars.join("");
}
for (const file of files) {
    const bytes = fs.readFileSync(file);
    const hasBom = bytes.length >= 3 && bytes[0] === 0xEF && bytes[1] === 0xBB && bytes[2] === 0xBF;
    const source = bytes.toString("utf8");
    const header = /^\s*\[Code\]\s*$/im.exec(source);
    const ranges = [];
    let codeStart = 0;
    if (header) {
        const lineEnd = source.indexOf("\n", header.index + header[0].length);
        codeStart = lineEnd < 0 ? source.length : lineEnd + 1;
        lineCommentRanges(source, 0, header.index, ranges);
    } else if (!/\b(?:procedure|function|begin)\b/i.test(source)) {
        lineCommentRanges(source, 0, source.length, ranges);
    }
    if (codeStart < source.length) codeCommentRanges(source, codeStart, source.length, ranges);
    if (ranges.length === 0) continue;
    const cleaned = applyRanges(source, ranges);
    if (cleaned === source) continue;
    fs.writeFileSync(file, hasBom ? Buffer.concat([Buffer.from([0xEF, 0xBB, 0xBF]), Buffer.from(cleaned.replace(/^\uFEFF/, ""), "utf8")]) : Buffer.from(cleaned.replace(/^\uFEFF/, ""), "utf8"));
    const relative = path.relative(root, file);
    const destination = path.join(artifactRoot, relative);
    fs.mkdirSync(path.dirname(destination), { recursive: true });
    fs.copyFileSync(file, destination);
    changed++;
    removed += ranges.length;
}
console.log(`Inno Setup files changed: ${changed}; comment ranges removed: ${removed}.`);
console.log(`Changed source artifact: ${artifactRoot}`);
