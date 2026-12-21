# -*- coding: utf-8 -*-
"""单文件行长棘轮（S0）。

规则（来自 SmartSideBAR-深度优化方案 §11）：
- 新文件（不在基线里）超过 400 行 → 红；
- 基线里的文件只能缩不能涨（行数 > 基线值 → 红）；
- 删掉或缩小的文件不报错（下次更新基线时可手动下调）。

用法：
  python scripts/verify_file_size.py           # 校验，违规 exit 1
  python scripts/verify_file_size.py --json    # 输出 JSON 报告（给 CI/工具）
"""
import argparse
import json
import os
import sys

ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
BASELINE = os.path.join(ROOT, "file-size-baseline.json")
SCAN_ROOTS = [os.path.join(ROOT, "src")]


def _iter_cs():
    for base in SCAN_ROOTS:
        if not os.path.isdir(base):
            continue
        for dirpath, dirnames, filenames in os.walk(base):
            dirnames[:] = [d for d in dirnames if d not in ("obj", "bin")]
            for name in filenames:
                if not name.endswith(".cs"):
                    continue
                path = os.path.join(dirpath, name)
                rel = os.path.relpath(path, ROOT).replace("\\", "/")
                try:
                    with open(path, encoding="utf-8", errors="ignore") as fh:
                        lines = sum(1 for _ in fh)
                except OSError:
                    continue
                yield rel, lines


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--json", action="store_true")
    args = parser.parse_args()

    with open(BASELINE, encoding="utf-8") as fh:
        baseline = json.load(fh)
    limit = int(baseline.get("limit", 400))
    known = baseline.get("files", {})

    violations = []
    checked = 0
    for rel, lines in _iter_cs():
        checked += 1
        if lines <= limit:
            continue
        if rel not in known:
            violations.append({"file": rel, "lines": lines, "reason": f"新文件 {lines} 行 > {limit}（未登记基线）"})
        elif lines > int(known[rel]):
            violations.append({
                "file": rel, "lines": lines, "baseline": int(known[rel]),
                "reason": f"基线文件从 {known[rel]} 行涨到 {lines} 行（只许缩小）",
            })

    if args.json:
        print(json.dumps({
            "limit": limit, "checked": checked,
            "baselineCount": len(known), "violations": violations,
        }, ensure_ascii=False))
    else:
        if violations:
            print(f"FAIL: {len(violations)} 个文件违反 {limit} 行棘轮：")
            for v in violations:
                print(f"  - {v['file']}: {v['reason']}")
        else:
            print(f"OK: 已检查 {checked} 个 .cs，无文件超过 {limit} 行棘轮（基线 {len(known)} 个只缩不涨）")
    sys.exit(1 if violations else 0)


if __name__ == "__main__":
    main()
