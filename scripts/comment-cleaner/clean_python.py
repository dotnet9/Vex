import io
import os
import sys
import token
import tokenize
from pathlib import Path

root = Path(sys.argv[1] if len(sys.argv) > 1 else ".").resolve()
artifact_root = Path(sys.argv[2] if len(sys.argv) > 2 else Path(os.getenv("TEMP", ".")) / "vex-comment-cleanup").resolve()
excluded = {".git", "bin", "obj", "artifacts", "node_modules", ".vs", ".idea"}
preserved = (
    "SPDX-License-Identifier",
    "Copyright",
    "Licensed under",
    "All rights reserved",
    "type: ignore",
    "noqa",
    "pylint:",
    "mypy:",
    "pyright:",
    "pragma:",
    "fmt:",
    "isort:",
    "coverage:",
)
changed = []
removed = 0
for path in sorted(root.rglob("*.py")):
    relative = path.relative_to(root)
    if any(part.lower() in excluded for part in relative.parts):
        continue
    raw = path.read_bytes()
    encoding, _ = tokenize.detect_encoding(io.BytesIO(raw).readline)
    source = raw.decode(encoding)
    lines = source.splitlines(keepends=True)
    offsets = [0]
    for line in lines:
        offsets.append(offsets[-1] + len(line))
    comments = []
    for item in tokenize.generate_tokens(io.StringIO(source).readline):
        if item.type != token.COMMENT:
            continue
        text = item.string
        if item.start[0] == 1 and text.startswith("#!"):
            continue
        if "coding" in text[:24].lower() or any(value.lower() in text.lower() for value in preserved):
            continue
        comments.append((offsets[item.start[0] - 1] + item.start[1],
                         offsets[item.end[0] - 1] + item.end[1]))
    if not comments:
        continue
    chars = list(source)
    for start, end in reversed(comments):
        del chars[start:end]
    cleaned = "".join(chars)
    if cleaned == source:
        continue
    path.write_text(cleaned, encoding=encoding, newline="")
    destination = artifact_root / relative
    destination.parent.mkdir(parents=True, exist_ok=True)
    destination.write_bytes(path.read_bytes())
    changed.append(str(relative))
    removed += len(comments)
print(f"Python files changed: {len(changed)}; comment tokens removed: {removed}.")
print(f"Changed source artifact: {artifact_root}")
