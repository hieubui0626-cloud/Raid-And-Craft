"""Write and verify visual-check records (Docs/Visual/Checks/*.json). Standard library only.

  write  turn a finished visual_check.py run into a record
  check  fail if a visual file changed since --base has no matching record (used by GitHub)

A record holds numbers, the review and the git blob id of each file, never an image,
so nothing unreleased is exposed. A blob id changes when the file changes, and it is
the same with Git LFS or Windows line endings.
"""
import argparse
import datetime
import hashlib
import json
import os
import re
import subprocess
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[4]
RECORDS = "Docs/Visual/Checks"
VISUAL_EXT = {".fbx", ".glb", ".gltf", ".obj", ".blend", ".png", ".jpg", ".jpeg", ".tga", ".psd", ".tif", ".tiff",
              ".exr", ".hdr", ".mat", ".shader", ".shadergraph", ".hlsl", ".vfx"}
VISUAL_DIR = "Assets/Raid And Craft/Visual/"
QUESTIONS = 6
SKIP = re.compile(r"^\s*visual-check:\s*bỏ qua\s*[-–:]\s*(\S.*)$", re.I | re.M)


def git(*args):
    return subprocess.run(["git", "-c", "core.quotepath=off", *args], cwd=REPO, check=True,
                          capture_output=True, encoding="utf-8").stdout


def is_visual(path):
    if not path.startswith("Assets/") or path.endswith(".meta"):
        return False
    return Path(path).suffix.lower() in VISUAL_EXT or path.startswith(VISUAL_DIR)


def cmd_write(a):
    result, sheet = a.out / "result.json", a.out / "sheet.png"
    if not result.exists() or not sheet.exists():
        raise SystemExit("Thiếu result.json hoặc sheet.png: chạy visual_check.py đầy đủ trước (không --no-render, shot phải có --ref).")
    if len(a.review) != QUESTIONS:
        raise SystemExit(f"Cần đủ {QUESTIONS} --review, đang có {len(a.review)}.")
    for r in a.review:
        if not re.match(r"(ĐẠT|LỆCH):\s*\S", r):
            raise SystemExit(f"--review phải có dạng 'ĐẠT: lý do' hoặc 'LỆCH: lý do': {r}")
    data = json.loads(result.read_text(encoding="utf-8"))
    passed = data["measured_ok"] and all(r.startswith("ĐẠT") for r in a.review)
    if not passed and not a.user_exception:
        raise SystemExit("Còn mục LỆCH: sửa asset, hoặc hỏi user rồi dùng --user-exception.")
    files = {}
    for p in [*data["inputs"], *a.covers]:
        p = Path(p).resolve()
        if p.is_relative_to(REPO):
            rel = p.relative_to(REPO).as_posix()
            files[rel] = git("hash-object", "--", rel).strip()
    if not files:
        raise SystemExit("Không có file nào trong repo: chạy trên file trong Assets/ hoặc thêm --covers.")
    record = {
        "date": datetime.date.today().isoformat(), "kind": data["kind"], "passed": passed,
        "user_exception": a.user_exception, "stats": data["stats"], "review": a.review,
        "sheet_sha256": hashlib.sha256(sheet.read_bytes()).hexdigest(), "files": files,
    }
    path = REPO / RECORDS / f"{a.name}.json"
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(record, indent=1, ensure_ascii=False) + "\n", encoding="utf-8")
    print(f"Đã ghi {path.relative_to(REPO).as_posix()} ({len(files)} file)")


def cmd_check(a):
    # --raw gives the new blob id; -z keeps spaces and Vietnamese names intact.
    parts = git("diff", "--raw", "-z", "--no-abbrev", "--no-renames", "--diff-filter=AM", a.base, a.head).split("\0")
    old = {line.split("\t", 1)[0].split()[2] for line in git("ls-tree", "-r", "-z", a.base).split("\0") if line}
    changed = {}
    for meta, path in zip(parts[::2], parts[1::2]):
        blob = meta.split()[3]
        if is_visual(path) and blob not in old:  # an existing blob is only a moved or copied file
            changed[path] = blob
        elif path.endswith(".unity"):
            print(f"Nhắc: {path} thay đổi. Nếu có sửa hình ảnh hay ánh sáng thì cần check bằng ảnh chụp trong game.")
    if not changed:
        print("PR không có file visual mới hoặc sửa.")
        return True
    skip = SKIP.search(os.environ.get("PR_BODY", ""))
    if skip:
        print(f"Bỏ qua theo mô tả PR: {skip[1].strip()}")
        return True
    covered = {}
    for name in git("ls-tree", "-r", "-z", "--name-only", a.head, "--", RECORDS).split("\0"):
        if name.endswith(".json"):
            rec = json.loads(git("show", f"{a.head}:{name}"))
            if (rec["passed"] or rec["user_exception"]) and len(rec["review"]) == QUESTIONS:
                for path, blob in rec["files"].items():
                    covered.setdefault(path, set()).add(blob)
    bad = 0
    for path, blob in sorted(changed.items()):
        if blob in covered.get(path, ()):
            print(f"ĐẠT   {path}")
            continue
        bad += 1
        print(f"THIẾU {path}: " + ("file đã đổi sau khi check, cần check lại" if path in covered else "chưa có phiếu visual-check"))
    if bad:
        print(f"\n{bad}/{len(changed)} file visual chưa qua visual-check. Cách làm: .claude/skills/visual-check/SKILL.md")
    return bad == 0


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = p.add_subparsers(dest="cmd", required=True)
    w = sub.add_parser("write")
    w.add_argument("--name", required=True)
    w.add_argument("--out", type=Path, required=True, help="the --out folder of visual_check.py")
    w.add_argument("--review", action="append", default=[], help="'ĐẠT: lý do' or 'LỆCH: lý do', six times")
    w.add_argument("--covers", nargs="*", default=[], help="more files of the same asset")
    w.add_argument("--user-exception", help="reason the user accepted a LỆCH")
    c = sub.add_parser("check")
    c.add_argument("--base", required=True)
    c.add_argument("--head", default="HEAD")
    a = p.parse_args(argv)
    if a.cmd == "write":
        cmd_write(a)
    elif not cmd_check(a):
        sys.exit(1)


main()
