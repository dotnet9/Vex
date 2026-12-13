import fs from "node:fs";
import path from "node:path";
import { parse as parseJavaScript } from "@babel/parser";
import { parse as parseHtml } from "parse5";

const root = path.resolve(process.argv[2] ?? ".");
const artifactRoot = path.resolve(process.argv[3] ?? path.join(process.env.TEMP ?? ".", "vex-comment-cleanup"));
const excluded = new Set([".git", "bin", "obj", "artifacts", "node_modules", ".vs", ".idea"]);
const extensions = new Set([".js", ".cjs", ".mjs", ".ts", ".tsx", ".jsx", ".css", ".html", ".astro"]);
const preserved = [
    "SPDX-License-Identifier", "Copyright", "Licensed under", "All rights reserved",
    "@__PURE__", "#__PURE__", "sourceMappingURL", "eslint", "ts-ignore", "ts-expect-error",
    "ts-nocheck", "ts-check", "prettier-ignore", "webpack", "vite-ignore", "istanbul",
    "c8 ignore", "coverage", "global", "region", "endregion", "jsx", "flow"
];
const files = [];
function walk(directory) {
    for (const entry of fs.readdirSync(directory, { withFileTypes: true })) {
        if (entry.isDirectory()) {
            if (!excluded.has(entry.name.toLowerCase())) walk(path.join(directory, entry.name));
        } else if (extensions.has(path.extname(entry.name).toLowerCase())) {
            files.push(path.join(directory, entry.name));
        }
    }
}
walk(root);
files.sort();
let changed = 0;
let removed = 0;
function shouldPreserve(value) {
    if (value.startsWith("/*!")) return true;
    const lower = value.toLowerCase();
    return preserved.some(marker => lower.includes(marker.toLowerCase()));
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
function collectCssComments(source, ranges, baseOffset = 0) {
    let quote = null;
    let escaped = false;
    for (let index = 0; index < source.length; index++) {
        const current = source[index];
        if (quote !== null) {
            if (escaped) escaped = false;
            else if (current === "\\") escaped = true;
            else if (current === quote) quote = null;
            continue;
        }
        if (current === "'" || current === '"') {
            quote = current;
            continue;
        }
        if (source.startsWith("/*", index)) {
            const end = source.indexOf("*/", index + 2);
            if (end < 0) throw new Error(`Unclosed CSS comment: ${source.slice(index, index + 48)}`);
            const value = source.slice(index, end + 2);
            if (!shouldPreserve(value)) ranges.push([baseOffset + index, baseOffset + end + 2]);
            index = end + 1;
        }
    }
}

function collectHtmlComments(node, ranges, baseOffset = 0, markupSource = "") {
    if (!node || typeof node !== "object") return;
    if (node.nodeName === "#comment" && node.sourceCodeLocation) {
        const value = node.data ?? "";
        if (!shouldPreserve(value)) ranges.push([baseOffset + node.sourceCodeLocation.startOffset, baseOffset + node.sourceCodeLocation.endOffset]);
    }
    const location = node.sourceCodeLocation;
    if (node.tagName === "script" && location?.startTag?.endOffset != null && location?.endTag?.startOffset != null) {
        const start = location.startTag.endOffset;
        const script = markupSource.slice(start, location.endTag.startOffset);
        const ast = parseJavaScript(script, {
            sourceType: "unambiguous",
            errorRecovery: true,
            allowAwaitOutsideFunction: true,
            allowReturnOutsideFunction: true,
            plugins: ["typescript", "jsx", "decorators-legacy", "topLevelAwait", "importAttributes"]
        });
        for (const comment of ast.comments ?? []) {
            const value = script.slice(comment.start, comment.end);
            if (!shouldPreserve(value)) ranges.push([baseOffset + start + comment.start, baseOffset + start + comment.end]);
        }
    } else if (node.tagName === "style" && location?.startTag?.endOffset != null && location?.endTag?.startOffset != null) {
        const start = location.startTag.endOffset;
        collectCssComments(markupSource.slice(start, location.endTag.startOffset), ranges, baseOffset + start);
    }
    for (const child of node.childNodes ?? []) collectHtmlComments(child, ranges, baseOffset, markupSource);
    if (node.content) collectHtmlComments(node.content, ranges, baseOffset, markupSource);
}
for (const file of files) {
    const source = fs.readFileSync(file, "utf8");
    const extension = path.extname(file).toLowerCase();
    const ranges = [];
    try {
    if ([".js", ".cjs", ".mjs", ".ts", ".tsx", ".jsx"].includes(extension)) {
        const isTypeScript = extension === ".ts" || extension === ".tsx";
        const isTsx = extension === ".tsx";
        const plugins = isTsx
            ? [["typescript", { isTSX: true }], "jsx", "decorators-legacy", "topLevelAwait", "importAttributes"]
            : isTypeScript
                ? ["typescript", "decorators-legacy", "topLevelAwait", "importAttributes"]
                : ["jsx", "decorators-legacy", "topLevelAwait", "importAttributes"];
        const ast = parseJavaScript(source, {
            sourceType: "unambiguous",
            errorRecovery: true,
            allowAwaitOutsideFunction: true,
            allowReturnOutsideFunction: true,
            plugins
        });
        for (const comment of ast.comments ?? []) {
            const value = source.slice(comment.start, comment.end);
            if (!shouldPreserve(value)) ranges.push([comment.start, comment.end]);
        }
    } else if (extension === ".astro") {
        let markupOffset = 0;
        const frontmatterStart = /^---[ \t]*(?:\r?\n)/.exec(source);
        if (frontmatterStart) {
            const bodyStart = frontmatterStart[0].length;
            const closing = /^---[ \t]*(?:\r?\n|$)/gm;
            closing.lastIndex = bodyStart;
            const end = closing.exec(source);
            if (!end) throw new Error(`Unclosed Astro frontmatter: ${file}`);
            const frontmatter = source.slice(bodyStart, end.index);
            const ast = parseJavaScript(frontmatter, {
                sourceType: "unambiguous",
                errorRecovery: true,
                allowAwaitOutsideFunction: true,
                allowReturnOutsideFunction: true,
                plugins: ["typescript", "jsx", "decorators-legacy", "topLevelAwait", "importAttributes"]
            });
            for (const comment of ast.comments ?? []) {
                const value = frontmatter.slice(comment.start, comment.end);
                if (!shouldPreserve(value)) ranges.push([bodyStart + comment.start, bodyStart + comment.end]);
            }
            markupOffset = end.index + end[0].length;
        }
        const markup = source.slice(markupOffset);
        const parseableMarkup = markup.replace(/<script\\b[^>]*\\/>/gi,
            tag => tag.replace(/[^\\r\\n]/g, " "));
        const document = parseHtml(parseableMarkup, { sourceCodeLocationInfo: true });
        collectHtmlComments(document, ranges, markupOffset, markup);
    } else if (extension === ".css") {
        collectCssComments(source, ranges);
    } else {
        const document = parseHtml(source, { sourceCodeLocationInfo: true });
        collectHtmlComments(document, ranges, 0, source);
    }
    } catch (error) {
        throw new Error(`Comment cleanup failed for ${file}: ${error.message}`);
    }
    if (ranges.length === 0) continue;
    const cleaned = applyRanges(source, ranges);
    if (cleaned === source) continue;
    fs.writeFileSync(file, cleaned, "utf8");
    const relative = path.relative(root, file);
    const destination = path.join(artifactRoot, relative);
    fs.mkdirSync(path.dirname(destination), { recursive: true });
    fs.copyFileSync(file, destination);
    changed++;
    removed += ranges.length;
}
console.log(`JavaScript, TypeScript, CSS and HTML files scanned: ${files.length}; files changed: ${changed}; comment ranges removed: ${removed}.`);
console.log(`Changed source artifact: ${artifactRoot}`);
