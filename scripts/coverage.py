#!/usr/bin/env python3
"""Merges Cobertura reports (one per test project and framework) and enforces a minimum line coverage.

A line counts as covered when any report covers it, so the same source measured under
several target frameworks is counted once.
"""
import glob
import os
import sys
import xml.etree.ElementTree as ET

root, minimum = sys.argv[1], float(sys.argv[2])
lines = {}
for path in glob.glob(os.path.join(root, "**", "*.cobertura.xml"), recursive=True):
    tree = ET.parse(path)
    for cls in tree.iter("class"):
        filename = cls.get("filename").replace("\\", "/")
        key_file = filename[filename.rfind("/src/") + 1:] if "/src/" in filename else filename
        for line in cls.iter("line"):
            key = (key_file, int(line.get("number")))
            lines[key] = lines.get(key, False) or int(line.get("hits")) > 0

if not lines:
    sys.exit("no coverage reports found under " + root)

per_file = {}
for (f, _), hit in lines.items():
    total, covered = per_file.get(f, (0, 0))
    per_file[f] = (total + 1, covered + (1 if hit else 0))
for f, (total, covered) in sorted(per_file.items()):
    print(f"{100.0 * covered / total:6.1f}%  {covered:4d}/{total:<4d} {f}")

covered = sum(1 for hit in lines.values() if hit)
pct = 100.0 * covered / len(lines)
print(f"Line coverage: {pct:.2f}% ({covered}/{len(lines)} lines, SSOJet + SSOJet.AspNetCore)")
sys.exit(0 if pct >= minimum else f"coverage {pct:.2f}% is below {minimum}%")
