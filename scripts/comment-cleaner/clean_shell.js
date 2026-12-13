import fs from "node:fs";
import path from "node:path";

const root = path.resolve(process.argv[2] ?? ".");
const artifactRoot = path.resolve(process.argv[3] ?? path.join(process.env.TEMP ?? ".", "vex-comment-cleanup"));
const excluded = new Set([".git", "bin", "obj", "artifacts", "node_modules", ".vs", ".idea"]);
const preserved = ["SPDX-License-Identifier", "Copyright", "Licensed under", "All rights reserved", "shellcheck", "type: ignore"];
const files = [];
function walk(directory) {
    for (const entry of fs.readdirSync(directory, { withFileTypes: true })) {
        if (entry.isDirectory()) {
            if (!excluded.has(entry.name.toLowerCase())) walk(path.join(directory, entry.name));
        } else if (entry.isFile() && [".sh", ".bat"].includes(path.extname(entry.name).toLowerCase())) {
            files.push(path.join(directory, entry.name));
        }
    }
}
walk(root);
files.sort();
function keep(value) {
    const lower = value.toLowerCase();
    return preserved.some(marker => lower.includes(marker.toLowerCase()));
}
function replaceCommentLines(source, extension) {
    const lines = source.match(/[^\r\n]*(?:\r\n|\n|\r|$)/g) ?? [];
    const result = [];
    const heredocs = [];
    let removed = 0;
    for (const line of lines) {
        if (!line) continue;
        const body = line.replace(/[\r\n]+$/, "");
        if (extension === ".bat") {
            const isComment = /^\s*(?:rem(?:\s|$)|::)/i.test(body);
            if (isComment && !keep(body)) {
                result.push(body.replace(/[^\t ]/g, " ") + line.slice(body.length));
                removed++;
            } else result.push(line);
            continue;
        }
        if (heredocs.length > 0) {
            const current = heredocs[0];
            const candidate = current.stripTabs ? body.replace(/^\t+/, "") : body;
            result.push(line);
            if (candidate.trimEnd() === current.delimiter) heredocs.shift();
            continue;
        }
        const trimmed = body.trimStart();
        if (trimmed.startsWith("#") && !trimmed.startsWith("#!") && !keep(trimmed)) {
            result.push(body.replace(/[^\t ]/g, " ") + line.slice(body.length));
            removed++;
            continue;
        }
        const operator = /<<(-)?\s*(?:'([^']+)'|"([^"]+)"|([A-Za-z_][A-Za-z0-9_]*))/g;
        for (const match of body.matchAll(operator)) {
            heredocs.push({
                stripTabs: Boolean(match[1]),
                delimiter: match[2] ?? match[3] ?? match[4]
            });
        }
        result.push(line);
    }
    return { text: result.join(""), removed };
}
let changed = 0;
let removed = 0;
for (const file of files) {
    const bytes = fs.readFileSync(file);
    const hasBom = bytes.length >= 3 && bytes[0] === 0xEF && bytes[1] === 0xBB && bytes[2] === 0xBF;
    const source = bytes.toString("utf8").replace(/^\uFEFF/, "");
    const extension = path.extname(file).toLowerCase();
    const result = replaceCommentLines(source, extension);
    if (result.text === source) continue;
    const output = hasBom ? Buffer.concat([Buffer.from([0xEF, 0xBB, 0xBF]), Buffer.from(result.text, "utf8")]) : Buffer.from(result.text, "utf8");
    fs.writeFileSync(file, output);
    const relative = path.relative(root, file);
    const destination = path.join(artifactRoot, relative);
    fs.mkdirSync(path.dirname(destination), { recursive: true });
    fs.copyFileSync(file, destination);
    changed++;
    removed += result.removed;
}
console.log("Shell and batch files changed: " + changed + "; full-line comments removed: " + removed + ".");
console.log("Changed source artifact: " + artifactRoot);
